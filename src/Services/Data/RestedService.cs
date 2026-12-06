using Dalamud.Plugin.Ipc;
using FFXIVClientStructs.FFXIV.Client.UI.Arrays;

namespace TimeMemoria.Services;

/// <summary>A gained, lost and net total of rested units.</summary>
public record RestedChange(long Gained, long Lost)
{
  public long Net => Gained - Lost;
}

/// <summary>The rested EXP pool now, and what changed it. Values in units.</summary>
/// <param name="Units">The pool now (PlayerState.BaseRestedExperience).</param>
/// <param name="Sanctuary">True when the player is in a sanctuary.</param>
/// <param name="LogoutUnits">The last value before the last logout, or null.</param>
/// <param name="LogoutUtc">When that value was read.</param>
/// <param name="LoginUnits">The first value after the last login, or null.</param>
/// <param name="LoginUtc">When that value was read.</param>
/// <param name="Session">Gained and lost since the last login.</param>
/// <param name="Recent">Gained and lost in the last 5 minutes.</param>
/// <param name="RecentCovered">How much of the 5 minutes was read since login or load.</param>
public record RestedReading(
  uint Units,
  bool Sanctuary,
  uint? LogoutUnits,
  DateTime? LogoutUtc,
  uint? LoginUnits,
  DateTime? LoginUtc,
  RestedChange Session,
  RestedChange Recent,
  TimeSpan RecentCovered);

public interface IRestedService : IHostedService
{
  /// <summary>The pool and its changes, or null when no character is loaded.</summary>
  RestedReading? Read();
}

/// <summary>
/// The rested EXP pool: its value now, the values at logout and login, and what
/// play added and took. Moved from the Merged plugin's Rested tab (Haven,
/// 6 Dec 2026), without its Server Info Bar entry and its hours-to-full value:
/// TM shows nothing outside its own windows and has no countdowns (Prime
/// Directive).
///
/// Facts from MemoriaProbe "rested" (13 to 14 November 2026, and run 11 on
/// 26 November 2026):
/// - The pool is PlayerState.BaseRestedExperience. It is per character and the
///   same on every job. 201,600 units = 1 level of rested EXP.
/// - In a sanctuary it grows 1 unit per second, as +10 every 10 s, also while
///   logged out. EXP that the bonus applies to takes units from it.
/// - HudNumberArray.ShowRestedAreaIndicator is the sanctuary flag. It is wrong
///   for the first frames after login. The base value is correct at once.
/// - A full bar is 604,800 units (3 levels, 7 days at 1 unit per second).
///   Confirmed in game on 27 November 2026.
///
/// The pool is read on every frame, so a loss and a growth step in the same
/// few seconds are counted apart.
///
/// A plugin reload continues the session. Stop saves the last value with the
/// session still open. A load while logged in, for the same character,
/// continues that session. The next real login uses the saved last value as the
/// logout value, because the game can close without a logout that the plugin
/// sees.
///
/// IPC (for the Merged plugin): "TimeMemoria.Rested.Units" returns the pool in
/// units, and "TimeMemoria.Rested.Sanctuary" returns the sanctuary flag. Both
/// return 0 / false when no character is loaded.
/// </summary>
public unsafe class RestedService(
  ILogger _logger,
  IFramework _framework,
  IClientState _clientState,
  IPlayerState _playerState,
  IDalamudPluginInterface _pluginInterface) : IRestedService
{
  public const double UnitsPerLevel = 201_600;
  public const double UnitsPerFullBar = 604_800;

  /// <summary>A crash skips StopAsync. This limits what a crash can lose.</summary>
  private static readonly TimeSpan SaveEvery = TimeSpan.FromMinutes(5);

  private static readonly TimeSpan RecentWindow = TimeSpan.FromMinutes(5);

  private string StorePath => Path.Combine(_pluginInterface.ConfigDirectory.FullName, "rested.json");

  private RestedStore _store = new();

  /// <summary>True until the first frame with a character, when the plugin loaded while logged in.</summary>
  private bool _startedLoggedIn;

  private RestedRecord? _record;
  private uint _units;
  private bool _sanctuary;
  private DateTime _savedAt = DateTime.MinValue;

  private readonly Queue<(DateTime Utc, long Change)> _recent = new();
  private DateTime _recentSince = DateTime.MaxValue;

  private ICallGateProvider<uint>? _unitsIpc;
  private ICallGateProvider<bool>? _sanctuaryIpc;

  public Task StartAsync(CancellationToken cancellationToken)
  {
    _store = LoadStore();
    _startedLoggedIn = _clientState.IsLoggedIn;
    _framework.Update += OnUpdate;

    _unitsIpc = _pluginInterface.GetIpcProvider<uint>("TimeMemoria.Rested.Units");
    _unitsIpc.RegisterFunc(() => _record is null ? 0u : _units);
    _sanctuaryIpc = _pluginInterface.GetIpcProvider<bool>("TimeMemoria.Rested.Sanctuary");
    _sanctuaryIpc.RegisterFunc(() => _record is not null && _sanctuary);

    return _logger.ServiceLifecycle();
  }

  public Task StopAsync(CancellationToken cancellationToken)
  {
    _framework.Update -= OnUpdate;
    _unitsIpc?.UnregisterFunc();
    _sanctuaryIpc?.UnregisterFunc();

    // The session stays open, so a reload continues it.
    if (_record is not null) Save(DateTime.UtcNow);

    return _logger.ServiceLifecycle();
  }

  public RestedReading? Read()
  {
    if (_record is not { } record) return null;

    DateTime now = DateTime.UtcNow;
    long gained = _recent.Where((c) => c.Change > 0 && now - c.Utc <= RecentWindow).Sum((c) => c.Change);
    long lost = -_recent.Where((c) => c.Change < 0 && now - c.Utc <= RecentWindow).Sum((c) => c.Change);
    TimeSpan covered = now - _recentSince;

    // A logout value from before the login only. A session still open has none yet.
    bool offline = record is { LogoutUtc: { } outUtc, LoginUtc: { } inUtc } && outUtc <= inUtc;

    return new RestedReading(
      _units,
      _sanctuary,
      offline ? record.LogoutUnits : null,
      offline ? record.LogoutUtc : null,
      record.LoginUnits,
      record.LoginUtc,
      new RestedChange(record.SessionGained, record.SessionLost),
      new RestedChange(gained, lost),
      covered < TimeSpan.Zero ? TimeSpan.Zero : covered > RecentWindow ? RecentWindow : covered);
  }

  private void OnUpdate(IFramework framework)
  {
    bool ready = _clientState.IsLoggedIn && _playerState.IsLoaded && _playerState.ContentId != 0;
    DateTime now = DateTime.UtcNow;

    if (!ready)
    {
      if (_record is not null) EndSession();

      _startedLoggedIn = false;
      _recent.Clear();
      _recentSince = DateTime.MaxValue;
      return;
    }

    _units = _playerState.BaseRestedExperience;

    HudNumberArray* hud = HudNumberArray.Instance();
    _sanctuary = hud != null && hud->ShowRestedAreaIndicator;

    if (_record is null) BeginSession(now);
    else Track(now);

    while (_recent.TryPeek(out (DateTime Utc, long Change) oldest) && now - oldest.Utc > RecentWindow)
      _recent.Dequeue();

    if (now - _savedAt >= SaveEvery) Save(now);
  }

  /// <summary>The first frame with a character: a login, or a load while logged in.</summary>
  private void BeginSession(DateTime now)
  {
    if (!_store.Characters.TryGetValue(_playerState.ContentId, out RestedRecord? record))
    {
      record = new RestedRecord();
      _store.Characters[_playerState.ContentId] = record;
    }

    _record = record;
    _recentSince = now;

    if (_startedLoggedIn && record.SessionOpen)
    {
      // A reload. The session goes on, and the change during the reload counts.
      Track(now);
    }
    else
    {
      // A login. A session still open ended without a logout that the plugin
      // saw, so its last value is the logout value.
      if (record.SessionOpen)
      {
        record.LogoutUnits = record.LastUnits;
        record.LogoutUtc = record.LastUtc;
      }

      record.LoginUnits = _units;
      record.LoginUtc = now;
      record.SessionGained = 0;
      record.SessionLost = 0;
      record.SessionOpen = true;
      record.LastUnits = _units;
      record.LastUtc = now;
    }

    _startedLoggedIn = false;
    Save(now);
  }

  private void Track(DateTime now)
  {
    if (_record is not { } record) return;

    if (record.LastUnits is { } last && last != _units)
    {
      long change = (long)_units - last;
      if (change > 0) record.SessionGained += change;
      else record.SessionLost -= change;

      _recent.Enqueue((now, change));
    }

    record.LastUnits = _units;
    record.LastUtc = now;
  }

  /// <summary>A logout. The last value read is the logout value.</summary>
  private void EndSession()
  {
    if (_record is not { } record) return;

    record.LogoutUnits = record.LastUnits;
    record.LogoutUtc = record.LastUtc;
    record.SessionOpen = false;
    _record = null;

    Save(DateTime.UtcNow);
  }

  private RestedStore LoadStore()
  {
    try
    {
      if (File.Exists(StorePath))
        return JsonSerializer.Deserialize<RestedStore>(File.ReadAllText(StorePath)) ?? new RestedStore();
    }
    catch (Exception e) when (e is IOException or JsonException)
    {
      // A damaged file loses the history, not the service.
      _logger.Error($"[Rested] Could not read rested.json: {e.Message}");
    }

    return new RestedStore();
  }

  private void Save(DateTime now)
  {
    _savedAt = now;
    try
    {
      File.WriteAllText(StorePath, JsonSerializer.Serialize(_store));
    }
    catch (IOException)
    {
      // The next save tries again.
    }
  }
}

/// <summary>The rested record of each character, by content id. Saved in rested.json.</summary>
public sealed class RestedStore
{
  public Dictionary<ulong, RestedRecord> Characters { get; set; } = [];
}

public sealed class RestedRecord
{
  /// <summary>The last value read before the last logout, and when.</summary>
  public uint? LogoutUnits { get; set; }
  public DateTime? LogoutUtc { get; set; }

  /// <summary>The first value read after the last login, and when.</summary>
  public uint? LoginUnits { get; set; }
  public DateTime? LoginUtc { get; set; }

  /// <summary>Units added and units taken since the last login.</summary>
  public long SessionGained { get; set; }
  public long SessionLost { get; set; }

  /// <summary>The last value read, and when. Becomes the logout value.</summary>
  public uint? LastUnits { get; set; }
  public DateTime? LastUtc { get; set; }

  /// <summary>True from login until a logout is seen.</summary>
  public bool SessionOpen { get; set; }
}
