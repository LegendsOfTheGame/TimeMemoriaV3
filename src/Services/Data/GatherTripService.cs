using Dalamud.Plugin.Ipc;
using Lumina.Excel.Sheets;

namespace TimeMemoria.Services;

/// <summary>
/// The second line of a Gather row (TMv4 plan P11): the aetheryte nearest the
/// node, its teleport cost, and for a timed item the fixed time from
/// GatherBuddy ("up until 12:39"). A clock time only, never a countdown
/// (Prime Directive amendment of 25 October 2026).
///
/// Teleport costs depend on where the character stands, so they are read again
/// only when the zone changes. Without GatherBuddy there are no times.
///
/// The zones without an aetheryte and their stand-ins are GatherBuddy's
/// (Apache-2.0, see THIRD-PARTY-NOTICES.txt).
/// </summary>
internal sealed class GatherTripService
{
  private static readonly Dictionary<uint, uint> ZonesWithoutAetherytes = new()
  {
    [128] = 8,     // Limsa Upper Decks -> Limsa
    [900] = 8,     // The Endeavor -> Limsa
    [901] = 70,    // The Diadem -> Foundation
    [929] = 70,    // The Diadem -> Foundation
    [939] = 70,    // The Diadem -> Foundation
    [399] = 75,    // The Dravanian Hinterlands -> Idyllshire
    [133] = 2,     // Old Gridania -> New Gridania
    [339] = 8,     // Mist -> Limsa
    [340] = 2,     // Lavender Beds -> New Gridania
    [341] = 9,     // Goblet -> Ul'dah
    [641] = 111,   // Shirogane -> Kugane
    [1073] = 181,  // Elysion -> Base Omicron
    [1237] = 175,  // Sinus Ardorum -> Bestway Burrows
  };

  private readonly IDataManager _dataManager;
  private readonly IAetheryteList _aetherytes;
  private readonly IClientState _clientState;
  private readonly IPlayerState _playerState;
  private readonly ICallGateSubscriber<uint, byte, IEnumerable<(DateTimeOffset Start, TimeSpan Length)>> _queryUptimes;

  private readonly Dictionary<uint, uint> _costs = [];
  private (uint Zone, ulong Character) _costsFor;
  private readonly Dictionary<(uint Territory, float X, float Y), Aetheryte?> _nearest = [];

  public GatherTripService(IDataManager dataManager, IAetheryteList aetherytes, IClientState clientState,
    IPlayerState playerState, IDalamudPluginInterface pluginInterface)
  {
    _dataManager = dataManager;
    _aetherytes = aetherytes;
    _clientState = clientState;
    _playerState = playerState;
    _queryUptimes = pluginInterface.GetIpcSubscriber<uint, byte, IEnumerable<(DateTimeOffset Start, TimeSpan Length)>>("GatherBuddy.QueryUptimes");
  }

  /// <summary>"Camp Tranquil, 200 gil  •  up until 12:39". Null when neither part is known.</summary>
  public string? TripLine(uint itemId, ItemPlace? place)
  {
    string?[] parts = [place is null ? null : Teleport(place), NodeTime(itemId)];
    string line = string.Join("  •  ", parts.Where((p) => p is not null));
    return line.Length > 0 ? line : null;
  }

  private string? Teleport(ItemPlace place)
  {
    if (Nearest(place) is not { } aetheryte) return null;

    string name = aetheryte.PlaceName.ValueNullable?.Name.ToString() ?? "";
    if (name.Length == 0) return null;

    ReadCosts();
    if (_costs.Count == 0) return name;

    return _costs.TryGetValue(aetheryte.RowId, out uint gil) ? $"{name}, {gil:N0} gil" : $"{name} (not attuned)";
  }

  private void ReadCosts()
  {
    // The character too: another one in the same zone has its own attunements.
    (uint, ulong) key = (_clientState.TerritoryType, _playerState.ContentId);
    if (key == _costsFor && _costs.Count > 0) return;

    _costsFor = key;
    _costs.Clear();
    foreach (var entry in _aetherytes)
      if (entry.SubIndex == 0) _costs[entry.AetheryteId] = entry.GilCost;
  }

  /// <summary>The nearest aetheryte in the node's zone, else the zone's stand-in.</summary>
  private Aetheryte? Nearest(ItemPlace place)
  {
    var key = (place.TerritoryId, place.X, place.Y);
    if (_nearest.TryGetValue(key, out Aetheryte? known)) return known;

    var sheet = _dataManager.GetExcelSheet<Aetheryte>();
    Aetheryte? best = null;
    double bestDistance = double.MaxValue;

    foreach (Aetheryte a in sheet)
    {
      if (!a.IsAetheryte || a.RowId <= 1 || a.PlaceName.RowId == 0 || a.Territory.RowId != place.TerritoryId) continue;
      if (MapPosition(a) is not { } pos) continue;

      double distance = Math.Pow(pos.X - place.X, 2) + Math.Pow(pos.Y - place.Y, 2);
      if (distance >= bestDistance) continue;
      bestDistance = distance;
      best = a;
    }

    if (best is null && ZonesWithoutAetherytes.TryGetValue(place.TerritoryId, out uint standIn))
      best = sheet.GetRowOrDefault(standIn);

    return _nearest[key] = best;
  }

  /// <summary>The aetheryte's map coordinates, from its MapMarker (DataType 3).</summary>
  private (double X, double Y)? MapPosition(Aetheryte aetheryte)
  {
    double scale = aetheryte.Territory.ValueNullable?.Map.ValueNullable?.SizeFactor / 100.0 ?? 1.0;

    foreach (var marker in _dataManager.GetSubrowExcelSheet<MapMarker>().SelectMany((m) => m))
      if (marker.DataType == 3 && marker.DataKey.RowId == aetheryte.RowId)
        return (2 * marker.X / scale / 100 + 1, 2 * marker.Y / scale / 100 + 1);

    return null;
  }

  /// <summary>"up until 12:39" or "next up at 12:39". Null for an item that is always up.</summary>
  private string? NodeTime(uint itemId)
  {
    List<(DateTimeOffset Start, TimeSpan Length)> windows;
    try
    {
      windows = [.. _queryUptimes.InvokeFunc(itemId, 2)];
    }
    catch (Exception)
    {
      // GatherBuddy is not loaded, has changed its call, or failed inside it
      // (that arrives as TargetInvocationException, not IpcError).
      return null;
    }

    DateTimeOffset now = DateTimeOffset.Now;
    foreach ((DateTimeOffset start, TimeSpan length) in windows)
    {
      // An always-up item returns a window whose end does not fit a DateTime.
      if (length.Ticks < 0 || start.UtcTicks > DateTimeOffset.MaxValue.UtcTicks - length.Ticks) return null;

      DateTimeOffset end = start + length;
      if (end <= now) continue;

      return start <= now ? $"up until {end.ToLocalTime():HH:mm}" : $"next up at {start.ToLocalTime():HH:mm}";
    }

    return null;
  }
}
