using FFXIVClientStructs.FFXIV.Client.Game.WKS;
using MissionRow = Lumina.Excel.Sheets.WKSMissionUnit;

namespace TimeMemoria.Services;

/// <summary>
/// The stellar missions one character has completed, and the ones completed
/// with a gold rating. Both are WKSMissionUnit row ids.
/// </summary>
[Serializable]
public class StellarMissionReading
{
  public List<uint> Done { get; set; } = [];

  /// <summary>Always a subset of <see cref="Done"/>.</summary>
  public List<uint> Gold { get; set; } = [];

  /// <summary>
  /// The time of the last read inside a Cosmic Exploration zone. The lists
  /// were confirmed as of this time, also when nothing changed.
  /// </summary>
  public DateTime TakenUtc { get; set; }
}

public interface IStellarMissionService : IHostedService
{
  /// <summary>
  /// The saved reading for the current character, or null if this character
  /// has never been read inside a Cosmic Exploration zone.
  /// </summary>
  StellarMissionReading? GetReading();
}

/// <summary>
/// Which stellar missions (Cosmic Exploration) a character has completed, and
/// which of those have a gold rating. Read with
/// <c>WKSManager.IsMissionCompleted</c> and <c>IsMissionGolded</c>, one call per
/// WKSMissionUnit row. MemoriaProbe's <c>/probe cosmicgate</c> confirmed the
/// read on 4 Dec 2026: 89 completed and 85 gold on Kaye, all in the zone blocks
/// the wiki gives.
///
/// WKSManager is only loaded inside a Cosmic Exploration zone, the same as for
/// <see cref="CosmicToolProgressService"/>. So the service keeps the last
/// reading in Configuration and the export reports it with its own asOf.
///
/// Merge rule: union, never remove. Both flags are one-time flags, so a row
/// that was ever true stays true. A read that returns fewer rows (all false
/// at zone entry before the data arrives, for example) cannot clear anything.
/// </summary>
public unsafe class StellarMissionService(
  ILogger _logger,
  Configuration _configuration,
  IFramework _framework,
  IClientState _clientState,
  IPlayerState _playerState,
  IDataManager _dataManager) : IStellarMissionService
{
  // Once a minute while the player is on one of the 4 moons (Haven, 5 Dec
  // 2026). Each read is saved, so the saved asOf is at most a minute old.
  private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(1);

  private StellarMissionReading? _current;
  private DateTime _lastPollUtc = DateTime.MinValue;
  private uint[]? _rows;

  public StellarMissionReading? GetReading() => _current;

  public Task StartAsync(CancellationToken cancellationToken)
  {
    _framework.Update += OnFrameworkUpdate;
    _clientState.Login += OnLogin;

    if (_clientState.IsLoggedIn) OnLogin();

    return _logger.ServiceLifecycle();
  }

  public Task StopAsync(CancellationToken cancellationToken)
  {
    _framework.Update -= OnFrameworkUpdate;
    _clientState.Login -= OnLogin;

    return _logger.ServiceLifecycle();
  }

  private void OnLogin()
  {
    _current = null;

    if (Key is not { } key) return;
    if (_configuration.StellarMissionReadings.TryGetValue(key, out StellarMissionReading? stored)) _current = stored;
  }

  /// <summary>
  /// Every mission row: rows with a name. Row 0 and the unnamed rows at the end
  /// of the sheet (1700-1703 in 7.x, ClassJobCategory 0) are not missions.
  /// </summary>
  private uint[] Rows => _rows ??= _dataManager.GetExcelSheet<MissionRow>()
    .Where(r => r.RowId != 0 && !string.IsNullOrWhiteSpace(r.Name.ToString()))
    .Select(r => r.RowId)
    .ToArray();

  private void OnFrameworkUpdate(IFramework framework)
  {
    DateTime now = DateTime.UtcNow;
    if (now - _lastPollUtc < PollInterval) return;

    if (!_playerState.IsLoaded) return;

    // Read only on a moon: WKSManager is loaded AND its territory is the one
    // the player stands in. Off the moons (a camp outside Ul'dah) nothing is
    // read, and the saved reading keeps its old asOf.
    WKSManager* wks = WKSManager.Instance();
    if (wks is null || !wks->IsLoaded || wks->TerritoryId != _clientState.TerritoryType) return;

    _lastPollUtc = now;

    HashSet<uint> done = _current is null ? [] : [.. _current.Done];
    HashSet<uint> gold = _current is null ? [] : [.. _current.Gold];

    foreach (uint row in Rows)
    {
      // A gold row is also a completed row, so gold adds to both lists.
      if (wks->IsMissionGolded(row))
      {
        gold.Add(row);
        done.Add(row);
      }
      else if (wks->IsMissionCompleted(row))
      {
        done.Add(row);
      }
    }

    // Every read on a moon confirms the lists, so TakenUtc is the time of this
    // read (Haven, 5 Dec 2026: an export at 04:07 on a moon must say "as of
    // 04:07", within the minute).
    _current = new StellarMissionReading { Done = [.. done.Order()], Gold = [.. gold.Order()], TakenUtc = now };
    Persist();
  }

  /// <summary>Keyed exactly as playtime and achievement readings are.</summary>
  private string? Key
  {
    get
    {
      if (!_playerState.IsLoaded) return null;

      string world = _playerState.HomeWorld.ValueNullable?.Name.ToString() ?? "Unknown";
      return $"{_playerState.CharacterName}@{world}";
    }
  }

  private void Persist()
  {
    if (Key is not { } key || _current is null) return;

    _configuration.StellarMissionReadings[key] = _current;
    _configuration.Save();
  }
}
