namespace TimeMemoria.Services;

public interface IPacingService : IHostedService
{
  /// <summary>Quests completed since this session's baseline was taken.</summary>
  int SessionQuests { get; }

  /// <summary>
  /// Local time the baseline was taken, or null before it has been. This is
  /// when counting started rather than when play did — a plugin reload resets
  /// it — so anything showing it should say "counting since", not "session
  /// started".
  /// </summary>
  DateTime? CountingSince { get; }

  /// <summary>Minutes per quest for this session, or null before anything is finished.</summary>
  double? SessionMinutesPerQuest { get; }

  /// <summary>Minutes per quest across the character's whole history.</summary>
  double? OverallMinutesPerQuest { get; }

  /// <summary>False until the player has run /playtime at least once.</summary>
  bool HasLifetimePlaytime { get; }

  /// <summary>Total quests the tree currently reports as complete.</summary>
  int TotalComplete { get; }

  /// <summary>
  /// Minutes of play per Main Scenario quest completed. Deliberately divides all
  /// playtime by MSQ alone: nobody does the story in isolation, so the levelling,
  /// crafting and side content along the way is genuinely part of what it costs
  /// to get through it.
  /// </summary>
  double? MsqMinutesPerQuest { get; }
}

/// <summary>
/// Descriptive pacing. Two figures, measured differently on purpose:
///
///   Session — quests finished since login, over time played since login.
///             Taken as a delta between two readings, never accumulated.
///   Overall — the character's whole history: /playtime divided by every quest
///             completed.
///
/// The previous plugin kept a running counter and incremented it whenever the
/// completion total moved, which meant a quest tree finishing loading looked
/// identical to a player finishing quests. Nothing here counts events; both
/// figures are subtractions between values read live.
/// </summary>
public class PacingService(ILogger _logger, IFramework _framework, IClientState _clientState, IDataService _dataService, IPlaytimeService _playtime)
  : IPacingService
{
  /// <summary>
  /// Grace period after login before anchoring. The quest tree reads zero until
  /// it has been walked, and the game is still settling immediately after login.
  /// </summary>
  private static readonly TimeSpan AnchorDelay = TimeSpan.FromSeconds(5);

  /// <summary>
  /// How long the completion total must hold steady before it is trusted.
  ///
  /// The game registers completions progressively as a character loads, so the
  /// total keeps climbing after it first reads non-zero. Anchoring on that first
  /// reading captures a partial figure, and everything arriving afterwards is
  /// then counted as quests finished this session — 24 of them in zero minutes,
  /// in the case that found this.
  /// </summary>
  private static readonly TimeSpan SettleWindow = TimeSpan.FromSeconds(4);

  private DateTime? _anchorDueAt = DateTime.UtcNow + AnchorDelay;

  private int? _settlingTotal;
  private DateTime _settlingSince = DateTime.UtcNow;

  /// <summary>
  /// How often the settle takes a fresh sample. It used to take one on every
  /// frame: 117 full recounts in 4 s, about 0.8 s of game-thread time per
  /// login (measured 5 Dec 2026). At 1 s it takes about 5. The anchor can come
  /// up to 1 s later. It cannot come earlier, because the total only climbs
  /// during loading, so no change can hide between two samples.
  /// </summary>
  private static readonly TimeSpan SettleSampleInterval = TimeSpan.FromSeconds(1);

  /// <summary>
  /// Separate from DataService's own throttle clock. A forced recount resets
  /// that clock, so it cannot also time these samples.
  /// </summary>
  private DateTime _lastSettleSample = DateTime.MinValue;

  public Task StartAsync(CancellationToken cancellationToken)
  {
    _framework.Update += OnFrameworkUpdate;
    _clientState.Login += OnLogin;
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
    ResetSession();
    _anchorDueAt = DateTime.UtcNow + AnchorDelay;
  }

  /// <summary>
  /// Anchors the session shortly after login rather than waiting for the window
  /// to be opened. Costs one quest tree walk, once per login -- without it the
  /// baseline is whatever the total happened to be when the user first looked,
  /// so quests completed before that never counted.
  /// </summary>
  private void OnFrameworkUpdate(IFramework framework)
  {
    // The native windows have no tick of their own: NativeAddon.OnUpdate fires
    // once when the addon opens and never again. So the recount is driven from
    // here, where there genuinely is a frame loop — otherwise the totals only
    // move while the classic window happens to be open, which is exactly how
    // they came to be frozen for anyone who had moved on from it.
    //
    // Throttled inside UpdateQuestData, so this costs a comparison per frame
    // and a tree walk every five seconds.
    if (_clientState.IsLoggedIn) _dataService.UpdateQuestData();

    if (_sessionBaseline is not null)
    {
      SaveSessionQuests();
      WatchMsqCompletion();
      return;
    }

    if (_anchorDueAt is null) return;
    DateTime now = DateTime.UtcNow;
    if (!_clientState.IsLoggedIn || now < _anchorDueAt.Value) return;

    // Everything below runs only on a frame that takes a fresh sample. Between
    // samples the cached total always equals _settlingTotal, so a check on
    // those frames would pass the settle on a figure up to one interval old.
    if (now - _lastSettleSample < SettleSampleInterval) return;
    _lastSettleSample = now;

    // Forced: this sets the baseline every later figure is measured against,
    // so a throttled skip here would anchor on a stale total.
    _dataService.UpdateQuestData(true);

    int total = TotalComplete;
    if (total <= 0) return;

    // Wait for the figure to stop moving. A total still climbing is the game
    // finishing its load, not the player finishing quests.
    if (_settlingTotal != total)
    {
      _settlingTotal = total;
      _settlingSince = now;
      return;
    }

    if (now - _settlingSince < SettleWindow) return;

    // A session that a reload or update interrupted keeps its count and its
    // start time. A new session has a count of zero and no start time.
    PlaytimeRecord? record = _playtime.Current;
    _sessionBaseline = total - (record?.SessionQuests ?? 0);
    _countingSince = record?.SessionCountingSince ?? DateTime.Now;
    _anchorDueAt = null;

    if (record is not null)
    {
      record.SessionCountingSince = _countingSince;
      _playtime.SaveSession();
    }

    _logger.Debug($"[Pacing] Session anchored at {total} completed, {SessionQuests} already this session.");
  }

  /// <summary>Saves the session's quest count when it changes, so a reload continues from it.</summary>
  private void SaveSessionQuests()
  {
    if (_playtime.Current is not { SessionOpen: true } record) return;

    int quests = SessionQuests;
    if (record.SessionQuests == quests) return;

    record.SessionQuests = quests;
    _playtime.SaveSession();
  }

  /// <summary>
  /// Completion total when this session's clock started. Null until the quest
  /// tree has actually been populated — taking it at login would read zero and
  /// make the whole session look like progress.
  /// </summary>
  private int? _sessionBaseline;

  private DateTime? _countingSince;

  /// <summary>
  /// True after the settled quest tree has shown at least one Main Scenario
  /// quest left this session. Only a change from incomplete to complete that the
  /// plugin sees gives the playtime of the final quest. A character that is
  /// already complete at login never sets this.
  /// </summary>
  private bool _msqSeenIncomplete;

  /// <summary>The completion total at the last check, so the MSQ is read only when it can have changed.</summary>
  private int _msqCheckedAtTotal = -1;

  /// <summary>
  /// Saves the playtime at the moment the last Main Scenario quest finishes.
  /// Runs only after the session anchor, so the tree is settled: a tree that is
  /// still loading reads as incomplete and must not count as the player's state.
  /// </summary>
  private void WatchMsqCompletion()
  {
    int total = TotalComplete;
    if (total == _msqCheckedAtTotal) return;
    _msqCheckedAtTotal = total;

    IReadOnlyList<ExpansionProgress> msq = _dataService.MsqProgress;
    int done = msq.Sum((e) => e.NumComplete);
    int all = msq.Sum((e) => e.Total);
    if (all <= 0) return;

    if (done < all)
    {
      _msqSeenIncomplete = true;
      return;
    }

    if (!_msqSeenIncomplete) return;

    _msqSeenIncomplete = false;
    _playtime.RecordMsqComplete(done);
  }

  public DateTime? CountingSince => _countingSince;

  public int TotalComplete => _dataService.ExpansionProgress.Sum((e) => e.NumComplete);

  public bool HasLifetimePlaytime => _playtime.Current?.LifetimePlaytime > TimeSpan.Zero;

  public int SessionQuests
    => _sessionBaseline is null ? 0 : Math.Max(TotalComplete - _sessionBaseline.Value, 0);

  public double? SessionMinutesPerQuest
  {
    get
    {
      int quests = SessionQuests;
      if (quests <= 0) return null;

      TimeSpan played = _playtime.Current?.SessionPlaytime ?? TimeSpan.Zero;
      if (played <= TimeSpan.Zero) return null;

      return played.TotalMinutes / quests;
    }
  }

  public double? MsqMinutesPerQuest
  {
    get
    {
      PlaytimeRecord? record = _playtime.Current;
      TimeSpan lifetime = record?.LifetimePlaytime ?? TimeSpan.Zero;
      if (lifetime <= TimeSpan.Zero) return null;

      IReadOnlyList<ExpansionProgress> progress = _dataService.MsqProgress;
      int msq = progress.Sum((e) => e.NumComplete);
      if (msq <= 0) return null;

      // After the final quest, playtime keeps rising but the quest count does
      // not, so the live figure would grow with every hour of other play. Use
      // the playtime saved when the last quest finished. With no saved value
      // for this quest count, show nothing rather than a figure that drifts.
      int all = progress.Sum((e) => e.Total);
      if (msq >= all)
      {
        if (record!.MsqCompleteCount == msq && record.MsqCompletePlaytime is { } atComplete)
          return atComplete.TotalMinutes / msq;
        return null;
      }

      return lifetime.TotalMinutes / msq;
    }
  }

  public double? OverallMinutesPerQuest
  {
    get
    {
      TimeSpan lifetime = _playtime.Current?.LifetimePlaytime ?? TimeSpan.Zero;
      if (lifetime <= TimeSpan.Zero) return null;

      int total = TotalComplete;
      if (total <= 0) return null;

      return lifetime.TotalMinutes / total;
    }
  }

  /// <summary>Drops the session anchor so the next login starts a fresh count.</summary>
  public void ResetSession()
  {
    _sessionBaseline = null;
    _countingSince = null;
    _msqSeenIncomplete = false;
    _msqCheckedAtTotal = -1;

    // Clear the settling state too, or the next anchor compares against the
    // previous character's total and settles instantly on a wrong figure.
    _settlingTotal = null;
    _settlingSince = DateTime.UtcNow;
    _lastSettleSample = DateTime.MinValue;

    _logger.Debug("[Pacing] Session baseline cleared.");
  }

  /// <summary>"14m 20s per quest".</summary>
  public static string Format(double minutesPerQuest)
  {
    int totalSeconds = (int)Math.Round(minutesPerQuest * 60.0);
    return $"{totalSeconds / 60}m {totalSeconds % 60}s per quest";
  }
}
