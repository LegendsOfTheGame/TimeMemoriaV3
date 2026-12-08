using Dalamud.Plugin.Ipc;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;

namespace TimeMemoria.Services;

/// <summary>Where the stored item counts came from.</summary>
public enum InventorySource
{
  /// <summary>The game's Search for Item cache (ItemFinderModule).</summary>
  Game,

  /// <summary>Allagan Tools, over its IPC.</summary>
  AllaganTools
}

/// <summary>One place that holds an item: a retainer by id, or the saddlebag when the id is 0.</summary>
public sealed record StoredPlace(ulong RetainerId, int Count);

/// <summary>
/// Items in the saddlebag and the retainers' bags, by item id, NQ and HQ
/// together, and where each is. <see cref="RetainersKnown"/> is false when no
/// retainer has been read yet.
/// </summary>
public sealed record StoredItems(IReadOnlyDictionary<uint, int> Counts, IReadOnlyDictionary<uint, List<StoredPlace>> Places,
  InventorySource Source, bool RetainersKnown);

public interface IInventoryService
{
  /// <summary>
  /// The saddlebag and every retainer's bags. Allagan Tools when it is
  /// installed and ready, the game's own cache when not. The bags and armoury
  /// chest are not here: callers read those live from the game, which is
  /// the newest count either way.
  /// </summary>
  StoredItems Stored();

  /// <summary>
  /// The retainer's name, or null when it was never seen. Names are saved
  /// from the game's retainer list, which is filled only after a summoning
  /// bell visit.
  /// </summary>
  string? RetainerName(ulong retainerId);
}

/// <summary>
/// One reader for the items the player keeps away from the bags (Haven,
/// 8 Dec 2026: "if ATools installed, scan its inventory, else read the
/// inventory in memory").
///
/// Allagan Tools comes first through its IPC, not its save files: the IPC is
/// its supported interface, and it answers with what it holds now. MemoriaProbe
/// "atitems" proved the calls on 21 Nov 2026 (memory note lunar-gear-guide).
/// The game's cache is the fallback. It is full from login, but it has no
/// retainer that has not been opened on this machine, and Allagan Tools keeps
/// those between sessions.
///
/// Rows are kept by container, field [20] (SortedContainer), which uses the
/// game's numbers: saddlebag 4000-4001, premium saddlebag 4100-4101, retainer
/// bags 10000-10006. So the free company chest (20000 and up), the retainers'
/// market listings and worn gear, the Armoire and the glamour dresser are left
/// out without a list of owners (memory note fc-items-are-not-player-inventory).
/// </summary>
public sealed unsafe class InventoryService(IDalamudPluginInterface _pluginInterface, ILogger _logger, Configuration _configuration) : IInventoryService
{
  /// <summary>
  /// Allagan Tools returns every slot of every owner, about 14,000 rows for one
  /// character, so its answer is kept this long. The Held leves tab asks every
  /// two seconds. Stored items change only when the player opens a retainer or
  /// the saddlebag.
  /// </summary>
  private static readonly TimeSpan AllaganToolsCacheTime = TimeSpan.FromSeconds(15);

  private ICallGateSubscriber<bool>? _isInitialized;
  private ICallGateSubscriber<bool, HashSet<ulong>>? _ownedByActive;
  private ICallGateSubscriber<ulong, HashSet<ulong[]>>? _characterItems;

  private StoredItems? _allaganTools;
  private DateTime _allaganToolsRead = DateTime.MinValue;
  private InventorySource? _lastSource;

  public StoredItems Stored()
  {
    SaveRetainerNames();
    StoredItems stored = FromAllaganTools() ?? FromGame();

    if (stored.Source != _lastSource)
    {
      _lastSource = stored.Source;
      _logger.Debug($"[Inventory] Stored items from {stored.Source}: {stored.Counts.Count} item ids, retainers known {stored.RetainersKnown}.");
    }

    return stored;
  }

  /// <summary>Null when Allagan Tools is not installed, not ready, or fails.</summary>
  private StoredItems? FromAllaganTools()
  {
    if (_allaganTools is not null && DateTime.UtcNow - _allaganToolsRead < AllaganToolsCacheTime) return _allaganTools;

    _isInitialized ??= _pluginInterface.GetIpcSubscriber<bool>("AllaganTools.IsInitialized");
    _ownedByActive ??= _pluginInterface.GetIpcSubscriber<bool, HashSet<ulong>>("AllaganTools.GetCharactersOwnedByActive");
    _characterItems ??= _pluginInterface.GetIpcSubscriber<ulong, HashSet<ulong[]>>("AllaganTools.GetCharacterItems");

    try
    {
      // IpcNotReadyError when Allagan Tools is not loaded: the catch below.
      if (!_isInitialized.InvokeFunc())
      {
        _allaganTools = null;
        return null;
      }

      Dictionary<uint, int> counts = [];
      Dictionary<uint, List<StoredPlace>> places = [];
      bool retainers = false;

      foreach (ulong owner in _ownedByActive.InvokeFunc(true))
        foreach (ulong[] row in _characterItems.InvokeFunc(owner))
        {
          // [0] container, [2] item id, [3] quantity, [20] sorted container.
          if (row.Length < 4 || row[2] == 0 || row[3] == 0) continue;
          ulong container = row.Length > 20 ? row[20] : row[0];
          if (!IsStored(container)) continue;

          // The owner of a retainer bag row is the retainer; the saddlebag's is the player.
          bool retainer = container >= 10000;
          retainers |= retainer;
          AddTo(counts, places, (uint)(row[2] % 1_000_000), retainer ? owner : 0, (int)Math.Min(row[3], int.MaxValue));
        }

      _allaganToolsRead = DateTime.UtcNow;
      return _allaganTools = new StoredItems(counts, places, InventorySource.AllaganTools, retainers);
    }
    catch (Exception ex)
    {
      if (_lastSource == InventorySource.AllaganTools)
        _logger.Debug($"[Inventory] Allagan Tools stopped answering ({ex.GetType().Name}); using the game's cache.");
      _allaganTools = null;
      return null;
    }
  }

  private static void AddTo(Dictionary<uint, int> counts, Dictionary<uint, List<StoredPlace>> places, uint id, ulong place, int count)
  {
    if (id == 0 || count <= 0) return;
    counts[id] = counts.GetValueOrDefault(id) + count;

    if (!places.TryGetValue(id, out List<StoredPlace>? list)) places[id] = list = [];
    int at = list.FindIndex((p) => p.RetainerId == place);
    if (at < 0) list.Add(new StoredPlace(place, count));
    else list[at] = list[at] with { Count = list[at].Count + count };
  }

  public string? RetainerName(ulong retainerId) => _configuration.RetainerNames.GetValueOrDefault(retainerId);

  /// <summary>
  /// Saves id and name for every retainer in the game's list, when the list
  /// is ready (after a summoning bell visit; empty from login until then,
  /// memory note held-weapon-reads). Saves only on a change, so a renamed
  /// retainer is updated and an unchanged list writes nothing.
  /// </summary>
  private void SaveRetainerNames()
  {
    RetainerManager* manager = RetainerManager.Instance();
    if (manager == null || !manager->IsReady) return;

    bool changed = false;
    for (uint i = 0; i < manager->GetRetainerCount(); i++)
    {
      RetainerManager.Retainer* retainer = manager->GetRetainerBySortedIndex(i);
      if (retainer == null || retainer->RetainerId == 0) continue;
      string name = retainer->NameString;
      if (name.Length == 0 || _configuration.RetainerNames.GetValueOrDefault(retainer->RetainerId) == name) continue;
      _configuration.RetainerNames[retainer->RetainerId] = name;
      changed = true;
    }

    if (changed) _configuration.Save();
  }

  private static bool IsStored(ulong container) => container is >= 4000 and <= 4001 or >= 4100 and <= 4101 or >= 10000 and <= 10006;

  /// <summary>The game's Search for Item cache. Its lists carry the HQ offset on HQ items.</summary>
  private static StoredItems FromGame()
  {
    Dictionary<uint, int> counts = [];
    Dictionary<uint, List<StoredPlace>> places = [];
    bool retainers = false;

    void Add(uint rawId, int count, ulong place) => AddTo(counts, places, rawId % 1_000_000, place, count);

    ItemFinderModule* finder = ItemFinderModule.Instance();
    if (finder != null)
    {
      for (int i = 0; i < finder->SaddleBagItemIds.Length; i++) Add(finder->SaddleBagItemIds[i], finder->SaddleBagItemCount[i], 0);
      for (int i = 0; i < finder->PremiumSaddleBagItemIds.Length; i++) Add(finder->PremiumSaddleBagItemIds[i], finder->PremiumSaddleBagItemCount[i], 0);

      // Keyed by retainer id (memory note held-weapon-reads).
      foreach (var (retainerId, retainer) in finder->RetainerInventories)
      {
        if (retainer.Value == null) continue;
        retainers = true;
        for (int i = 0; i < retainer.Value->ItemIds.Length; i++) Add(retainer.Value->ItemIds[i], retainer.Value->ItemCount[i], retainerId);
      }
    }

    return new StoredItems(counts, places, InventorySource.Game, retainers);
  }
}
