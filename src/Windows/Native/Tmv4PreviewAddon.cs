#if DEBUG
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Text.ReadOnly;

namespace TimeMemoria.Windows.Native;

/// <summary>
/// Debug builds only: the TMv4 layout, to see it in game before TMv4 exists.
/// Opened with "/tm v4". Never shipped.
///
/// The shape follows DailyDuty 6.1 (reviewed 1 Dec 2026): one search box, a
/// grouped list on the left, and the selected row's detail on the right with
/// Progress and Quests tabs. It reads the same services as the main window, so
/// every number matches it. It is a look, not a feature: nothing here is wired
/// into Settings, and it reuses the existing row nodes as they are.
/// </summary>
public unsafe class Tmv4PreviewAddon : NativeAddon
{
  private const float BarHeight = 28.0f;
  private const float Gap = 8.0f;
  private const int MissingShown = 40;
  private const int HuntLines = 16;

  public required IDataService DataService { get; init; }
  public required IQuestPatchService PatchService { get; init; }
  public required IQuestMapService MapService { get; init; }
  public required IAchievementService Achievements { get; init; }
  public required DutyShorthands Duties { get; init; }

  // For the News, Active Events and What's New rows. Each row shows one part of
  // the /tm News panel (Haven, 6 Dec 2026: three separate tabs again).
  public required IPlaytimeService Playtime { get; init; }
  public required IPacingService Pacing { get; init; }
  public required IFestivalService Festivals { get; init; }
  public required INewsService News { get; init; }
  public required ILanguageService Language { get; init; }
  public required IQuestSnapshotService Snapshot { get; init; }
  public required IPlayerState PlayerState { get; init; }
  public required ILogger Logger { get; init; }

  // For the Progression and Settings rows.
  public required IClassJobProgressService ProgressService { get; init; }
  public required ILedgerExportService LedgerExport { get; init; }
  public required Configuration Config { get; init; }
  public required IQuestJournalService Journal { get; init; }
  public required IFeatureService Features { get; init; }
  public required ITocService Toc { get; init; }

  /// <summary>The plugin's data folder. The What's New row reads release-notes from it.</summary>
  public required string DataDirectory { get; init; }

  /// <summary>The title bar gear: the same swap to /tmmini that /tm's gear does.</summary>
  public System.Action? OnSwapRequested { get; init; }

  private const int DutyRows = 3;
  private const float DutyRowHeight = 26.0f;

  // A search that names a duty (TEA, A8S, or part of its name) shows the duty
  // above the quests, with a button to its wiki page. Name, type and level only.
  private readonly List<(TextNode Text, TextButtonNode Wiki)> _dutyRows = [];
  private readonly string[] _dutyNames = new string[DutyRows];

  /// <summary>What a left-hand row stands for. Quest rows carry their quests in the node itself.</summary>
  private enum RowKind { Quests, AchievementTotal, HuntGroups, Gathered, Crafted, Duties, Panel }

  private readonly Dictionary<QuestData, RowKind> _kinds = [];

  /// <summary>Panel rows (RowKind.Panel) and the panel each one shows in the right pane.</summary>
  private readonly Dictionary<QuestData, TabPanelNode> _panels = [];

  /// <summary>The panel on screen, refreshed once a second. Null when a quest or achievement row is shown.</summary>
  private TabPanelNode? _shownPanel;

  /// <summary>Category rows left out of the totals. Drawn dimmed, and still named "(not counted)".</summary>
  private readonly HashSet<QuestData> _notCounted = [];

  /// <summary>The Overall row. On the Progress tab it shows the whole Overview table.</summary>
  private QuestData? _overall;

  private TextInputNode? _search;
  private NodeBase? _pane;
  private OverviewPanelNode? _overview;
  private TextButtonNode? _wiki;
  private NestableTreeListNode<QuestData, CategoryTreeItemNode>? _tree;
  private TextNode? _heading;
  private TabBarNode? _detailTabs;
  private TextNode? _bigCount;
  private TextNode? _summary;
  private TextNode? _listHeading;
  private TabBarNode? _filterTabs;
  private ListNode<Types.Quest, QuestListItemNode>? _list;
  private readonly List<TextNode> _huntLines = [];

  // The right pane's frame, kept so each view can lay its nodes out from the top
  // instead of leaving the space of nodes it hides.
  private float _rightX;
  private float _rightWidth;
  private float _paneTop;
  private float _paneBottom;

  private QuestData? _selected;
  private string _query = "";
  private bool _questsTab;
  private int _filter; // 0 All, 1 Done, 2 To Do
  private long _refreshedSecond;

  protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan)
  {
    base.OnSetup(addon, atkValueSpan);

    DataService.UpdateQuestData(true);
    QuestListItemNode.DataService = DataService;
    QuestListItemNode.PatchService = PatchService;
    QuestListItemNode.MapService = MapService;
    CategoryTreeItemNode.IsDimmed = (row) => _notCounted.Contains(row);

    const float wikiWidth = 80.0f;

    // The frame comes from KamiToolKit's layout builder, the way DailyDuty 6.1
    // builds its config window: a search row, then a split that fills the rest.
    // The split's two sections are plain containers. The tree and the detail
    // pane attach to them directly, so the builder sizes the frame and the
    // detail views keep their own placement inside it.
    SearchInputNode search = null!;
    TextButtonNode wikiButton = null!;
    RatioSplitNode split = null!;
    HorizontalListNode searchRow = null!;

    ILayoutNode frame = NativeUiBuilder.Create(ContentSize, ContentStartPosition, root => root
        .HorizontalList(row => row
            .Search(OnSearchChanged, out search, configure: (n) => n.Size = new Vector2(ContentSize.X - wikiWidth - Gap, BarHeight))
            .TextButton("Wiki", () => Windows.MainWindow.OpenWikiSearch(_query), out wikiButton,
              (n) => n.Size = new Vector2(wikiWidth, BarHeight)),
          out searchRow)
        .Spacer(Gap)
        .RatioSplit([0.34f, 0.66f], out split, (s) =>
          {
            s.FitContents = false;
            s.LayoutFill = LayoutFill.Both;
          },
          (_) => { }, (_) => { }));
    frame.AttachNode(this);

    search.PlaceholderString = "Search . . .";
    search.AutoSelectAll = true;
    wikiButton.TextTooltip = "Search the FFXIV wiki. Shorthand works too — A8S, TEA, DRS.";
    searchRow.ItemSpacing = Gap;
    // HorizontalList measures its own height only after the frame has placed
    // it, so the split started at the top, over the search row (seen in game,
    // 6 Dec 2026). Set the height, then lay the frame out again before the
    // tree and the pane read their sizes.
    searchRow.Height = BarHeight;
    searchRow.UpdateLayout();
    frame.UpdateLayout();
    _search = search;
    _wiki = wikiButton;

    NodeBase leftSection = split.Nodes[0];
    _pane = split.Nodes[1];

    _tree = new NestableTreeListNode<QuestData, CategoryTreeItemNode>
    {
      Size = leftSection.Size,
      NoResultsString = "Nothing to show yet.",
      IsVisible = true,
      Sections = BuildSections(),
      OnOptionSelected = OnRowSelected
    };
    _tree.AttachNode(leftSection);

    if (OnSwapRequested is { } swap)
      AddNode(TitleBarButton.Gear(WindowNode, Size.X, "At-a-glance window (/tmmini)", swap));

    // Detail pane coordinates are local to the right section from here on.
    float rightWidth = _pane.Width;

    _heading = Text(Vector2.Zero, new Vector2(rightWidth, BarHeight), "Select a row on the left.",
      NativeTheme.HeadingFont, NativeTheme.HeadingFontSize + 2, AlignmentType.Center);

    _rightX = 0.0f;
    _rightWidth = rightWidth;
    _paneTop = BarHeight;
    _paneBottom = _pane.Height;

    _overview = new OverviewPanelNode { DataService = DataService, Achievements = Achievements, IsVisible = false };
    _overview.AttachNode(_pane);

    foreach (TabPanelNode panel in _panels.Values) panel.AttachNode(_pane);

    // Positions are set by Place* on every view change; these are only sizes.
    _detailTabs = new TabBarNode
    {
      Size = new Vector2(rightWidth, BarHeight),
      IsVisible = true,
      InitialEntries =
      [
        new TabBarEntry { Label = "Progress", OnClick = () => { _questsTab = false; ShowDetail(); } },
        new TabBarEntry { Label = "Quests", OnClick = () => { _questsTab = true; ShowDetail(); } }
      ]
    };
    _detailTabs.AttachNode(_pane);

    _bigCount = Text(Vector2.Zero, new Vector2(rightWidth, 30.0f), "", FontType.Axis, 20, AlignmentType.Center);
    _summary = Text(Vector2.Zero, new Vector2(rightWidth, 22.0f), "", FontType.Axis, NativeTheme.BodyFontSize, AlignmentType.Center);
    _listHeading = Text(Vector2.Zero, new Vector2(rightWidth, 24.0f), "", NativeTheme.HeadingFont,
      NativeTheme.HeadingFontSize, AlignmentType.Center);

    _filterTabs = new TabBarNode
    {
      Size = new Vector2(rightWidth, BarHeight),
      IsVisible = false,
      InitialEntries =
      [
        new TabBarEntry { Label = "All", OnClick = () => { _filter = 0; ShowDetail(); } },
        new TabBarEntry { Label = "Done", OnClick = () => { _filter = 1; ShowDetail(); } },
        new TabBarEntry { Label = "To Do", OnClick = () => { _filter = 2; ShowDetail(); } }
      ]
    };
    _filterTabs.AttachNode(_pane);

    _list = new ListNode<Types.Quest, QuestListItemNode>
    {
      Size = new Vector2(rightWidth, BarHeight),
      IsVisible = true,
      ShowPlaceholderString = false,
      Options = []
    };
    _list.AttachNode(_pane);

    for (int i = 0; i < DutyRows; i++)
    {
      int index = i;
      TextNode text = Text(Vector2.Zero, new Vector2(rightWidth - 90.0f, DutyRowHeight), "",
        FontType.Axis, NativeTheme.BodyFontSize, AlignmentType.Left);
      text.IsVisible = false;

      TextButtonNode wiki = new()
      {
        Size = new Vector2(72.0f, DutyRowHeight - 2.0f),
        String = "Wiki",
        TextTooltip = "Open this duty's page on the FFXIV wiki.",
        IsVisible = false,
        OnClick = () => Windows.MainWindow.OpenWikiSearch(_dutyNames[index])
      };
      wiki.AttachNode(_pane);

      _dutyRows.Add((text, wiki));
    }

    for (int i = 0; i < HuntLines; i++)
      _huntLines.Add(Text(Vector2.Zero, new Vector2(rightWidth - 40.0f, 22.0f), "",
        FontType.Axis, NativeTheme.BodyFontSize, AlignmentType.Left));

    // Opens on Overall rather than an empty pane: there is always something to read.
    _selected = _kinds.Keys.FirstOrDefault();
    ShowDetail();
  }

  private TextNode Text(Vector2 position, Vector2 size, string text, FontType font, uint fontSize, AlignmentType align)
  {
    TextNode node = new()
    {
      Position = position,
      Size = size,
      String = text,
      FontType = font,
      FontSize = fontSize,
      AlignmentType = align,
      TextFlags = TextFlags.Ellipsis,
      TextColor = NativeTheme.Text,
      IsVisible = true
    };
    node.AttachNode(_pane);
    return node;
  }

  /// <summary>
  /// Expansions, then categories, then achievements: the three ways the Overview
  /// tab already cuts the same figures, as collapsible groups instead of one
  /// long scroll.
  /// </summary>
  private List<TreeListSection<QuestData>> BuildSections()
  {
    _kinds.Clear();
    _notCounted.Clear();
    List<TreeListSection<QuestData>> sections = [];

    TreeListSection<QuestData> expansions = new() { Header = "Expansions" };

    // The figures come from ExpansionProgress, not the tree's own node: the node
    // also counts sections left out of the totals (Other Quests), so A Realm Reborn
    // read 1715/2200 here against 1628/2106 on the Overview tab. The quest lists
    // leave those sections out too, so the list and the count agree.
    HashSet<string> excluded = [.. DataService.CategoryProgress.Where((c) => c.Excluded).Select((c) => c.EnglishName)];
    IReadOnlyList<ExpansionProgress> progress = DataService.ExpansionProgress;
    List<QuestData> rows = [];

    foreach (QuestData expansion in DataService.QuestData.Categories)
    {
      if (expansion.Hide) continue;

      ExpansionProgress? figures = progress.FirstOrDefault((e) => e.Id == expansion.SortKey);
      rows.Add(new QuestData
      {
        Title = expansion.Title,
        EnglishTitle = expansion.EnglishTitle,
        SortKey = expansion.SortKey,
        NumComplete = figures?.NumComplete ?? expansion.NumComplete,
        Total = figures?.Total ?? expansion.Total,
        Categories = [.. expansion.Categories.Where((c) => !excluded.Contains(c.EnglishTitle))]
      });
    }

    QuestData overall = new()
    {
      Title = "Overall",
      EnglishTitle = "Overall",
      NumComplete = progress.Sum((e) => e.NumComplete),
      Total = progress.Sum((e) => e.Total),
      Categories = rows
    };
    _overall = overall;
    Add(expansions, overall, RowKind.Quests);

    foreach (QuestData row in rows) Add(expansions, row, RowKind.Quests);

    sections.Add(expansions);

    TreeListSection<QuestData> categories = new() { Header = "Categories" };
    foreach (CategoryProgress category in DataService.CategoryProgress)
    {
      QuestData node = new()
      {
        Title = category.Excluded ? $"{category.Name} (not counted)" : category.Name,
        EnglishTitle = category.EnglishName,
        NumComplete = category.NumComplete,
        Total = category.Total,
        Categories = [.. DataService.QuestData.Categories
          .SelectMany((e) => e.Categories)
          .Where((c) => !c.Hide && c.EnglishTitle == category.EnglishName)]
      };
      Add(categories, node, RowKind.Quests);
      if (category.Excluded) _notCounted.Add(node);
    }

    if (categories.Entries.Count > 0) sections.Add(categories);

    TreeListSection<QuestData> achievements = new() { Header = "Achievements" };

    // The same figure as the Overview tab's Achievements line. Absent until the
    // game's Achievements window has loaded this login, so the row says so.
    Add(achievements, Achievements.Totals is { } totals
      ? new QuestData { Title = "Overall", NumComplete = totals.Complete, Total = totals.Total }
      : new QuestData { Title = "Overall   (not read yet)" }, RowKind.AchievementTotal);

    int groups = Achievements.HuntGroupDefinitions.Count;
    int finished = Achievements.HuntGroupDefinitions.Count((g) =>
      Achievements.HuntGroups.TryGetValue(g.AchievementId, out HuntGroupReading? r) && r.Count >= g.Size);
    Add(achievements, new QuestData { Title = "A and S rank hunt groups", NumComplete = finished, Total = groups }, RowKind.HuntGroups);

    // No total: these counts have no fixed end, so the row shows no percentage.
    Add(achievements, new QuestData { Title = Tally("Gathered collectables", Achievements.Gathered) }, RowKind.Gathered);
    Add(achievements, new QuestData { Title = Tally("Crafted collectables", Achievements.Crafted) }, RowKind.Crafted);
    Add(achievements, new QuestData { Title = Tally("Duties completed", Achievements.Duties) }, RowKind.Duties);
    sections.Add(achievements);

    // The three parts of the /tm News panel, each its own row. The panels are
    // made here and attached to the right pane in OnSetup, after the pane exists.
    TreeListSection<QuestData> updates = new() { Header = "Updates" };
    AddPanel(updates, "News", NewsPanelNode.NewsParts.News);
    AddPanel(updates, "Active Events", NewsPanelNode.NewsParts.ActiveEvents);
    // Quests the game added since the baseline. Was "What's New"; that name is
    // now the plugin's own release notes (Haven, 6 Dec 2026).
    AddPanel(updates, "Newest Quests", NewsPanelNode.NewsParts.WhatsNew);
    AddPanel(updates, "What's New", new ReleaseNotesPanelNode { DataDirectory = DataDirectory, IsVisible = false });
    sections.Add(updates);

    // Class and job levels, and the ledger export. Its own group: it is about
    // the character, not about quests or the plugin.
    TreeListSection<QuestData> character = new() { Header = "Character" };
    AddPanel(character, "Progression", new ProgressionPanelNode
    {
      ProgressService = ProgressService,
      LedgerExport = LedgerExport,
      Achievements = Achievements,
      IsVisible = false
    });
    sections.Add(character);

    // The plugin itself, last: these rows are read once, not every session.
    TreeListSection<QuestData> plugin = new() { Header = "Plugin" };
    AddPanel(plugin, "Settings", new SettingsPanelNode
    {
      Config = Config,
      Toc = Toc,
      DataService = DataService,
      Journal = Journal,
      Features = Features,
      IsVisible = false
    });
    AddPanel(plugin, "Help", new HelpPanelNode { IsVisible = false });
    AddPanel(plugin, "Credits", new CreditsPanelNode { IsVisible = false });
    sections.Add(plugin);

    return sections;
  }

  private void AddPanel(TreeListSection<QuestData> section, string title, TabPanelNode panel)
  {
    QuestData row = new() { Title = title, EnglishTitle = title };
    Add(section, row, RowKind.Panel);
    _panels[row] = panel;
  }

  private void AddPanel(TreeListSection<QuestData> section, string title, NewsPanelNode.NewsParts parts)
  {
    AddPanel(section, title, new NewsPanelNode
    {
      Parts = parts,
      Playtime = Playtime,
      Pacing = Pacing,
      Festivals = Festivals,
      News = News,
      Language = Language,
      Snapshot = Snapshot,
      PatchService = PatchService,
      PlayerState = PlayerState,
      DataService = DataService,
      Logger = Logger,
      IsVisible = false
    });
  }

  private static string Tally(string name, AchievementReading? reading)
    => reading is null ? $"{name}   (not read yet)" : $"{name}   {reading.Value}";

  private void Add(TreeListSection<QuestData> section, QuestData node, RowKind kind)
  {
    section.Entries.Add(node);
    _kinds[node] = kind;
  }

  private void OnRowSelected(QuestData? node)
  {
    _selected = node;
    ShowDetail();
  }

  private void OnSearchChanged(ReadOnlySeString input)
  {
    _query = input.ToString().Trim();

    // A search answers in the Quests tab, from every quest, like the Quests panel.
    if (_query.Length > 0)
    {
      _questsTab = true;
      _detailTabs?.SelectTab("Quests");
    }

    ShowDetail();
  }

  private void ShowDetail()
  {
    if (_heading is null || _bigCount is null || _summary is null || _listHeading is null || _list is null
        || _filterTabs is null)
      return;

    foreach (TextNode line in _huntLines) line.IsVisible = false;
    foreach ((TextNode text, TextButtonNode wiki) in _dutyRows) text.IsVisible = wiki.IsVisible = false;
    if (_overview is not null) _overview.IsVisible = false;
    foreach (TabPanelNode panel in _panels.Values) panel.IsVisible = false;
    _shownPanel = null;

    RowKind kind = _selected is not null && _kinds.TryGetValue(_selected, out RowKind k) ? k : RowKind.Quests;

    if (_query.Length > 0)
    {
      List<Types.Quest> found = [];
      Collect(DataService.QuestData, found, _filter);
      List<DutyShorthand> duties = Duties.Find(_query, DutyRows);

      _heading.String = duties.Count == 0
        ? $"Search — {found.Count} found"
        : $"Search — {found.Count} {(found.Count == 1 ? "quest" : "quests")}, {duties.Count} {(duties.Count == 1 ? "duty" : "duties")}";
      ShowQuestList(found, filterVisible: true, duties);
      return;
    }

    if (_selected is null)
    {
      _heading.String = "Select a row on the left.";
      _bigCount.String = _summary.String = _listHeading.String = "";
      _list.Options = [];
      return;
    }

    _heading.String = _selected.Title;

    if (kind == RowKind.Panel && _panels.TryGetValue(_selected, out TabPanelNode? shown))
    {
      ShowPanel(shown);
      return;
    }

    if (kind != RowKind.Quests)
    {
      ShowAchievement(kind);
      return;
    }

    int done = (int)_selected.NumComplete;
    int total = (int)_selected.Total;

    if (_questsTab)
    {
      List<Types.Quest> quests = [];
      Collect(_selected, quests, _filter);
      ShowQuestList(quests, filterVisible: true);
      return;
    }

    // Overall's Progress tab is the Overview table: every expansion, category
    // and the achievement total on one screen, as /tm opens with.
    if (ReferenceEquals(_selected, _overall) && _overview is not null)
    {
      // PlaceSummary puts the Progress/Quests tabs in place. The count block it
      // also places is hidden: the table has the same figures.
      PlaceSummary(withTabs: true);
      _bigCount.IsVisible = _summary.IsVisible = _listHeading.IsVisible = false;
      _filterTabs.IsVisible = false;
      _list.IsVisible = false;
      _list.Options = [];

      float tableTop = _paneTop + BarHeight + Gap;
      _overview.Position = new Vector2(_rightX, tableTop);
      _overview.Size = new Vector2(_rightWidth, _paneBottom - tableTop);
      _overview.IsVisible = true;
      _overview.Refresh();
      return;
    }

    _filterTabs.IsVisible = false;
    _list.IsVisible = true;
    PlaceList(PlaceSummary(withTabs: true));

    _bigCount.String = $"{done} of {total} quests";
    _summary.String = total > 0
      ? $"Completed {done}      Not yet done {total - done}      {(int)(done * 100f / total)}%"
      : "";

    List<Types.Quest> missing = [];
    Collect(_selected, missing, 2);

    _listHeading.String = missing.Count == 0
      ? "Nothing left. Every quest here is done."
      : missing.Count > MissingShown ? $"Still to do — first {MissingShown} of {missing.Count}" : $"Still to do — {missing.Count}";

    _list.Options = [.. missing.Take(MissingShown)];
    _list.ResetScroll();
  }

  /// <summary>
  /// The count, the summary line and the list heading, from the top of the pane,
  /// under the Progress/Quests tabs when they show. Returns where the content
  /// below them starts.
  /// </summary>
  private float PlaceSummary(bool withTabs)
  {
    float y = _paneTop;

    _detailTabs!.IsVisible = withTabs;
    if (withTabs)
    {
      _detailTabs.Position = new Vector2(_rightX, y);
      y += BarHeight + Gap;
    }

    _bigCount!.IsVisible = _summary!.IsVisible = _listHeading!.IsVisible = true;
    _bigCount.Position = new Vector2(_rightX, y);
    _summary.Position = new Vector2(_rightX, y + 32.0f);
    _listHeading.Position = new Vector2(_rightX, y + 58.0f);

    return y + 58.0f + 28.0f;
  }

  /// <summary>The quest list fills the pane from <paramref name="y"/> to the bottom.</summary>
  private void PlaceList(float y)
  {
    _list!.Position = new Vector2(_rightX, y);
    _list.Size = new Vector2(_rightWidth, _paneBottom - y);
  }

  /// <summary>
  /// Tabs, filter, list — nothing between them. The count and summary are hidden
  /// here, so the list moves up into their space instead of leaving a gap.
  /// </summary>
  private void ShowQuestList(List<Types.Quest> quests, bool filterVisible, List<DutyShorthand>? duties = null)
  {
    _bigCount!.IsVisible = _summary!.IsVisible = _listHeading!.IsVisible = false;

    float y = _paneTop;
    _detailTabs!.IsVisible = true;
    _detailTabs.Position = new Vector2(_rightX, y);
    y += BarHeight + Gap;

    // Above the filter: the duties are not quests, so All / Done / To Do does not apply to them.
    for (int i = 0; duties is not null && i < duties.Count && i < _dutyRows.Count; i++)
    {
      DutyShorthand duty = duties[i];
      (TextNode text, TextButtonNode wiki) = _dutyRows[i];
      _dutyNames[i] = duty.Name;

      string type = duty.Type.Length > 0 ? char.ToUpperInvariant(duty.Type[0]) + duty.Type[1..] : "Duty";
      text.String = duty.Level > 0 ? $"{duty.Name}   •   {type}, Lv {duty.Level}" : $"{duty.Name}   •   {type}";
      text.Position = new Vector2(_rightX + 10.0f, y);
      wiki.Position = new Vector2(_rightX + _rightWidth - 80.0f, y + 1.0f);
      text.IsVisible = wiki.IsVisible = true;
      y += DutyRowHeight;
    }

    if (duties is { Count: > 0 }) y += Gap;

    _filterTabs!.IsVisible = filterVisible;
    if (filterVisible)
    {
      _filterTabs.Position = new Vector2(_rightX, y);
      y += BarHeight;
    }

    PlaceList(y);
    _list!.IsVisible = true;
    _list.Options = quests;
    _list.ResetScroll();
  }

  /// <summary>
  /// No Progress/Quests tabs: an achievement row has no quests, and a tab bar
  /// with Quests lit over a hunt list says otherwise.
  /// </summary>
  private void ShowAchievement(RowKind kind)
  {
    float y = PlaceSummary(withTabs: false);
    _filterTabs!.IsVisible = false;
    _list!.IsVisible = false;
    _list.Options = [];

    if (kind == RowKind.AchievementTotal)
    {
      int total = (int)_selected!.Total;
      _bigCount!.String = total > 0 ? $"{(int)_selected.NumComplete} of {total} achievements" : "Not read yet";
      _summary!.String = total > 0 ? $"{(int)(_selected.NumComplete * 100f / total)}%" : "";
      _listHeading!.String = total > 0 ? "" : "Open the game's Achievements window once to read the total.";
      return;
    }

    if (kind == RowKind.HuntGroups)
    {
      _bigCount.String = $"{(int)_selected!.NumComplete} of {(int)_selected.Total} groups finished";
      _summary.String = Achievements.CountsAge;
      _listHeading.String = "Still to do";

      int line = 0;
      foreach (HuntGroup group in Achievements.HuntGroupDefinitions)
      {
        if (line >= _huntLines.Count) break;

        bool read = Achievements.HuntGroups.TryGetValue(group.AchievementId, out HuntGroupReading? reading);
        if (read && reading!.Count >= group.Size) continue;

        _huntLines[line].String = read
          ? $"{group.Name}      {reading!.Count} of {group.Size} marks"
          : $"{group.Name}      not read yet";
        _huntLines[line].Position = new Vector2(_rightX + 20.0f, y + line * 22.0f);
        _huntLines[line].IsVisible = true;
        line++;
      }

      if (line == 0) _listHeading.String = "Every group is finished.";
      return;
    }

    AchievementReading? value = kind switch
    {
      RowKind.Gathered => Achievements.Gathered,
      RowKind.Crafted => Achievements.Crafted,
      _ => Achievements.Duties
    };

    _bigCount.String = value is null ? "Not read yet" : $"{value.Value}";
    _summary.String = "This count has no fixed end, so there is no bar.";
    _listHeading.String = Achievements.CountsAge;
  }

  /// <summary>
  /// A panel row: the panel fills the pane under the heading. No Progress/Quests
  /// tabs and no count block, because the panel has no quests to count.
  /// </summary>
  private void ShowPanel(TabPanelNode panel)
  {
    _detailTabs!.IsVisible = false;
    _bigCount!.IsVisible = _summary!.IsVisible = _listHeading!.IsVisible = false;
    _filterTabs!.IsVisible = false;
    _list!.IsVisible = false;
    _list.Options = [];

    float top = _paneTop + Gap;
    panel.Position = new Vector2(_rightX, top);
    panel.Size = new Vector2(_rightWidth, _paneBottom - top);
    panel.IsVisible = true;
    panel.OnShown();
    panel.Refresh();
    _shownPanel = panel;  }

  /// <summary>0 all, 1 done, 2 not done. The search, when there is one, applies too.</summary>
  private void Collect(QuestData node, List<Types.Quest> into, int filter)
  {
    if (node.Hide) return;

    foreach (Types.Quest quest in node.Quests)
    {
      if (quest.Hide) continue;
      if (_query.Length > 0 && !quest.Title.Contains(_query, StringComparison.OrdinalIgnoreCase)) continue;

      bool complete = DataService.IsQuestComplete(quest);
      if (filter == 1 && !complete) continue;
      if (filter == 2 && complete) continue;

      into.Add(quest);
    }

    foreach (QuestData child in node.Categories) Collect(child, into, filter);
  }

  protected override void OnUpdate(AtkUnitBase* addon)
  {
    DataService.UpdateQuestData();

    // The box can empty without a TextChanged callback (seen in game, 1 Dec 2026:
    // the box was cleared and the list stayed on the old search). So an empty box
    // with a search still set is treated as the search being cleared.
    if (_query.Length > 0 && _search is not null && _search.String.IsEmpty)
      OnSearchChanged(_search.String);

    long second = Environment.TickCount64 / 1000;
    if (second == _refreshedSecond) return;

    _refreshedSecond = second;
    _list?.Update();
    if (_overview is { IsVisible: true }) _overview.Refresh();
    _shownPanel?.Refresh();
  }

  protected override void OnFinalize(AtkUnitBase* addon)
  {
    _kinds.Clear();
    _huntLines.Clear();
    _dutyRows.Clear();
    _notCounted.Clear();
    _panels.Clear();
    _shownPanel = null;
    _selected = _overall = null;
    _pane = _overview = null;
    _search = null;
    _wiki = null;
    _tree = null;
    _heading = _bigCount = _summary = _listHeading = null;
    _detailTabs = _filterTabs = null;
    _list = null;

    base.OnFinalize(addon);
  }
}
#endif
