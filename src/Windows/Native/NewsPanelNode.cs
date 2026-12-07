using FFXIVClientStructs.FFXIV.Component.GUI;

namespace TimeMemoria.Windows.Native;

/// <summary>
/// Character, playtime, pacing and world state — the same things the ImGui News
/// tab gathers.
///
/// Rows are pooled and rewritten each update rather than rebuilt, since most of
/// this changes as you play: pacing moves with every quest, and the feed lines
/// change when it next polls.
/// </summary>
public class NewsPanelNode : TabPanelNode
{
  /// <summary>
  /// The three parts of this panel. /tm shows all three in one scroll. The TMv4
  /// preview shows each part as its own row in the left list (Haven, 6 Dec 2026).
  /// </summary>
  [Flags]
  public enum NewsParts
  {
    News = 1,
    ActiveEvents = 2,
    WhatsNew = 4,
    All = News | ActiveEvents | WhatsNew
  }

  /// <summary>The parts to draw. All by default, which is the /tm News tab.</summary>
  public NewsParts Parts { get; init; } = NewsParts.All;

  /// <summary>
  /// A part shown alone gets no heading of its own. The window already shows
  /// the row name above the panel. The News part keeps its headings, because it
  /// has five sections.
  /// </summary>
  private bool Alone => Parts is NewsParts.ActiveEvents or NewsParts.WhatsNew;

  private const float RowHeight = 20.0f;
  private const float LabelWidth = 190.0f;
  private const float ValueWidth = 260.0f;

  /// <summary>
  /// Size of the row pool. Was 26, then 48; What's New folded in and brought a
  /// list with it, at two rows a quest. The headroom is deliberate — Maintenance
  /// and the per-event end dates are the next parity pass and land here too.
  /// </summary>
  private const int MaxRows = 160;

  /// <summary>
  /// How many new quests get rows before the rest become a count.
  ///
  /// <see cref="IQuestSnapshotService.Additions"/> is never pruned — it is the
  /// record of everything seen since the baseline, so it grows with every patch
  /// and nothing ever takes anything out of it. A virtualised list did not care.
  /// A fixed pool does, so the pool bounds what it draws and says how much it
  /// left out rather than silently stopping, which is the mistake the old
  /// twenty-six-row ceiling made.
  /// </summary>
  private const int MaxQuestsListed = 60;

  /// <summary>Whether a heading has been drawn yet this refresh: the first one gets no gap.</summary>
  private bool _headingDrawn;

  /// <summary>Set when a row changed height this refresh, so the list is laid out again.</summary>
  private bool _relayout;

  public required IPlaytimeService Playtime { get; init; }
  public required IPacingService Pacing { get; init; }
  public required IFestivalService Festivals { get; init; }
  public required INewsService News { get; init; }
  public required ILanguageService Language { get; init; }
  public required IQuestSnapshotService Snapshot { get; init; }
  public required IQuestPatchService PatchService { get; init; }
  public required IPlayerState PlayerState { get; init; }
  public required IDataService DataService { get; init; }
  public required ILogger Logger { get; init; }

  private readonly ScrollingNode<VerticalListNode> _scroll;
  private readonly List<(HorizontalListNode Container, TextNode Label, TextNode Value)> _rows = [];

  /// <summary>
  /// The Lodestone link on Maintenance and Active Events (Classic's "[read]").
  /// A small button, like Eat on the Bonuses tab, rather than a
  /// SelectableTextNode, which draws a full list-row hover bar. It follows the
  /// end of the title text on the title row (see Set). Haven, 18 Nov 2026: a
  /// slot between label and title, and a button over the detail line, both
  /// looked wrong.
  /// </summary>
  private const float LinkWidth = 48.0f;
  private readonly List<TextButtonNode> _links = [];
  private readonly string?[] _linkUrls = new string?[MaxRows];

  /// <summary>Rows drawn last time, so the scroll range is only re-measured when it moved.</summary>
  private int _lastRowCount = -1;

  /// <summary>Latched, because Refresh runs every frame and an unlatched log would flood.</summary>
  private bool _overflowLogged;

  public NewsPanelNode()
  {
    // Scrolled rather than sized to fit. The content is genuinely variable —
    // expansions drop out of Story Remaining as they are finished, festivals
    // come and go — and the panel is handed a fixed rectangle by the addon,
    // which at the minimum window height is around eighteen rows. Nothing here
    // clips, so without scrolling the surplus does not vanish quietly: it draws
    // over the window's own chrome.
    //
    // ContentNode properties are set before Size, as ScrollingNode requires.
    _scroll = new ScrollingNode<VerticalListNode> { IsVisible = true, AutoHideScrollBar = true };

    // FitContents makes the list measure only its *visible* children, which is
    // what makes hiding spare rows shrink the scroll range instead of leaving
    // empty space to scroll through.
    _scroll.ContentNode.ItemSpacing = 1.0f;
    _scroll.ContentNode.FitContents = true;
    _scroll.AttachNode(this);

    for (int i = 0; i < MaxRows; i++)
    {
      HorizontalListNode container = new()
      {
        Size = new Vector2(LabelWidth + ValueWidth, RowHeight),
        IsVisible = true
      };

      TextNode label = MakeText(LabelWidth, AlignmentType.Left);
      TextNode value = MakeText(ValueWidth, AlignmentType.Left);

      // Attached to the row, not added to its list, so it takes no place in the
      // layout: it draws over the start of the label column. Only rows whose
      // label is empty get a URL (the detail line under a title).
      int index = i;
      TextButtonNode link = new()
      {
        Size = new Vector2(LinkWidth, RowHeight),
        Position = new Vector2(0.0f, 0.0f),
        String = "Read",
        IsVisible = false,
        OnClick = () => { if (_linkUrls[index] is { } url) Dalamud.Utility.Util.OpenLink(url); }
      };

      container.AddNode(label);
      container.AddNode(value);
      link.AttachNode(container);

      _scroll.ContentNode.AddNode(container);
      _rows.Add((container, label, value));
      _links.Add(link);
    }

    // Here rather than in OnShown, which would throw away the player's scroll
    // position every time they tabbed away and came back.
    _scroll.ScrollToStart();
  }

  public override void Refresh()
  {
    News.Poll();
    NewsEvent? newsData = News.Latest;

    int row = 0;
    _headingDrawn = false;
    _relayout = false;

    if (Parts.HasFlag(NewsParts.News)) DrawNews(ref row, newsData);
    if (Parts.HasFlag(NewsParts.ActiveEvents)) DrawEvents(ref row, newsData);
    if (Parts.HasFlag(NewsParts.WhatsNew)) DrawWhatsNew(ref row);

    HideUnusedRows(row);
  }

  /// <summary>Character, Playtime, Pacing, Story Remaining and Maintenance.</summary>
  private void DrawNews(ref int row, NewsEvent? newsData)
  {
    SetHeading(ref row, "Character");

    if (PlayerState.IsLoaded)
    {
      Set(ref row, "Commendations", PlayerState.PlayerCommendations.ToString());
      Set(ref row, "Delivery Moogle", $"carrier level {PlayerState.DeliveryLevel}");

      List<string> standing = [];
      if (PlayerState.IsBattleMentor) standing.Add("Battle Mentor");
      if (PlayerState.IsTradeMentor) standing.Add("Trade Mentor");
      if (PlayerState.IsMentor && standing.Count == 0) standing.Add("Mentor");
      if (PlayerState.IsNovice) standing.Add("Novice");
      if (PlayerState.IsReturner) standing.Add("Returner");

      Set(ref row, "Status", standing.Count > 0 ? string.Join(", ", standing) : "—");
    }
    else
    {
      Set(ref row, "No character loaded", "");
    }

    SetHeading(ref row, "Playtime");

    PlaytimeRecord? record = Playtime.Current;
    if (record is not null && record.LifetimePlaytime > TimeSpan.Zero)
    {
      TimeSpan total = record.LifetimePlaytime;
      Set(ref row, "Lifetime", $"{(int)total.TotalDays}d {total.Hours}h {total.Minutes}m");

      // The figure is exactly as old as the last /playtime, and this plugin
      // will not run that for you.
      //
      // "recorded" stays, unlike "sample" below. It is not a word invented to
      // fill a column -- it names what the value is, an age, and it is the same
      // convention the companion window uses for its Collectables readings
      // ("Gathered  7  1d ago"). Classic spells the whole timestamp out because
      // ImGui gives it a full line to do it in; two columns do not have room for
      // that sentence, and the age is the part that matters.
      Set(ref row, "recorded",
        record.LifetimePlaytimeUpdatedUtc.HasValue
          ? Ago(DateTime.UtcNow - record.LifetimePlaytimeUpdatedUtc.Value)
          : "age unknown");
    }
    else
    {
      Set(ref row, "Lifetime", "run /playtime once to record it");
    }

    SetHeading(ref row, "Pacing");

    // "Counting since" rather than "session started": this is when the baseline
    // was taken, which a plugin reload resets. Calling it the start of the
    // session would be a small lie on any day the plugin was reloaded.
    if (Pacing.CountingSince is { } since) Set(ref row, "Counting since", since.ToString("HH:mm"));

    Set(ref row, $"This session ({Pacing.SessionQuests})", Rate(Pacing.SessionMinutesPerQuest));
    Set(ref row, "Overall", Rate(Pacing.OverallMinutesPerQuest));

    // What the overall figure is drawn from. Without it "15m per quest" is a
    // number with nothing behind it — it could be six quests or six thousand,
    // and those are not the same claim.
    //
    // Blank label for the same reason as "recorded" above: Classic writes this
    // as an unlabelled line under Overall pacing, and "sample" was a word this
    // window invented to fill a column.
    Set(ref row, "",
      Pacing.HasLifetimePlaytime
        ? $"across {Pacing.TotalComplete} completed quests"
        : "Run /playtime once to enable overall pacing.");

    Set(ref row, "Main Scenario", Rate(Pacing.MsqMinutesPerQuest));

    // Straight after Pacing, because the two are one thought: a rate, then what
    // that rate buys. Active Events stays last as the one section with no upper
    // bound on its length, so every fixed row above it keeps a stable position.
    SetHeading(ref row, "Story Remaining");

    StoryEstimate.Result story = StoryEstimate.Build(DataService.MsqProgress, Pacing.MsqMinutesPerQuest);

    if (story.Complete)
    {
      Set(ref row, "", "Every Main Scenario quest is complete.");
    }
    else
    {
      if (story.Gate is { } gate) Set(ref row, "", gate);

      // Two leading spaces mark these as subordinate to the heading, standing in
      // for the indentation the ImGui window bakes into its own strings.
      foreach (StoryEstimate.Line line in story.Lines)
        Set(ref row, $"  {line.Name}", $"{line.Left}   {line.Estimate}");

      if (story.Total is { } total)
      {
        Set(ref row, "", total);
        Set(ref row, "", story.TotalTail ?? "");
      }
      else
      {
        Set(ref row, "", "Run /playtime once to enable estimates.");
      }
    }

    // Both sections below need the feed, which Classic's News tab reads and
    // this panel never did -- Active Events used to be built from
    // Festivals.GetActive() alone, which is why it could only ever say
    // "running" and never an end date. See Docs/native-parity.md.
    SetHeading(ref row, "Maintenance");

    if (newsData is null)
    {
      Set(ref row, "", News.IsLoading ? "Loading world state..." : "No world state available.");
    }
    else
    {
      MaintenanceStatus.Result maintenance = MaintenanceStatus.Build(newsData);

      if (maintenance.Current is null)
      {
        Set(ref row, "", "No upcoming maintenance.");
      }
      else
      {
        MaintenanceStatus.Current m = maintenance.Current;

        Set(ref row, m.State switch
        {
          MaintenanceStatus.State.ServersDown => "[Servers down]",
          MaintenanceStatus.State.Upcoming => "[Upcoming]",
          _ => "[Completed]"
        }, m.Title, m.Url);

        if (m.Remaining is not null) Set(ref row, "", m.Remaining);
        if (m.StartsAt is not null) Set(ref row, "", m.StartsAt);
        if (m.EndsAt is not null) Set(ref row, "", m.EndsAt);
      }

      if (maintenance.Last is not null)
      {
        Set(ref row, "Last", maintenance.Last.Title, maintenance.Last.Url);
        if (maintenance.Last.Ended is not null) Set(ref row, "", maintenance.Last.Ended);
      }
    }

  }

  private void DrawEvents(ref int row, NewsEvent? newsData)
  {
    if (!Alone) SetHeading(ref row, "Active Events");

    if (newsData is null)
    {
      // Falls back to the client-only read pass 1 shipped with, since there is
      // nothing to reconcile against without the feed.
      List<ActiveFestival> festivals = Festivals.GetActive();
      if (festivals.Count == 0)
      {
        Set(ref row, "Nothing running", "");
      }
      else
      {
        foreach (ActiveFestival festival in festivals)
          Set(ref row, festival.DisplayName,
            festival.Phase > 0 ? $"running — stage {festival.Phase}" : "running");
      }
    }
    else
    {
      if (newsData.LastUpdated > 0) Set(ref row, "", TimeFormat.FeedUpdated(newsData.LastUpdated, Language.Current));

      EventsSummary.Result summary = EventsSummary.Build(newsData, Festivals.GetActive());

      if (summary.Lines.Count == 0)
      {
        Set(ref row, "Nothing running", "");
      }
      else
      {
        foreach (EventsSummary.Line line in summary.Lines)
        {
          Set(ref row, line.State == EventsSummary.State.Active ? "[Active]" : "[Upcoming]", line.Title, line.Url);
          if (line.Timing is not null) Set(ref row, "", line.Timing);
        }
      }

      if (summary.Footer is not null)
      {
        Set(ref row, "", summary.Footer);
      }
    }

    // What's New, folded in from the panel that used to sit below this one.
    //
    // It is a quest-table diff, not a feed: the plugin snapshots every quest id
    // the client knows and reports which ids appeared afterwards. That is worth
    // keeping — nothing outside the game can tell you either half of it — but
    // between content patches it has exactly one line to say, and it was being
    // paid forty percent of the tab's height to say it. Now the line lives here
    // and the list appears below only when there is something in it.
    //
    // Below Active Events rather than above: the line describes the list that
    // renders directly beneath this panel, and the two reading as one thing is
    // the whole point. Only this row's position becomes variable — every fixed
    // row above Active Events keeps the stable position that ordering bought.
  }

  private void DrawWhatsNew(ref int row)
  {
    if (!Alone) SetHeading(ref row, "What's New");

    List<NewQuest> added = FilterAvailable(Snapshot.Additions);

    // Only the quests still to do (Haven, 7 Dec 2026: "If we have completed a
    // quest it shouldnt be in this list"). The first line still counts every
    // new quest, so the done ones are not lost from view. Read live: the record
    // says when a quest appeared, not whether you have since finished it.
    List<NewQuest> additions = [.. added.Where((q) => !QuestManager.IsQuestComplete(q.Id))];
    int done = added.Count - additions.Count;

    SetWide(ref row, added.Count == 0
      ? $"Nothing new since {Snapshot.BaselineDate} — baseline {Snapshot.KnownQuests} quests, build {Snapshot.GameVersion}"
      : additions.Count == 0
        ? $"{added.Count} quest{(added.Count == 1 ? "" : "s")} added since {Snapshot.BaselineDate}. You have done all of them."
        : $"{added.Count} quest{(added.Count == 1 ? "" : "s")} added since {Snapshot.BaselineDate}. {done} done, {additions.Count} still to do.");

    // Seasonal quests not yet available are filtered out above by
    // SeasonalAvailability -- see FilterAvailable. This covers what that gate
    // cannot see: a non-seasonal quest, with no Festival id to detect it by,
    // that still shipped before it was actually playable. Only worth stating
    // when there is a list to qualify.
    if (additions.Count > 0)
      SetWide(ref row, "  A quest with no seasonal tag can still ship before it's actually playable — not detectable yet.");

    // Two rows a quest, title then detail. One row would run a long title
    // straight through its own detail text, because nothing in this panel clips
    // — overflow draws rather than truncating, so a collision is silent.
    foreach (NewQuest quest in additions.Take(MaxQuestsListed))
    {
      SetWide(ref row, $"  {quest.Title}");

      // "patch unknown" is not a failure state to hide. quest-patches.json is
      // fetched from Garland Tools after the fact, so a quest is genuinely
      // unmapped between a patch landing and the map being refreshed, and that
      // is exactly what separates "new to the game" from "new to this plugin".
      string patch = PatchService.GetPatch([quest.Id]) is { } p ? $"Patch {p}" : "patch unknown";

      SetWide(ref row, $"    Lv {quest.Level}  •  {quest.Expansion} › {quest.Section}  •  {patch}  •  seen {quest.SeenOn}");
    }

    if (additions.Count > MaxQuestsListed)
      SetWide(ref row, $"  …and {additions.Count - MaxQuestsListed} more, not listed here.");
  }

  private void HideUnusedRows(int row)
  {

    // The container has to go, not just its text. FitContents measures visible
    // children, so a container left visible around two hidden labels still
    // claims its full height — which is exactly how the companion window's
    // scroll range came to describe thirty-four rows when seventeen were in use.
    int used = row;

    for (; row < _rows.Count; row++)
    {
      (HorizontalListNode container, TextNode label, TextNode value) = _rows[row];
      container.IsVisible = label.IsVisible = value.IsVisible = false;
      SetLink(row, null);
    }

    // Guarded on the count because Refresh runs every frame and re-measuring
    // walks all forty-eight children. The scroll range only becomes wrong when
    // the number of rows moves, which is when an expansion finishes or a
    // festival starts — not between two frames of standing still.
    if (used != _lastRowCount || _relayout)
    {
      _lastRowCount = used;
      _scroll.ContentNode.UpdateLayout();
      _scroll.UpdateLayout();
    }
  }

  /// <summary>
  /// Drops any addition still SeasonalAvailability.NotYetAvailable -- shipped
  /// by a patch but gated behind an event that has never run. Once that event
  /// starts, the quest is Available and reappears here on its own; nothing
  /// needs to notice the transition.
  ///
  /// Calls TimeMemoria.Services.DataService's static classifier by its full
  /// name -- this class's own <see cref="DataService"/> property (the plugin's
  /// data service instance) shadows the type name, so an unqualified reference
  /// would resolve to the wrong thing.
  /// </summary>
  private List<NewQuest> FilterAvailable(IReadOnlyList<NewQuest> additions)
  {
    HashSet<uint> activeNow = [.. Festivals.GetActive().Select((f) => f.Id)];

    return [.. additions.Where((q) =>
      TimeMemoria.Services.DataService.ClassifySeasonalAvailability(
        q.FestivalId, activeNow.Contains(q.FestivalId), Festivals.WasEverActive(q.FestivalId))
        != SeasonalAvailability.NotYetAvailable)];
  }

  /// <summary>
  /// Shows the row's Read button for a URL, or hides it. Written only when the
  /// URL changes: Refresh runs often, and a tooltip change rebuilds the addon's
  /// collision list.
  /// </summary>
  private void SetLink(int row, string? url)
  {
    if (string.IsNullOrWhiteSpace(url)) url = null;
    if (_linkUrls[row] == url) return;

    _linkUrls[row] = url;
    _links[row].IsVisible = url is not null;
    _links[row].TextTooltip = url ?? "";
  }

  private void SetHeading(ref int row, string text)
  {
    if (Exhausted(row)) return;

    SetLink(row, null);
    (HorizontalListNode container, TextNode label, TextNode value) = _rows[row++];

    container.IsVisible = true;

    label.IsVisible = true;
    label.String = text;

    value.IsVisible = false;

    _relayout |= NativeTheme.ShapeRow(container, label, RowHeight, heading: true, first: !_headingDrawn);
    _headingDrawn = true;
  }

  /// <summary>
  /// One line that starts at the left edge instead of in the value column.
  ///
  /// The label column is 190px and the value column begins after it, so a long
  /// sentence written as a value loses that much of the row before its first
  /// character. Nothing here clips — MakeText sets no Ellipsis flag and no wrap
  /// — so text simply draws past its box; putting the sentence in the label node
  /// and hiding the value gives it the whole width to overflow into, which at the
  /// 700px minimum window is the difference between fitting and not.
  /// </summary>
  private void SetWide(ref int row, string text)
  {
    if (Exhausted(row)) return;

    SetLink(row, null);
    (HorizontalListNode container, TextNode label, TextNode value) = _rows[row++];

    container.IsVisible = true;

    label.IsVisible = true;
    label.String = text;

    value.IsVisible = false;

    _relayout |= NativeTheme.ShapeRow(container, label, RowHeight, heading: false, first: false);
  }

  /// <summary>
  /// Every row in the theme's text colour. Secondary lines used to be grey, which
  /// fell below 4.5:1 on several themes; their wording already says what they are.
  /// </summary>
  private void Set(ref int row, string name, string text, string? url = null)
  {
    if (Exhausted(row)) return;

    SetLink(row, url);
    (HorizontalListNode container, TextNode label, TextNode value) = _rows[row++];

    container.IsVisible = label.IsVisible = value.IsVisible = true;

    label.String = name;
    value.String = text;
    value.TextColor = NativeTheme.Text;

    // The Read button goes straight after the title text, as Classic's
    // "[read]" follows its title. Measured with the game's own text measure,
    // so it follows the title at any width. Attached, not in the row's list,
    // so the row's layout does not move it.
    if (_linkUrls[row - 1] is not null)
    {
      float start = value.X > 0 ? value.X : LabelWidth;
      _links[row - 1].Position = new Vector2(start + value.GetTextDrawSize(text).X + 8.0f, 0.0f);
    }

    _relayout |= NativeTheme.ShapeRow(container, label, RowHeight, heading: false, first: false);
  }

  /// <summary>
  /// Whether the pool has run out, which should never happen at forty-eight rows.
  ///
  /// It says so when it does. Both row primitives used to return silently here,
  /// so the panel simply ended early and nothing on screen or in the log
  /// suggested anything was missing — which is how the old ceiling of
  /// twenty-six went unnoticed until the two windows were compared by hand.
  /// </summary>
  private bool Exhausted(int row)
  {
    if (row < _rows.Count) return false;

    if (!_overflowLogged)
    {
      _overflowLogged = true;
      Logger.Debug($"[News] Row pool exhausted at {_rows.Count}; the panel is showing less than it has.");
    }

    return true;
  }

  /// <summary>
  /// A pace, in the same words the ImGui window uses.
  ///
  /// This panel had its own formatter, rounded to the minute. That was harmless
  /// while the number appeared once, and stopped being harmless when Story
  /// Remaining began quoting the same rate three rows below it: "28m per quest"
  /// directly above "at your rate of 28m 16s per quest" is one panel visibly
  /// disagreeing with itself about a figure it computed once.
  /// </summary>
  private static string Rate(double? minutes)
    => minutes is null or <= 0 ? "—" : PacingService.Format(minutes.Value);

  private static string Ago(TimeSpan span)
  {
    if (span < TimeSpan.Zero || span.TotalMinutes < 1) return "just now";
    if (span.TotalHours < 1) return $"{(int)span.TotalMinutes}m ago";
    if (span.TotalDays < 1) return $"{(int)span.TotalHours}h ago";

    return $"{(int)span.TotalDays}d ago";
  }

  protected override void OnSizeChanged()
  {
    base.OnSizeChanged();

    // Only the frame. The content node's width is the scroller's business and
    // its height is FitContents', so setting either here would fight them.
    _scroll.Size = new Vector2(Width, Height);
    _scroll.Position = new Vector2(0.0f, 0.0f);
  }

  private static TextNode MakeText(float width, AlignmentType alignment) => new()
  {
    Size = new Vector2(width, RowHeight),
    String = "",
    AlignmentType = alignment,
    FontSize = 12,
    IsVisible = true
  };
}
