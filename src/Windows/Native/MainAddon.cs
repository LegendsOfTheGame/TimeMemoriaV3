using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Text.ReadOnly;

namespace TimeMemoria.Windows.Native;

/// <summary>
/// The main window (TMv4). It replaced the tabbed native window and the
/// classic ImGui windows on 7 Dec 2026 (R1, Haven); it was the Debug-only
/// "/tm v4" preview before that.
///
/// The shape follows DailyDuty 6.1 (reviewed 1 Dec 2026): one search box, a
/// grouped list on the left, and the selected row's detail on the right with
/// Progress and Quests tabs.
/// </summary>
public unsafe class MainAddon : NativeAddon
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
  public required ILeveNeedsService LeveNeeds { get; init; }

  /// <summary>The Levequests category's third tab (TMv4 plan P10). Only that row has it.</summary>
  private const string NeedsTabLabel = "Held leves";

  /// <summary>The needs list is read again this often while it shows: items move as you craft and buy.</summary>
  private const int NeedsRefreshSeconds = 2;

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

  // For the Active Bonuses group (P17).
  public required IFoodService Food { get; init; }
  public required IGearRewardService GearRewards { get; init; }
  public required IActiveBonusService Bonuses { get; init; }
  public required IRestedService Rested { get; init; }
  public required INextStepsService NextSteps { get; init; }

  /// <summary>The rows at the top of Active Bonuses that always show: Food and Rested EXP.</summary>
  private const int FixedBonusRows = 2;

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
  private enum RowKind { Quests, AchievementTotal, HuntGroups, Gathered, Crafted, Duties, Panel, Bonus }

  /// <summary>Every group in the left list. Kept, so the Active Bonuses group can change and the tree be rebuilt.</summary>
  private List<TreeListSection<QuestData>> _sections = [];

  /// <summary>The Active Bonuses group. Its first row is Food; the rows after it follow the player's statuses.</summary>
  private TreeListSection<QuestData>? _bonusSection;

  /// <summary>
  /// One row per bonus, kept by status id. The same row object comes back
  /// while the bonus stays active, so the tree keeps it selected.
  /// </summary>
  private readonly Dictionary<uint, QuestData> _bonusRows = [];

  /// <summary>What each bonus row shows. A row without an entry is the "none active" row.</summary>
  private readonly Dictionary<QuestData, ActiveBonus> _bonusOf = [];

  /// <summary>The row shown when no bonus other than food is active.</summary>
  private readonly QuestData _noBonusRow = new() { Title = "No other bonus active", EnglishTitle = "No other bonus active" };

  /// <summary>In a free company, but no free company action shows on the character.</summary>
  private readonly QuestData _noFreeCompanyRow = new() { Title = "Open FC window", EnglishTitle = "Open FC window" };

  /// <summary>The status ids last shown, so the tree is rebuilt only when they change.</summary>
  private string _bonusKey = "";

  /// <summary>A bonus's description. Wraps, because the game's descriptions are sentences.</summary>
  private TextNode? _bonusText;

  /// <summary>
  /// The Sanction pane's list of the gear that Sanction improves. Built like
  /// the game's Grand Company Delivery Missions list (Haven, 6 Dec 2026): one
  /// tab per Grand Company, a column header row, then one row per item.
  /// </summary>
  private ListNode<SanctionGear, SanctionGearItemNode>? _gearList;

  /// <summary>One tab per Grand Company, in GrandCompany sheet order.</summary>
  private TabBarNode? _gearTabs;

  /// <summary>The column headers above the gear list: Item, Level, Item Level, Classes.</summary>
  private readonly List<TextNode> _gearHeaders = [];

  /// <summary>
  /// The Grand Company tab shown (GrandCompany sheet row, 1 to 3). Zero until
  /// the pane first opens; then it starts on the player's own Grand Company.
  /// </summary>
  private uint _gearCompany;

  /// <summary>"Show owned items": the list keeps only the pieces the player has.</summary>
  private CheckboxNode? _ownedBox;
  private bool _ownedOnly;

  /// <summary>The class or job the gear list was last filtered for.</summary>
  private string _gearJob = "";

  /// <summary>The Sanction status.</summary>
  private const uint SanctionStatus = 245;

  /// <summary>Height of the description above the gear list on the Sanction pane.</summary>
  private const float SanctionTextHeight = 96.0f;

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

  // The Levequests row's tab bar: Progress, Quests and the needs list. A second
  // bar rather than a third entry that comes and goes, so each bar keeps its
  // own selected tab.
  private TabBarNode? _leveTabs;
  private ListNode<LeveNeed, LeveNeedItemNode>? _needsList;

  /// <summary>Shows or hides the quest list.</summary>
  private bool ListVisible
  {
    set
    {
      if (_list is not null) _list.IsVisible = value;
    }
  }

  /// <summary>Shows or hides the needs list.</summary>
  private bool NeedsVisible
  {
    set
    {
      if (_needsList is not null) _needsList.IsVisible = value;
    }
  }
  private bool _needsTab;
  private string _needsSignature = "";
  private long _needsReadSecond;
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

  /// <summary>
  /// The sub-areas opened under the selected row, top first (Haven, 7 Dec 2026:
  /// "can't access any of the sub areas"). Empty when the row itself shows.
  /// </summary>
  private readonly List<QuestData> _drill = [];

  /// <summary>
  /// A sub-area clicked in the list. Opened on the next update, not in the click:
  /// opening it fills the same list again, and that list disposes rows while
  /// the click is still in one of them.
  /// </summary>
  private QuestData? _pendingDrill;
  private bool _pendingBack;

  private ListNode<QuestData, SubAreaItemNode>? _areaList;
  private TextButtonNode? _backButton;

  /// <summary>The row or sub-area that the pane shows.</summary>
  private QuestData? Shown => _drill.Count > 0 ? _drill[^1] : _selected;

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
    LeveNeedItemNode.LeveNeeds = LeveNeeds;
    CategoryTreeItemNode.IsDimmed = (row) => _notCounted.Contains(row);
    CategoryTreeItemNode.FiguresOf = FiguresOf;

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
            .TextButton("Wiki", () => Windows.Links.OpenWikiSearch(_query), out wikiButton,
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

    _sections = BuildSections();

    _tree = new NestableTreeListNode<QuestData, CategoryTreeItemNode>
    {
      Size = leftSection.Size,
      NoResultsString = "Nothing to show yet.",
      IsVisible = true,
      // The tree is rebuilt when the Active Bonuses group changes. That must
      // not move the list back to the top under the player's mouse.
      AutoResetScroll = false,
      SelectedItem = FirstRowOnLoad(),
      Sections = _sections,
      OnOptionSelected = OnRowSelected
    };
    _tree.AttachNode(leftSection);
    CloseGroupsOnLoad();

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

    _leveTabs = new TabBarNode
    {
      Size = new Vector2(rightWidth, BarHeight),
      IsVisible = false,
      InitialEntries =
      [
        new TabBarEntry { Label = "Progress", OnClick = () => { _questsTab = false; _needsTab = false; SyncTabs(); ShowDetail(); } },
        new TabBarEntry { Label = "Quests", OnClick = () => { _questsTab = true; _needsTab = false; SyncTabs(); ShowDetail(); } },
        new TabBarEntry { Label = NeedsTabLabel, OnClick = () => { _needsTab = true; _needsSignature = ""; ShowDetail(); } }
      ]
    };
    _leveTabs.AttachNode(_pane);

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
      // Kept on a count refresh; a new view calls ResetScroll itself.
      AutoResetScroll = false,
      Size = new Vector2(rightWidth, BarHeight),
      IsVisible = true,
      ShowPlaceholderString = false,
      Options = []
    };
    _list.AttachNode(_pane);

    _needsList = new ListNode<LeveNeed, LeveNeedItemNode>
    {
      Size = new Vector2(rightWidth, BarHeight),
      IsVisible = false,
      ShowPlaceholderString = false,
      Options = []
    };
    _needsList.AttachNode(_pane);

    SubAreaItemNode.LabelOf = AreaLabel;
    _areaList = new ListNode<QuestData, SubAreaItemNode>
    {
      // Kept on a count refresh; a new view calls ResetScroll itself.
      AutoResetScroll = false,
      Size = new Vector2(rightWidth, BarHeight),
      IsVisible = false,
      ShowPlaceholderString = false,
      Options = [],
      OnOptionSelected = (area) => _pendingDrill = area
    };
    _areaList.AttachNode(_pane);

    _backButton = new TextButtonNode
    {
      Position = new Vector2(0.0f, 1.0f),
      Size = new Vector2(72.0f, BarHeight - 2.0f),
      String = "Back",
      // No tooltip: Back hides itself at the top level while the mouse is on
      // it, so the tooltip never got a mouse-out and stayed (seen in game,
      // 7 Dec 2026).
      IsVisible = false,
      OnClick = () =>
      {
        _pendingBack = true;
      }
    };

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
        OnClick = () => Windows.Links.OpenWikiSearch(_dutyNames[index])
      };
      wiki.AttachNode(_pane);

      _dutyRows.Add((text, wiki));
    }

    _bonusText = Text(Vector2.Zero, new Vector2(rightWidth - 40.0f, 220.0f), "",
      FontType.Axis, NativeTheme.BodyFontSize, AlignmentType.Top);
    _bonusText.TextFlags = TextFlags.WordWrap | TextFlags.MultiLine;
    _bonusText.IsVisible = false;

    // One tab per Grand Company, named from the sheet, as the delivery window
    // has one tab per delivery type.
    List<TabBarEntry> companyTabs = [];
    foreach ((uint id, string name) in Bonuses.SanctionGearList()
               .Select((g) => (g.GrandCompany, g.GrandCompanyName)).Distinct().OrderBy((c) => c.GrandCompany))
    {
      uint company = id;
      companyTabs.Add(new TabBarEntry { Label = name, OnClick = () => { _gearCompany = company; ShowDetail(); } });
    }

    _gearTabs = new TabBarNode
    {
      Size = new Vector2(rightWidth, BarHeight),
      IsVisible = false,
      InitialEntries = companyTabs
    };
    _gearTabs.AttachNode(_pane);

    foreach ((string label, AlignmentType align) in new[]
             {
               ("Item", AlignmentType.Left), ("Level", AlignmentType.Center),
               ("Item Level", AlignmentType.Center), ("Classes", AlignmentType.Left)
             })
    {
      TextNode header = Text(Vector2.Zero, new Vector2(80.0f, 20.0f), label, FontType.Axis, NativeTheme.BodyFontSize, align);
      header.TextColor = NativeTheme.Dimmed;
      header.IsVisible = false;
      _gearHeaders.Add(header);
    }

    _ownedBox = new CheckboxNode
    {
      Size = new Vector2(220.0f, 22.0f),
      String = "Show owned items",
      TextTooltip = "Show only the pieces in your bags, armoury chest or worn. Retainers and the saddlebag are not checked.",
      IsVisible = false,
      OnChecked = (value) => { _ownedOnly = value; ShowDetail(); }
    };
    _ownedBox.AttachNode(_pane);

    _gearList = new ListNode<SanctionGear, SanctionGearItemNode>
    {
      Size = new Vector2(rightWidth, BarHeight),
      IsVisible = false,
      ShowPlaceholderString = true,
      Options = []
    };
    _gearList.AttachNode(_pane);

    _featureOpen = new TextButtonNode
    {
      Size = new Vector2(260.0f, 28.0f),
      IsVisible = false,
      OnClick = OpenSelectedFeature
    };
    _featureOpen.AttachNode(_pane);

    // The native homes of the feature windows (TMv4 R2). A feature row shows
    // its panel when it has one, else the description and the Open button.
    foreach (Feature feature in Features.Features)
    {
      TabPanelNode? panel = feature switch
      {
        Features.HuntingLog.HuntingLogFeature hunting => new HuntingLogPanelNode { Hunting = hunting, IsVisible = false },
        Features.Bestiary.BestiaryFeature bestiary => new BestiaryPanelNode { Bestiary = bestiary, IsVisible = false },
        Features.Wiki.WikiFeature wiki => new WikiPanelNode { Wiki = wiki, IsVisible = false },
        _ => null
      };
      if (panel is null) continue;
      panel.AttachNode(_pane);
      _featurePanels[feature.Key] = panel;
    }

    for (int i = 0; i < HuntLines; i++)
      _huntLines.Add(Text(Vector2.Zero, new Vector2(rightWidth - 40.0f, 22.0f), "",
        FontType.Axis, NativeTheme.BodyFontSize, AlignmentType.Left));

    // Attached last, so it is on top. Attached before the feature panels, the
    // hidden Hunting Log panel at the top-left of the pane took the click and
    // Back did nothing (seen in game, 7 Dec 2026: no click in the log).
    _backButton.AttachNode(_pane);

    foreach (NodeBase list in new NodeBase[] { _list, _needsList, _areaList, _gearList })
      _mouseCatchers.Add((list, list));
    foreach (TabPanelNode panel in _panels.Values.Concat(_featurePanels.Values).Append(_overview))
      _mouseCatchers.Add((panel, panel.CollisionNode));

    // Opens on a row rather than an empty pane: there is always something to read.
    _selected = _tree.SelectedItem;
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
    _expansionRows = rows;
    Add(expansions, overall, RowKind.Quests);

    foreach (QuestData row in rows) Add(expansions, row, RowKind.Quests);

    sections.Add(expansions);

    TreeListSection<QuestData> categories = new() { Header = "Categories" };
    _categoryRows = [];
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
      _categoryRows.Add(node);
      Add(categories, node, RowKind.Quests);
      if (category.Excluded) _notCounted.Add(node);
    }

    if (categories.Entries.Count > 0) sections.Add(categories);

    TreeListSection<QuestData> achievements = new() { Header = "Achievements" };

    // The same figure as the Overview tab's Achievements line. Absent until the
    // game's Achievements window has loaded this login, so the row says so.
    _achievementRow = new QuestData();
    _huntRow = new QuestData { Title = "A and S rank hunt groups" };
    SetAchievementFigures();
    Add(achievements, _achievementRow, RowKind.AchievementTotal);
    Add(achievements, _huntRow, RowKind.HuntGroups);

    // No total: these counts have no fixed end, so the row shows no percentage.
    Add(achievements, new QuestData { Title = "Gathered collectables", EnglishTitle = "Gathered collectables" }, RowKind.Gathered);
    Add(achievements, new QuestData { Title = "Crafted collectables", EnglishTitle = "Crafted collectables" }, RowKind.Crafted);
    Add(achievements, new QuestData { Title = "Duties completed", EnglishTitle = "Duties completed" }, RowKind.Duties);
    sections.Add(achievements);

    // Every bonus active on the player now (P17). Food first, always: its row
    // also lists the food in the bags, so it has something to show when the
    // player is not fed. The other rows follow the status bar.
    _bonusSection = new TreeListSection<QuestData> { Header = "Active Bonuses" };
    AddPanel(_bonusSection, "Food", new BonusesPanelNode { Food = Food, Gear = GearRewards, ShowQuestFood = true, IsVisible = false });
    _foodRow = _bonusSection.Entries[^1];
    // Rested EXP is a pool, not a status, so its row shows always, also at 0 (Haven, 6 Dec 2026).
    AddPanel(_bonusSection, "Rested EXP", new RestedPanelNode { Rested = Rested, IsVisible = false });
    _restedRow = _bonusSection.Entries[^1];
    FillBonusRows(Bonuses.Read());
    sections.Add(_bonusSection);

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
    // Suggestions only: a row like any other, never opened by the plugin.
    if (Config.ShowNextSteps)
      AddPanel(character, "Next Steps", new NextStepsPanelNode { Steps = NextSteps, DataService = DataService, IsVisible = false });
    AddPanel(character, "Progression", new ProgressionPanelNode
    {
      ProgressService = ProgressService,
      LedgerExport = LedgerExport,
      Achievements = Achievements,
      IsVisible = false
    });
    sections.Add(character);

    // The optional features that are on (TMv4 P18, Haven, 6 Dec 2026). The
    // rows follow the setup wizard and Settings: the group is read each second.
    _specialSection = new TreeListSection<QuestData> { Header = "Specialities" };
    FillSpecialRows();
    sections.Add(_specialSection);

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

  // The rows whose figures come from a recount or an achievement read. The tree
  // keeps the same row objects while the window is open, so the figures are
  // written into them (gap c5: they were copied once, when the window opened).
  private bool _keepScroll;
  private List<QuestData> _expansionRows = [];
  private List<QuestData> _categoryRows = [];
  private QuestData? _achievementRow;
  private QuestData? _huntRow;

  private void SetAchievementFigures()
  {
    if (_achievementRow is null || _huntRow is null) return;

    var totals = Achievements.Totals;
    _achievementRow.Title = totals is null ? "Overall   (not read yet)" : "Overall";
    _achievementRow.NumComplete = totals?.Complete ?? 0;
    _achievementRow.Total = totals?.Total ?? 0;

    _huntRow.NumComplete = Achievements.HuntGroupDefinitions.Count((g) =>
      Achievements.HuntGroups.TryGetValue(g.AchievementId, out HuntGroupReading? r) && r.Count >= g.Size);
    _huntRow.Total = Achievements.HuntGroupDefinitions.Count;
  }

  /// <summary>
  /// Writes the current figures into the rows. The same sources as
  /// <see cref="BuildSections"/>. A row whose source is missing for a moment
  /// (a recount in progress) keeps its figures.
  /// </summary>
  private void RefreshCounts()
  {
    IReadOnlyList<ExpansionProgress> progress = DataService.ExpansionProgress;
    foreach (QuestData row in _expansionRows)
    {
      if (progress.FirstOrDefault((e) => e.Id == row.SortKey) is not { } figures) continue;
      row.NumComplete = figures.NumComplete;
      row.Total = figures.Total;
    }

    if (_overall is not null && progress.Count > 0)
    {
      _overall.NumComplete = progress.Sum((e) => e.NumComplete);
      _overall.Total = progress.Sum((e) => e.Total);
    }

    foreach (QuestData row in _categoryRows)
    {
      if (DataService.CategoryProgress.FirstOrDefault((c) => c.EnglishName == row.EnglishTitle) is not { } category) continue;
      row.NumComplete = category.NumComplete;
      row.Total = category.Total;
    }

    SetAchievementFigures();
  }

  /// <summary>
  /// Puts one row per bonus after the Food row, or the "none active" row.
  /// Returns false when the bonuses are the same ones as last time.
  /// </summary>
  private bool FillBonusRows(List<ActiveBonus> bonuses)
  {
    // The time left changes each second, but it does not rebuild the rows:
    // the rows that stay get the new reading here.
    foreach (ActiveBonus bonus in bonuses)
      if (_bonusRows.TryGetValue(bonus.StatusId, out QuestData? kept) && _bonusOf.ContainsKey(kept))
        _bonusOf[kept] = bonus;

    // Param is in the key: a free company action that changes rank changes its row.
    // In a free company with no action showing: the "Open FC window" row (Haven, 7 Dec 2026).
    bool askFreeCompany = !bonuses.Any((b) => b.FreeCompany) && Bonuses.InFreeCompany();
    string key = string.Join(",", bonuses.Select((b) => $"{b.StatusId}:{b.Param}:{b.NoEffect}")) + $"|{askFreeCompany}";
    if (_bonusSection is null || (key == _bonusKey && _bonusSection.Entries.Count > FixedBonusRows)) return false;
    _bonusKey = key;

    // Keep the Food and Rested EXP rows, which are first.
    foreach (QuestData old in _bonusSection.Entries.Skip(FixedBonusRows))
    {
      _kinds.Remove(old);
      _bonusOf.Remove(old);
    }
    _bonusSection.Entries.RemoveRange(FixedBonusRows, _bonusSection.Entries.Count - FixedBonusRows);

    if (askFreeCompany) Add(_bonusSection, _noFreeCompanyRow, RowKind.Bonus);

    if (bonuses.Count == 0)
    {
      Add(_bonusSection, _noBonusRow, RowKind.Bonus);
      return true;
    }

    foreach (ActiveBonus bonus in bonuses)
    {
      if (!_bonusRows.TryGetValue(bonus.StatusId, out QuestData? row))
        _bonusRows[bonus.StatusId] = row = new QuestData();
      // The free company percent goes in the percent column (FiguresOf), as the game's own action list shows it.
      // The free company percent in the row, as the game's own action list shows it.
      // "(no effect)": active, but nothing worn uses it (Sanction; Haven, 6 Dec 2026).
      row.Title = bonus.FreeCompany ? bonus.Name
        : bonus.NoEffect ? $"{bonus.Name}   (no effect)"
        : bonus.Name;
      row.EnglishTitle = bonus.Name;

      Add(_bonusSection, row, RowKind.Bonus);
      _bonusOf[row] = bonus;
    }

    return true;
  }

  /// <summary>
  /// A bonus row: its name, what kind of bonus it is, and the game's own
  /// description. No time left: no countdowns (Prime Directive).
  /// </summary>
  /// <summary>The Specialities group: one row per feature that is on.</summary>
  private TreeListSection<QuestData>? _specialSection;

  /// <summary>One row per feature, kept by key, so a selected row stays selected.</summary>
  private readonly Dictionary<string, QuestData> _specialRows = [];
  private readonly Dictionary<QuestData, Feature> _featureOfRow = [];

  /// <summary>The row shown when no feature is on.</summary>
  private readonly QuestData _noFeatureRow = new() { Title = "No features are on", EnglishTitle = "No features are on" };

  /// <summary>The keys of the features last shown, so the tree is rebuilt only when they change.</summary>
  private string _specialKey = "";

  /// <summary>Opens the selected feature's window, or the setup wizard from the "no features" row.</summary>
  private TextButtonNode? _featureOpen;

  /// <summary>The native panel of a feature, by feature key (TMv4 R2): Hunting Log, Master's Bestiary, Quest Wiki Links.</summary>
  private readonly Dictionary<string, TabPanelNode> _featurePanels = [];

  /// <summary>
  /// Puts one row per enabled feature in the Specialities group, or the "no
  /// features" row. Returns false when the same features are on as last time.
  /// </summary>
  private bool FillSpecialRows()
  {
    List<Feature> on = [.. Features.Features.Where((f) => f.IsEnabled)];
    string key = string.Join(",", on.Select((f) => f.Key));
    if (_specialSection is null || (key == _specialKey && _specialSection.Entries.Count > 0)) return false;
    _specialKey = key;

    _specialSection.Entries.Clear();
    _featureOfRow.Clear();

    if (on.Count == 0)
    {
      _specialSection.Entries.Add(_noFeatureRow);
      return true;
    }

    foreach (Feature feature in on)
    {
      if (!_specialRows.TryGetValue(feature.Key, out QuestData? row))
      {
        row = new QuestData { Title = feature.DisplayName, EnglishTitle = feature.DisplayName };
        _specialRows[feature.Key] = row;
      }

      _specialSection.Entries.Add(row);
      _featureOfRow[row] = feature;
    }

    return true;
  }

  private bool IsSpecialRow(QuestData? row)
    => row is not null && (ReferenceEquals(row, _noFeatureRow) || _specialRows.ContainsValue(row));

  /// <summary>
  /// A feature row: what the feature does, its commands, and a button that
  /// opens its window. The features have their own windows, so the pane does
  /// not repeat them.
  /// </summary>
  private void ShowSpeciality()
  {
    if (_featureOfRow.TryGetValue(_selected!, out Feature? withPanel) && withPanel.IsEnabled
        && _featurePanels.TryGetValue(withPanel.Key, out TabPanelNode? panel))
    {
      ShowPanel(panel);
      return;
    }

    float y = PlaceSummary(withTabs: false);
    _filterTabs!.IsVisible = false;
    ListVisible = false;
    _list.Options = [];
    _listHeading!.String = "";
    _summary!.String = "";

    string text;
    bool feature = _featureOfRow.TryGetValue(_selected!, out Feature? shown) && shown.IsEnabled;

    if (feature)
    {
      _bigCount!.String = "On";
      List<string> commands = [.. shown!.SlashCommands];
      if (shown.CommandArgument is { } argument) commands.Add($"/tm {argument}");
      text = commands.Count == 0 ? shown.Description
        : $"{shown.Description}\n\nOpens with {string.Join(" or ", commands)}. "
          + "To turn it off, use Settings or the setup wizard (/tm setup).";
    }
    else
    {
      _bigCount!.String = ReferenceEquals(_selected, _noFeatureRow) ? "No features are on" : "This feature is off";
      text = "Tales of Milestones has optional features, such as the Hunting Log and Quest Wiki Links. "
        + "Turn them on in the setup wizard or in Settings. The features that are on show in this group.";
    }

    if (_bonusText is null || _featureOpen is null) return;

    float textTop = y - 86.0f + 32.0f;
    _bonusText.String = text;
    _bonusText.Size = new Vector2(_rightWidth - 40.0f, 96.0f);
    _bonusText.Position = new Vector2(_rightX + 20.0f, textTop);
    _bonusText.IsVisible = true;

    _featureOpen.String = feature ? $"Open {shown!.DisplayName}" : "Open the setup wizard";
    _featureOpen.Position = new Vector2(_rightX + (_rightWidth - _featureOpen.Width) / 2.0f, textTop + 104.0f);
    _featureOpen.IsVisible = feature ? shown!.CommandArgument is not null : SettingsPanelNode.OpenWizard is not null;
  }

  private void OpenSelectedFeature()
  {
    if (_selected is not null && _featureOfRow.TryGetValue(_selected, out Feature? feature) && feature.IsEnabled)
      feature.Open();
    else
      SettingsPanelNode.OpenWizard?.Invoke();
  }

  /// <summary>
  /// The large line of a bonus pane. The heading already has the name, so the
  /// line says what kind of bonus it is (seen in game, 6 Dec 2026: the name
  /// showed twice), and the time left when the status has an end.
  /// </summary>
  private static string BonusHeadline(ActiveBonus bonus)
  {
    string kind = bonus.FreeCompany
      ? bonus.Param > 0 ? $"Free company action, {bonus.Param}%" : "Free company action"
      : bonus.Calculated ? $"+{bonus.Param}% EXP, calculated by the plugin"
      : bonus.NoEffect ? "Active, but no effect with your gear"
      : "Active now";
    return bonus.Progress is { } progress ? $"{kind}, elemental level {progress}"
      : bonus.RemainingSeconds > 0 ? $"{kind}, {TimeLeft(bonus.RemainingSeconds)} remaining"
      : kind;
  }

  /// <summary>
  /// "58m 12s", as the Food row writes its time remaining. From one hour,
  /// "2h 11m": a free company action lasts 24 hours.
  /// </summary>
  private static string TimeLeft(float seconds)
  {
    TimeSpan left = TimeSpan.FromSeconds(seconds);
    return left.TotalHours >= 1
      ? $"{(int)left.TotalHours}h {left.Minutes:00}m"
      : $"{(int)left.TotalMinutes}m {left.Seconds:00}s";
  }

  /// <summary>
  /// Whether the bonus pane was drawn with a time left. A free company action
  /// gets its time when the Free Company window opens, and then the pane text
  /// changes, so OnUpdate draws the pane again.
  /// </summary>
  private bool _shownWithTime;

  private void ShowBonus()
  {
    float y = PlaceSummary(withTabs: false);
    _filterTabs!.IsVisible = false;
    ListVisible = false;
    _list.Options = [];
    _listHeading!.String = "";

    if (ReferenceEquals(_selected, _noFreeCompanyRow))
    {
      _bigCount!.String = "No free company action active";
      _summary!.String = "Open the Free Company window to read the active actions. "
        + "When an action is active, it shows in this group with its time left.";
      return;
    }

    if (!_bonusOf.TryGetValue(_selected!, out ActiveBonus? bonus))
    {
      // The none-active row, or a bonus row that was selected when its bonus ended.
      bool ended = !ReferenceEquals(_selected, _noBonusRow);
      _bigCount!.String = ended ? "This bonus is no longer active" : "No other bonus active";
      _summary!.String = "Food is in the Food row. Other bonuses show in this group when they are active.";
      return;
    }

    _bigCount!.String = BonusHeadline(bonus);
    _summary!.String = "";
    _shownWithTime = bonus.RemainingSeconds > 0;

    if (_bonusText is null) return;

    bool sanction = bonus.StatusId == SanctionStatus;

    // For Sanction, which gear it improves, after the game's own description.
    // The rule is the game's: the item details of each piece that Sanction
    // improves list a "Sanction" effect. The list below names each piece.
    // With a Grand Company, the list is that company's gear, so the text names it.
    string gearName = "Grand Company gear";
    if (sanction)
    {
      IReadOnlyList<SanctionGear> gear = Bonuses.SanctionGearList();
      uint own = OwnGrandCompany(gear);
      if (own != 0) gearName = $"{gear.First((g) => g.GrandCompany == own).GrandCompanyName} gear";
    }

    // The Armoury Bonus: the game does not show it, so the pane says where the value comes from.
    string text = bonus.Calculated
      ? $"{bonus.Description}\n\nThe game does not show this bonus. The plugin calculates it from your class and job levels, "
        + "with the rule on the FFXIV Wiki page \"Experience\": a combat class or job below your highest combat level "
        + "gets +100% EXP up to 11 levels below the level cap, and +50% from 10 levels below the cap."
      // No stored end time yet: say how to get it (Haven, 7 Dec 2026).
      : bonus is { FreeCompany: true, RemainingSeconds: <= 0 }
        ? $"{bonus.Description}\n\nThe time left is not known yet. Open the Free Company window once to read the active actions. "
          + "The plugin then shows the time left here, also where the window is not available, for example in Eureka."
      : !sanction ? bonus.Description
      : bonus.NoEffect
        ? $"{bonus.Description}\n\nSanction improves only the {gearName} below. "
          + "The item details of each piece list the Sanction effect. "
          + "You wear no piece with a Sanction effect now, so this bonus changes nothing."
        : $"{bonus.Description}\n\nSanction improves only the {gearName} below. "
          + "The item details of each piece list the Sanction effect.";

    // In the summary line's place, centred like the lines above it.
    // PlaceSummary returned the top of the count block plus 86; the summary
    // line is 32 below that top.
    float textTop = y - 86.0f + 32.0f;
    _bonusText.String = text;
    _bonusText.Size = new Vector2(_rightWidth - 40.0f, sanction ? SanctionTextHeight : 220.0f);
    _bonusText.Position = new Vector2(_rightX + 20.0f, textTop);
    _bonusText.IsVisible = true;

    if (sanction) ShowSanctionGear(textTop + SanctionTextHeight + 8.0f);
  }

  /// <summary>
  /// The Sanction gear, laid out like the game's Grand Company Delivery
  /// Missions list: Grand Company tabs, a column header row, then the rows.
  /// The list fills the pane from <paramref name="top"/> down, and scrolls.
  /// </summary>
  /// <summary>
  /// The player's Grand Company (GrandCompany sheet row), or 0 when the
  /// player is in none or the company has no Sanction gear.
  /// </summary>
  private static unsafe uint OwnGrandCompany(IReadOnlyList<SanctionGear> gear)
  {
    var state = FFXIVClientStructs.FFXIV.Client.Game.UI.PlayerState.Instance();
    uint own = state is null ? 0u : state->GrandCompany;
    return gear.Any((g) => g.GrandCompany == own) ? own : 0u;
  }

  private unsafe void ShowSanctionGear(float top)
  {
    if (_gearList is null || _gearTabs is null) return;

    IReadOnlyList<SanctionGear> gear = Bonuses.SanctionGearList();
    if (gear.Count == 0) return;

    // A player is in one Grand Company at a time (Haven, 6 Dec 2026), so the
    // list shows that company's gear only, with no tabs. The company is read
    // on each show, because the player can change company. A player in no
    // Grand Company gets the tabs, to see all three.
    uint own = OwnGrandCompany(gear);
    if (own != 0)
    {
      _gearCompany = own;
    }
    else
    {
      if (_gearCompany == 0)
      {
        _gearCompany = gear[0].GrandCompany;
        _gearTabs.SelectTab(gear[0].GrandCompanyName);
      }

      _gearTabs.Position = new Vector2(_rightX, top);
      _gearTabs.IsVisible = true;
      top += BarHeight + 4.0f;
    }

    // The checkbox has its own row above the column headers, at the left,
    // as the delivery window has "Hide Gear Set Items" above its columns.
    if (_ownedBox is not null)
    {
      _ownedBox.Position = new Vector2(_rightX + 8.0f, top);
      _ownedBox.IsVisible = true;
      top += 26.0f;
    }

    // Header columns match SanctionGearItemNode's columns.
    float jobsLeft = _rightWidth - 16.0f - SanctionGearItemNode.JobsWidth;
    float itemLevelLeft = jobsLeft - SanctionGearItemNode.ItemLevelWidth;
    float levelLeft = itemLevelLeft - SanctionGearItemNode.LevelWidth;
    (float Left, float Width)[] columns =
    [
      (SanctionGearItemNode.NameLeft, levelLeft - SanctionGearItemNode.NameLeft - 4.0f),
      (levelLeft, SanctionGearItemNode.LevelWidth),
      (itemLevelLeft, SanctionGearItemNode.ItemLevelWidth),
      (jobsLeft, SanctionGearItemNode.JobsWidth)
    ];

    for (int i = 0; i < _gearHeaders.Count && i < columns.Length; i++)
    {
      _gearHeaders[i].Position = new Vector2(_rightX + columns[i].Left, top);
      _gearHeaders[i].Size = new Vector2(columns[i].Width, 20.0f);
      _gearHeaders[i].IsVisible = true;
    }

    top += 22.0f;

    // Only the pieces the current class or job can equip (Haven, 6 Dec 2026).
    // Officer's armor is for all classes, so it stays.
    string job = Bonuses.CurrentJob();
    _gearJob = job;

    List<SanctionGear> shown = gear
      .Where((g) => g.GrandCompany == _gearCompany && Bonuses.Wearable(g, job))
      .Where((g) => !_ownedOnly || Bonuses.Owned(g))
      .ToList();

    _gearList.PlaceholderString = _ownedOnly
      ? "You have no Sanction gear for your current class in your bags, armoury chest or worn."
      : "Your current class has no Sanction gear.";
    _gearList.Options = shown;
    _gearList.Position = new Vector2(_rightX, top);
    _gearList.Size = new Vector2(_rightWidth, Math.Max(BarHeight, _paneBottom - top));
    _gearList.IsVisible = true;
  }


  /// <summary>A row of the Active Bonuses group other than Food, active or ended.</summary>
  private bool IsBonusRow(QuestData? row)
    => row is not null && (ReferenceEquals(row, _noBonusRow) || ReferenceEquals(row, _noFreeCompanyRow)
                           || _bonusRows.ContainsValue(row));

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

  /// <summary>The Rested EXP row, which shows the pool as a percentage of a full bar.</summary>
  private QuestData? _restedRow;

  /// <summary>The Food row, which the turn-in eye opens.</summary>
  private QuestData? _foodRow;

  /// <summary>
  /// Set by the Show methods: the row the next update selects, and what to do
  /// after it is selected. The next update, not now, so a jump works whether
  /// the window was open or not: a closed window builds its rows on open.
  /// </summary>
  private Func<QuestData?>? _openAt;
  private System.Action? _afterOpenAt;

  /// <summary>Opens the window at a row. Commands and the turn-in eye come here.</summary>
  private void ShowRow(Func<QuestData?> row, System.Action? after = null)
  {
    _openAt = row;
    _afterOpenAt = after;
    if (!IsOpen) Open();
  }

  /// <summary>
  /// The Food row: the native home of /tm food (TMv4 R2). The eye on the quest
  /// turn-in window and /tm eat, when there is a meal to choose, come here.
  /// </summary>
  public void ShowFood() => ShowRow(() => _foodRow);

  /// <summary>The Settings row of the Plugin group. The plugin installer's Settings button comes here.</summary>
  public void ShowSettings()
    => ShowRow(() => _sections.SelectMany((s) => s.Entries).FirstOrDefault((r) => r.EnglishTitle == "Settings"));

  /// <summary>
  /// A feature's row in Specialities: /tm huntlog, /hunt, /tm bestiary, /bmap,
  /// /tm wiki and /tmwiki. A feature switched on by its command this moment
  /// has no row yet, so the group is filled first.
  /// </summary>
  public void ShowFeature(Feature feature) => ShowRow(() =>
  {
    if (FillSpecialRows() && _tree is not null) _tree.Sections = _sections;
    return _specialRows.GetValueOrDefault(feature.Key);
  });

  /// <summary>
  /// An expansion's row on the Quests tab, filtered to To Do: /tm arr, /tm hw
  /// and the other expansion keywords (the "every unfinished quest" list of
  /// the tabbed window before TMv4). SelectTab only lights a tab (see
  /// ShowHeldLeves), so the state is set here and the view shown after.
  /// </summary>
  public void ShowExpansionToDo(uint expansionId) => ShowRow(
    () => _sections.FirstOrDefault((s) => s.Header.ToString() == "Expansions")?
      .Entries.FirstOrDefault((r) => r.EnglishTitle != "Overall" && r.SortKey == expansionId),
    () =>
    {
      _questsTab = true;
      _needsTab = false;
      _filter = 2;
      SyncTabs();
      _filterTabs?.SelectTab("To Do");
      ShowDetail();
    });

  /// <summary>
  /// The Levequests row on its Held leves tab. The eye on the Currency
  /// Exchange window comes here (amendment of 8 Dec 2026).
  ///
  /// KamiToolKit's TabBarNode.SelectTab only lights the tab. It does not run
  /// the tab's OnClick (read in lib/KamiToolKit, 8 Dec 2026). So the state is
  /// set here, and SyncTabs lights the tab. The eye once lit Held leves over
  /// the Progress view, and a click on the lit tab then did nothing.
  /// </summary>
  public void ShowHeldLeves() => ShowRow(
    () => _sections.SelectMany((s) => s.Entries)
      .FirstOrDefault((r) => r.EnglishTitle == "Levequests" && _kinds.TryGetValue(r, out RowKind kind) && kind == RowKind.Quests),
    () =>
    {
      _needsTab = true;
      _needsSignature = "";
      SyncTabs();
      ShowDetail();
    });

  private void SelectPendingRow()
  {
    Func<QuestData?> pick = _openAt!;
    System.Action? after = _afterOpenAt;
    _openAt = null;
    _afterOpenAt = null;

    QuestData? row = pick();
    Logger.Debug($"[Main] Jump to row '{row?.EnglishTitle ?? "(none)"}', tree {(_tree is null ? "missing" : "ready")}.");
    if (row is null || _tree is null) return;

    _tree.SelectedItem = row;
    OnRowSelected(row);
    after?.Invoke();
  }

  /// <summary>
  /// The count and percentage columns of rows that have no quest total. The
  /// tallies go in the count column, so they line up with "13/16" (Haven,
  /// 6 Dec 2026). Rested EXP goes in the percentage column, cut to one
  /// decimal, as the other percentages are cut, not rounded.
  /// </summary>
  private (string Count, string Percent)? FiguresOf(QuestData row)
  {
    if (ReferenceEquals(row, _restedRow))
    {
      RestedReading? rested = Rested.Read();
      if (rested is null) return ("", "");
      double percent = Math.Floor(rested.Units / RestedService.UnitsPerFullBar * 1000) / 10;
      return ("", $"{percent:0.0}%");
    }

    if (_bonusOf.TryGetValue(row, out ActiveBonus? bonus))
    {
      // The time left in the count column, as Food shows it (Haven, 6 Dec 2026).
      // Elemental EXP Up ends at a level, so it shows "9/20" there (Haven, 6 Dec 2026).
      string left = bonus.Progress ?? (bonus.RemainingSeconds > 0 ? TimeLeft(bonus.RemainingSeconds) : "");
      string percent = bonus is { FreeCompany: true, Param: > 0 } or { Calculated: true } ? $"{bonus.Param}%" : "";
      return left == "" && percent == "" ? null : (left, percent);
    }

    if (!_kinds.TryGetValue(row, out RowKind kind)) return null;

    AchievementReading? reading = kind switch
    {
      RowKind.Gathered => Achievements.Gathered,
      RowKind.Crafted => Achievements.Crafted,
      RowKind.Duties => Achievements.Duties,
      _ => null
    };

    if (kind is not (RowKind.Gathered or RowKind.Crafted or RowKind.Duties)) return null;
    return (reading is null ? "not read" : reading.Value.ToString(), "");
  }

  private void Add(TreeListSection<QuestData> section, QuestData node, RowKind kind)
  {
    section.Entries.Add(node);
    _kinds[node] = kind;
  }

  private void OnRowSelected(QuestData? node)
  {

    // A click on a row ends the search. While a search was active, every row
    // showed the search results, so the right pane did not change on a click
    // and the highlight moved alone (seen in game, 6 Dec 2026; the click log
    // showed query='sanction' on each stuck click).
    if (_query.Length > 0)
    {
      _query = "";

      // Focus first: while the box has focus the game draws its own edit
      // text, so "sanction" stayed on screen over the placeholder (seen in
      // game, 6 Dec 2026). Silent, so the clear does not run the search again.
      if (_search is not null)
      {
        _search.ClearFocus();
        _search.SetValueSilent("");
      }
    }

    _selected = node;
    _drill.Clear();

    // Leaving the Levequests row leaves its third tab too.
    if (!IsLeveRow) _needsTab = false;
    SyncTabs();
    ShowDetail();
  }

  /// <summary>
  /// The Levequests category row itself, with no search and no sub-area open:
  /// the only place the needs list shows.
  /// </summary>
  private bool IsLeveRow =>
    _query.Length == 0
    && _drill.Count == 0
    && _selected is not null
    && _kinds.TryGetValue(_selected, out RowKind kind) && kind == RowKind.Quests
    && _selected.EnglishTitle == "Levequests";

  /// <summary>Both tab bars light the tab that is showing.</summary>
  private void SyncTabs()
  {
    string label = _needsTab ? NeedsTabLabel : _questsTab ? "Quests" : "Progress";
    _leveTabs?.SelectTab(label);
    if (!_needsTab) _detailTabs?.SelectTab(label);
  }

  /// <summary>Shows the tab bar this row uses at <paramref name="y"/>, and hides the other.</summary>
  private void PlaceTabs(float y)
  {
    bool leve = IsLeveRow;
    TabBarNode shown = leve ? _leveTabs! : _detailTabs!;
    TabBarNode hidden = leve ? _detailTabs! : _leveTabs!;

    hidden.IsVisible = false;
    shown.IsVisible = true;
    shown.Position = new Vector2(_rightX, y);
  }

  /// <summary>
  /// The needs list: what the held delivery leves still need, read fresh. The
  /// list is only handed new rows when something in it changed, so it keeps
  /// its scroll position between reads.
  /// </summary>
  private void ShowNeeds()
  {
    float y = PlaceSummary(withTabs: true);
    _filterTabs!.IsVisible = false;
    ListVisible = false;
    _list!.Options = [];

    LeveNeedsReading reading = LeveNeeds.Read();
    _needsReadSecond = Environment.TickCount64 / 1000;

    _bigCount!.String = reading.HeldLeves == 1 ? "1 leve held" : $"{reading.HeldLeves} leves held";
    _summary!.String = reading.DeliveryLeves == 0
      ? ""
      : $"Delivery leves {reading.DeliveryLeves}      Items in bags or armoury for {reading.ReadyLeves}";

    int lines = reading.Lines.Count((l) => l.Heading is null);
    _listHeading!.String =
      reading.HeldLeves == 0 ? "You hold no leves. Leves you accept appear here."
      : reading.DeliveryLeves == 0 ? "None of your held leves asks for items."
      : lines == 0 ? "Your bags and armoury chest hold everything your held leves need."
      : reading.RetainersCached && reading.StoredSource == InventorySource.AllaganTools
        ? "Still to get — held counts include the saddlebag and retainers (from Allagan Tools)"
      : reading.RetainersCached ? "Still to get — held counts include the saddlebag and retainers"
      : "Still to get — retainer counts show once the game has read your retainers";

    // Position and size only on a change: this runs every two seconds, and
    // each change makes the addon rebuild its collision list.
    Vector2 position = new(_rightX, y);
    Vector2 size = new(_rightWidth, _paneBottom - y);
    if (_needsList!.Position != position) _needsList.Position = position;
    if (_needsList.Size != size) _needsList.Size = size;
    NeedsVisible = true;

    // Never empty, so an empty list after a full one still replaces the rows.
    string signature = "#" + string.Join(";", reading.Lines.Select((l) => l.Heading is { } h ? $"{h}:{l.HeadingNote}" : $"{l.ItemId}:{l.Held}:{l.Needed}:{l.Group}:{l.BuyNote}:{l.TripNote}"));
    if (signature == _needsSignature) return;

    bool firstShow = _needsSignature.Length == 0;
    _needsSignature = signature;
    _needsList.Options = reading.Lines;
    if (firstShow) _needsList.ResetScroll();

    // New lines can show rows and buttons that were hidden.
    RefreshCollision();
  }

  /// <summary>
  /// The visible sub-areas of a row. Under an expansion: its categories. Under
  /// a category: its sub-areas. Under a Categories row: the same category in
  /// each expansion.
  /// </summary>
  private static List<QuestData> SubAreas(QuestData node)
    => [.. node.Categories.Where((c) => !c.Hide)];

  /// <summary>
  /// The name of a sub-area row. A Categories row ("Sidequests") has one
  /// sub-area per expansion, each also named "Sidequests", so those rows show
  /// the expansion name.
  /// </summary>
  private string AreaLabel(QuestData area)
  {
    QuestData? parent = Shown;
    if (parent is null || area.EnglishTitle != parent.EnglishTitle) return area.Title;

    QuestData? expansion = DataService.QuestData.Categories.FirstOrDefault((e) => e.Categories.Contains(area));
    return expansion?.Title ?? area.Title;
  }

  /// <summary>
  /// The heading spans the pane, except beside the Back button. Over the
  /// button, the heading text took the click and Back did nothing (seen in
  /// game, 7 Dec 2026). The size is set only on a change.
  /// </summary>
  private void PlaceHeading(bool besideBack)
  {
    if (_heading is null) return;
    float inset = besideBack ? 80.0f : 0.0f;
    Vector2 position = new(_rightX + inset, 0.0f);
    Vector2 size = new(_rightWidth - inset * 2.0f, BarHeight);
    if (_heading.Position != position) _heading.Position = position;
    if (_heading.Size != size) _heading.Size = size;
  }

  /// <summary>The heading for a sub-area: the selected row, then each level opened under it.</summary>
  private string DrillHeading()
  {
    if (_selected is null) return "";
    List<string> parts = [_selected.Title];
    QuestData parent = _selected;
    foreach (QuestData area in _drill)
    {
      parts.Add(area.EnglishTitle == parent.EnglishTitle
        ? DataService.QuestData.Categories.FirstOrDefault((e) => e.Categories.Contains(area))?.Title ?? area.Title
        : area.Title);
      parent = area;
    }

    return string.Join("  /  ", parts);
  }

  /// <inheritdoc cref="Configuration.MainWindowGroups"/>
  public static string[] GroupNames => Configuration.MainWindowGroups;

  /// <summary>
  /// Only the group chosen in Settings or the setup wizard is open when the
  /// window opens; by default Expansions (Haven, 7 Dec 2026: "so we dont
  /// have every single one open on load"; one group only, 10 Dec 2026). The
  /// player opens the others with their headers. That does not change the setting.
  ///
  /// KamiToolKit is a submodule and NestableTreeListNode has no public way to
  /// set a group closed. It keeps the closed groups in the private list
  /// CollapsedEntries, keyed by the group path (the header, for a top-level
  /// group). If a KamiToolKit update removes that list, all groups open, as before.
  /// </summary>
  private void CloseGroupsOnLoad()
  {
    if (_tree is null) return;

    var property = _tree.GetType().GetProperty("CollapsedEntries",
      System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
    if (property?.GetValue(_tree) is not List<ReadOnlySeString> closed) return;

    string start = Config.StartGroup();
    foreach (TreeListSection<QuestData> section in _sections)
    {
      if (section.Header.ToString() == start) closed.Remove(section.Header);
      else if (!closed.Contains(section.Header)) closed.Add(section.Header);
    }

    _tree.Sections = _sections;
  }

  /// <summary>
  /// The row that shows when the window opens: the first one of the chosen
  /// group. Overall when that group is not there (Categories has no rows
  /// before the quest data is read).
  /// </summary>
  private QuestData? FirstRowOnLoad()
  {
    string start = Config.StartGroup();
    return _sections.FirstOrDefault((s) => s.Header.ToString() == start)?.Entries.FirstOrDefault() ?? _overall;
  }

  private void OnSearchChanged(ReadOnlySeString input)
  {
    _query = input.ToString().Trim();

    // A search answers in the Quests tab, from every quest, like the Quests panel.
    if (_query.Length > 0)
    {
      _questsTab = true;
      _needsTab = false;
      SyncTabs();
    }

    ShowDetail();
  }

  /// <summary>
  /// Lays out the view for the selected row, then rebuilds the addon's
  /// collision list.
  /// </summary>
  private void ShowDetail()
  {
    ShowDetailView();
    RefreshCollision();
  }

  /// <summary>
  /// The large nodes of the pane that catch the mouse: each list (for the
  /// scroll wheel) and each panel (its component frame). See <see cref="RefreshCollision"/>.
  /// </summary>
  private readonly List<(NodeBase Node, NodeBase Catcher)> _mouseCatchers = [];

  /// <summary>
  /// The game finds the node under the mouse without looking at whether the
  /// node is shown. A hidden list or panel keeps catching the mouse over the
  /// space it last filled, and the views share that space. A probe in game
  /// (8 Dec 2026) found the hidden sub-area list under the mouse over the
  /// quest list and over the Held leves list: no hover, no tooltip, and no
  /// click on any row or flag. A hidden panel took the Back button's click
  /// the same way (7 Dec 2026). So a hidden node here loses its collision
  /// flags, and a shown one gets them back. The addon then rebuilds its
  /// collision list, because it builds that list only when asked.
  /// </summary>
  private void RefreshCollision()
  {
    if (InternalAddon is null) return;

    foreach ((NodeBase node, NodeBase catcher) in _mouseCatchers)
    {
      if (node.IsVisible) catcher.AddNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
      else catcher.RemoveNodeFlags(NodeFlags.HasCollision, NodeFlags.RespondToMouse);
    }

    InternalAddon->UldManager.UpdateDrawNodeList();
    InternalAddon->UpdateCollisionNodeList(false);
  }

  private void ShowDetailView()
  {
    if (_heading is null || _bigCount is null || _summary is null || _listHeading is null || _list is null
        || _filterTabs is null)
      return;

    foreach (TextNode line in _huntLines) line.IsVisible = false;
    foreach ((TextNode text, TextButtonNode wiki) in _dutyRows) text.IsVisible = wiki.IsVisible = false;
    if (_overview is not null) _overview.IsVisible = false;
    foreach (TabPanelNode panel in _panels.Values) panel.IsVisible = false;
    foreach (TabPanelNode panel in _featurePanels.Values) panel.IsVisible = false;
    _shownPanel = null;
    if (_bonusText is not null) _bonusText.IsVisible = false;
    if (_gearList is not null) _gearList.IsVisible = false;
    if (_gearTabs is not null) _gearTabs.IsVisible = false;
    if (_ownedBox is not null) _ownedBox.IsVisible = false;
    foreach (TextNode header in _gearHeaders) header.IsVisible = false;
    if (_featureOpen is not null) _featureOpen.IsVisible = false;
    if (_areaList is not null) _areaList.IsVisible = false;
    if (_backButton is not null) _backButton.IsVisible = false;
    NeedsVisible = false;
    PlaceHeading(besideBack: false);

    RowKind kind = _selected is not null && _kinds.TryGetValue(_selected, out RowKind k) ? k
      : IsBonusRow(_selected) ? RowKind.Bonus
      : RowKind.Quests;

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

    if (kind == RowKind.Bonus)
    {
      ShowBonus();
      return;
    }

    if (IsSpecialRow(_selected))
    {
      ShowSpeciality();
      return;
    }

    if (kind != RowKind.Quests)
    {
      ShowAchievement(kind);
      return;
    }

    // A sub-area opened from the Progress tab: its own figures and quests, with
    // a Back button in the heading row.
    QuestData current = Shown ?? _selected;
    if (_drill.Count > 0)
    {
      _heading.String = DrillHeading();
      if (_backButton is not null) _backButton.IsVisible = true;
      PlaceHeading(besideBack: true);
    }

    int done = (int)current.NumComplete;
    int total = (int)current.Total;

    if (_needsTab && IsLeveRow)
    {
      ShowNeeds();
      return;
    }

    _needsSignature = "";

    if (_questsTab)
    {
      List<Types.Quest> quests = [];
      Collect(current, quests, _filter);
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
      ListVisible = false;
      _list.Options = [];

      float tableTop = _paneTop + BarHeight + Gap;
      _overview.Position = new Vector2(_rightX, tableTop);
      _overview.Size = new Vector2(_rightWidth, _paneBottom - tableTop);
      _overview.IsVisible = true;
      _overview.Refresh();
      return;
    }

    _filterTabs.IsVisible = false;
    ListVisible = true;
    PlaceList(PlaceSummary(withTabs: true));

    _bigCount.String = $"{done} of {total} quests";
    _summary.String = total > 0
      ? $"Completed {done}      Not yet done {total - done}      {(int)(done * 100f / total)}%"
      : "";

    // A row with sub-areas lists them. A click on one opens it here. The
    // quests of the whole row stay on the Quests tab.
    List<QuestData> areas = SubAreas(current);
    if (areas.Count > 0 && _areaList is not null)
    {
      ListVisible = false;
      _list.Options = [];
      _listHeading.String = $"Sub-areas — {areas.Count}";

      float top = _list.Position.Y;
      _areaList.Position = new Vector2(_rightX, top);
      Vector2 size = new(_rightWidth, _paneBottom - top);
      if (_areaList.Size != size) _areaList.Size = size;
      _areaList.Options = areas;
      _areaList.ClearSelection();
      if (!_keepScroll) _areaList.ResetScroll();
      _areaList.IsVisible = true;
      return;
    }

    List<Types.Quest> missing = [];
    Collect(current, missing, 2);

    _listHeading.String = missing.Count == 0
      ? "Nothing left. Every quest here is done."
      : missing.Count > MissingShown ? $"Still to do — first {MissingShown} of {missing.Count}" : $"Still to do — {missing.Count}";

    _list.Options = [.. missing.Take(MissingShown)];
    if (!_keepScroll) _list.ResetScroll();
  }

  /// <summary>
  /// The count, the summary line and the list heading, from the top of the pane,
  /// under the Progress/Quests tabs when they show. Returns where the content
  /// below them starts.
  /// </summary>
  private float PlaceSummary(bool withTabs)
  {
    float y = _paneTop;

    if (withTabs)
    {
      PlaceTabs(y);
      y += BarHeight + Gap;
    }
    else _detailTabs!.IsVisible = _leveTabs!.IsVisible = false;

    _bigCount!.IsVisible = _summary!.IsVisible = _listHeading!.IsVisible = true;
    _bigCount.Position = new Vector2(_rightX, y);
    _summary.Position = new Vector2(_rightX, y + 32.0f);
    _listHeading.Position = new Vector2(_rightX, y + 58.0f);

    return y + 58.0f + 28.0f;
  }

  /// <summary>The quest list fills the pane from <paramref name="y"/> to the bottom.</summary>
  private void PlaceList(float y)
  {
    Vector2 size = new(_rightWidth, _paneBottom - y);
    _list!.Position = new Vector2(_rightX, y);
    _list.Size = size;
  }

  /// <summary>
  /// Tabs, filter, list — nothing between them. The count and summary are hidden
  /// here, so the list moves up into their space instead of leaving a gap.
  /// </summary>
  private void ShowQuestList(List<Types.Quest> quests, bool filterVisible, List<DutyShorthand>? duties = null)
  {
    _bigCount!.IsVisible = _summary!.IsVisible = _listHeading!.IsVisible = false;

    float y = _paneTop;
    PlaceTabs(y);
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
    ListVisible = true;
    _list.Options = quests;
    if (!_keepScroll) _list.ResetScroll();
  }

  /// <summary>
  /// No Progress/Quests tabs: an achievement row has no quests, and a tab bar
  /// with Quests lit over a hunt list says otherwise.
  /// </summary>
  private void ShowAchievement(RowKind kind)
  {
    float y = PlaceSummary(withTabs: false);
    _filterTabs!.IsVisible = false;
    ListVisible = false;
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
    ListVisible = false;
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

    if (_openAt is not null)
    {
      SelectPendingRow();
    }
    else if (_pendingDrill is { } area)
    {
      _pendingDrill = null;
      _drill.Add(area);
      ShowDetail();
    }
    else if (_pendingBack)
    {
      _pendingBack = false;
      if (_drill.Count > 0) _drill.RemoveAt(_drill.Count - 1);
      ShowDetail();
    }

    long second = Environment.TickCount64 / 1000;
    if (second == _refreshedSecond) return;

    _refreshedSecond = second;

    // The pane's "N of M" lines are drawn once, so draw them again when the
    // selected row's figures change.
    (float, float)? before = _selected is null ? null : (_selected.NumComplete, _selected.Total);
    RefreshCounts();
    if (_selected is not null && before != (_selected.NumComplete, _selected.Total))
    {
      // A finished quest must not send the open list back to the top.
      _keepScroll = true;
      ShowDetail();
      _keepScroll = false;
    }

    // Bonuses start and end as the player plays, so the group is read again
    // each second. The tree is rebuilt only when the bonuses change.
    // Both groups are read every second, each on its own line so both fill.
    bool bonusesChanged = FillBonusRows(Bonuses.Read());
    bool featuresChanged = FillSpecialRows();
    if ((bonusesChanged || featuresChanged) && _tree is not null)
    {
      _tree.Sections = _sections;
      if (IsBonusRow(_selected) || IsSpecialRow(_selected)) ShowDetail();
    }
    else if (_gearList is { IsVisible: true } && Bonuses.CurrentJob() != _gearJob)
    {
      // A class change changes which Sanction gear the list shows.
      ShowDetail();
    }
    else if (_selected is not null && _bonusOf.TryGetValue(_selected, out ActiveBonus? timed)
             && timed.FreeCompany && (timed.RemainingSeconds > 0) != _shownWithTime)
    {
      // The time of a free company action became known (or ran out): new pane text.
      ShowDetail();
    }
    else if (_selected is not null && _bonusOf.TryGetValue(_selected, out ActiveBonus? shown)
             && (shown.RemainingSeconds > 0 || shown.Progress is not null) && _bigCount is not null)
    {
      // The time left in the large line follows the status each second.
      _bigCount.String = BonusHeadline(shown);
    }

    _list?.Update();
    if (_areaList is { IsVisible: true }) _areaList.Update();
    if (_needsTab && IsLeveRow && _needsList is { IsVisible: true } && second - _needsReadSecond >= NeedsRefreshSeconds)
      ShowNeeds();
    _tree?.Update();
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
    _featurePanels.Clear();
    _mouseCatchers.Clear();
    HuntTargetItemNode.Hunting = null;
    BeastItemNode.Bestiary = null;
    _shownPanel = null;
    _sections = [];
    _expansionRows = [];
    _categoryRows = [];
    _achievementRow = _huntRow = null;
    _bonusSection = null;
    _bonusRows.Clear();
    _bonusOf.Clear();
    _bonusKey = "";
    _restedRow = null;
    _foodRow = null;
    CategoryTreeItemNode.FiguresOf = null;
    _bonusText = null;
    _gearList = null;
    _featureOpen = null;
    _specialSection = null;
    _specialRows.Clear();
    _featureOfRow.Clear();
    _specialKey = "";
    _gearTabs = null;
    _gearHeaders.Clear();
    _gearCompany = 0;
    _ownedBox = null;
    _gearJob = "";
    _selected = _overall = null;
    _pane = _overview = null;
    _search = null;
    _wiki = null;
    _tree = null;
    _heading = _bigCount = _summary = _listHeading = null;
    _detailTabs = _filterTabs = _leveTabs = null;
    _list = null;
    _needsList = null;
    _needsTab = false;
    _needsSignature = "";
    LeveNeedItemNode.LeveNeeds = null;
    _areaList = null;
    _backButton = null;
    _drill.Clear();
    _pendingDrill = null;
    _pendingBack = false;
    SubAreaItemNode.LabelOf = null;

    base.OnFinalize(addon);
  }
}
