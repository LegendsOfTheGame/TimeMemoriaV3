#if DEBUG
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.BaseTypes;
using KamiToolKit.Classes;
using KamiToolKit.Nodes;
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

  private const int DutyRows = 3;
  private const float DutyRowHeight = 26.0f;

  // A search that names a duty (TEA, A8S, or part of its name) shows the duty
  // above the quests, with a button to its wiki page. Name, type and level only.
  private readonly List<(TextNode Text, TextButtonNode Wiki)> _dutyRows = [];
  private readonly string[] _dutyNames = new string[DutyRows];

  /// <summary>What a left-hand row stands for. Quest rows carry their quests in the node itself.</summary>
  private enum RowKind { Quests, HuntGroups, Gathered, Crafted, Duties }

  private readonly Dictionary<QuestData, RowKind> _kinds = [];

  private TextInputNode? _search;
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

    Vector2 origin = ContentStartPosition;
    float width = ContentSize.X;
    float height = ContentSize.Y;
    const float wikiWidth = 80.0f;

    _search = new TextInputNode
    {
      Position = origin,
      Size = new Vector2(width - wikiWidth - Gap, BarHeight),
      PlaceholderString = "Search . . .",
      AutoSelectAll = true,
      IsVisible = true,
      OnInputReceived = OnSearchChanged
    };
    AddNode(_search);

    _wiki = new TextButtonNode
    {
      Position = origin + new Vector2(width - wikiWidth, 0.0f),
      Size = new Vector2(wikiWidth, BarHeight),
      String = "Wiki",
      TextTooltip = "Search the FFXIV wiki. Shorthand works too — A8S, TEA, DRS.",
      IsVisible = true,
      OnClick = () => Windows.MainWindow.OpenWikiSearch(_query)
    };
    AddNode(_wiki);

    float bodyTop = origin.Y + BarHeight + Gap;
    float bodyHeight = height - BarHeight - Gap;
    float leftWidth = (float)Math.Floor(width * 0.34f);
    float rightX = origin.X + leftWidth + Gap * 2.0f;
    float rightWidth = width - leftWidth - Gap * 2.0f;

    _tree = new NestableTreeListNode<QuestData, CategoryTreeItemNode>
    {
      Position = new Vector2(origin.X, bodyTop),
      Size = new Vector2(leftWidth, bodyHeight),
      NoResultsString = "Nothing to show yet.",
      IsVisible = true,
      Sections = BuildSections(),
      OnItemSelected = OnRowSelected
    };
    AddNode(_tree);

    float y = bodyTop;

    _heading = Text(new Vector2(rightX, y), new Vector2(rightWidth, BarHeight), "Select a row on the left.",
      NativeTheme.HeadingFont, NativeTheme.HeadingFontSize + 2, AlignmentType.Center);
    y += BarHeight;

    _rightX = rightX;
    _rightWidth = rightWidth;
    _paneTop = y;
    _paneBottom = bodyTop + bodyHeight;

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
    AddNode(_detailTabs);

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
    AddNode(_filterTabs);

    _list = new ListNode<Types.Quest, QuestListItemNode>
    {
      Size = new Vector2(rightWidth, BarHeight),
      IsVisible = true,
      ShowNoResultsPlaceholder = false,
      OptionsList = []
    };
    AddNode(_list);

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
      AddNode(wiki);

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
    AddNode(node);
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
    }

    if (categories.Entries.Count > 0) sections.Add(categories);

    TreeListSection<QuestData> achievements = new() { Header = "Achievements" };

    int groups = Achievements.HuntGroupDefinitions.Count;
    int finished = Achievements.HuntGroupDefinitions.Count((g) =>
      Achievements.HuntGroups.TryGetValue(g.AchievementId, out HuntGroupReading? r) && r.Count >= g.Size);
    Add(achievements, new QuestData { Title = "A and S rank hunt groups", NumComplete = finished, Total = groups }, RowKind.HuntGroups);

    // No total: these counts have no fixed end, so the row shows no percentage.
    Add(achievements, new QuestData { Title = Tally("Gathered collectables", Achievements.Gathered) }, RowKind.Gathered);
    Add(achievements, new QuestData { Title = Tally("Crafted collectables", Achievements.Crafted) }, RowKind.Crafted);
    Add(achievements, new QuestData { Title = Tally("Duties completed", Achievements.Duties) }, RowKind.Duties);
    sections.Add(achievements);

    return sections;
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
      _list.OptionsList = [];
      return;
    }

    _heading.String = _selected.Title;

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

    _list.OptionsList = [.. missing.Take(MissingShown)];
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
    _list.OptionsList = quests;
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
    _list.OptionsList = [];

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
  }

  protected override void OnFinalize(AtkUnitBase* addon)
  {
    _kinds.Clear();
    _huntLines.Clear();
    _dutyRows.Clear();
    _selected = null;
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
