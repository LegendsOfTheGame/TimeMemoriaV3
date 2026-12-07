namespace TimeMemoria.Windows;

public partial class MainWindow(Configuration _configuration, IDataService _dataService, IClassJobProgressService _classJobProgress, ILedgerExportService _ledgerExport, INewsService _newsService, ITocService _tocService, IPacingService _pacing, IPlayerState _playerState, IFestivalService _festivals, IPlaytimeService _playtime, IQuestJournalService _journal, IQuestSnapshotService _snapshot, INativeUiService _nativeUi, IQuestPatchService _questPatch, IQuestMapService _questMap, IAchievementService _achievements, IFeatureService _features, ILanguageService _language, ILogger _logger) : Window("Tales of Milestones##TimeMemoriaMainWindow")
{
  private static readonly Vector4 HeaderColour = new(0.5f, 0.8f, 1.0f, 1.0f);

  // Leve title states. Yellow for a held leve matches LeveHelper, which many
  // leve players already read at a glance.
  private static readonly Vector4 LeveAcceptedColour = new(1.0f, 0.9f, 0.3f, 1.0f);
  private static readonly Vector4 LeveItemsHeldColour = new(0.45f, 0.9f, 0.45f, 1.0f);

  private string _searchQuery = "";

  private QuestData? _selectedCategory;
  private string _selectedLabel = "";
  private float _leftPanelWidth = 282f;

  private string _rebaselineDate = DateTime.Now.ToString("yyyy-MM-dd");

  /// <summary>Set by <see cref="OpenSettings"/>, used by the next draw only.</summary>
  private bool _selectSettingsTab;

  /// <summary>
  /// For the installer's Settings button. Opens instead of toggles, because
  /// that button must never close the window, and goes to the Settings tab
  /// instead of whichever tab was last open.
  /// </summary>
  public void OpenSettings()
  {
    IsOpen = true;
    _selectSettingsTab = true;
  }

  /// <summary>
  /// The Ko-fi heart in the title bar, beside collapse and close, the way
  /// AutoHook carries one. A link only: no counter, no popup, no reminder.
  /// Added here because a primary-constructor class has no constructor body,
  /// and PreDraw runs before the title bar is drawn, so it shows on the
  /// first frame. The count check keeps it to one button.
  /// </summary>
  public override void PreDraw()
  {
    if (TitleBarButtons.Count > 0) return;

    TitleBarButtons.Add(new TitleBarButton
    {
      Icon = FontAwesomeIcon.Heart,
      IconOffset = new Vector2(2, 1),
      ShowTooltip = () => ImGui.SetTooltip("Support Tales of Milestones"),
      Click = (_) => Dalamud.Utility.Util.OpenLink(KofiUrl)
    });
  }

  public override void Draw()
  {
#if DEBUG
    _frameTimer ??= new FrameTimer("classic", _logger);
    long updateStart = Stopwatch.GetTimestamp();
#endif
    _dataService.UpdateQuestData();
#if DEBUG
    _frameTimer.Add("update", updateStart);
    _timedTab = "";
    long buildStart = Stopwatch.GetTimestamp();
#endif

    DrawWindow();

#if DEBUG
    _frameTimer.Add("build", buildStart);
    _frameTimer.EndFrame(_timedTab);
#endif
  }

#if DEBUG
  private FrameTimer? _frameTimer;

  public override void OnClose()
  {
    _frameTimer?.Flush();
    base.OnClose();
  }

  /// <summary>The tab that drew this frame. Each tab branch sets it.</summary>
  private string _timedTab = "";
#endif

  [Conditional("DEBUG")]
  private void TimedTab(string tab)
  {
#if DEBUG
    _timedTab = tab;
#endif
  }

  private void DrawWindow()
  {
    Flags =ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
    // Matches the native window's default. The native one borrows its size from
    // here, so starting them the same means a first run looks right either way
    // rather than the native window clamping up from a smaller classic default.
    ImGui.SetNextWindowSize(new Vector2(956, 689), ImGuiCond.FirstUseEver);
    SizeConstraints = new()
    {
      MinimumSize = new Vector2(475, 240),
      MaximumSize = new Vector2(float.MaxValue)
    };

    RememberSizeForNativeWindow();

    using (ImRaii.TabBarDisposable tabBar = ImRaii.TabBar("##tabBar", ImGuiTabBarFlags.None))
    {
      if (!tabBar.Success) return;

      using (ImRaii.TabItemDisposable tabItem = ImRaii.TabItem("Overview"))
        if (tabItem.Success) { TimedTab("Overview"); DrawOverviewTab(); }

      using (ImRaii.TabItemDisposable tabItem = ImRaii.TabItem("Quests"))
        if (tabItem.Success) { TimedTab("Quests"); DrawQuestsTab(); }

      using (ImRaii.TabItemDisposable tabItem = ImRaii.TabItem("News"))
        if (tabItem.Success) { TimedTab("News"); DrawNewsTab(); }

      using (ImRaii.TabItemDisposable tabItem = ImRaii.TabItem("What's New"))
        if (tabItem.Success) { TimedTab("WhatsNew"); DrawWhatsNewTab(); }

      using (ImRaii.TabItemDisposable tabItem = ImRaii.TabItem("Progression"))
        if (tabItem.Success) { TimedTab("Progression"); DrawProgressionTab(); }

      ImGuiTabItemFlags settingsFlags = _selectSettingsTab ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None;
      _selectSettingsTab = false;

      using (ImRaii.TabItemDisposable tabItem = ImRaii.TabItem("Settings", settingsFlags))
        if (tabItem.Success) { TimedTab("Settings"); DrawSettingsTab(); }

      using (ImRaii.TabItemDisposable tabItem = ImRaii.TabItem("Help"))
        if (tabItem.Success) { TimedTab("Help"); DrawHelpTab(); }

      using (ImRaii.TabItemDisposable tabItem = ImRaii.TabItem("Credits"))
        if (tabItem.Success) { TimedTab("Credits"); DrawCreditsTab(); }
    }
  }

  private void DrawOverviewTab()
  {
    using ImRaii.ChildDisposable child = ImRaii.Child("##overviewTab", ImGuiHelpers.ScaledVector2(0), true);
    if (!child.Success) return;

    IReadOnlyList<ExpansionProgress> expansions = _dataService.ExpansionProgress;
    IReadOnlyList<CategoryProgress> categories = _dataService.CategoryProgress;

    // Expansion figures already exclude whatever the settings exclude, so these
    // rows always sum to the overall line.
    int overallComplete = expansions.Sum((e) => e.NumComplete);
    int overallTotal = expansions.Sum((e) => e.Total);

    ImGui.TextColored(HeaderColour, "Quest Completion Progress");
    ImGui.Spacing();
    ImGui.Separator();
    ImGui.Spacing();

    DrawProgressRow("Overall", overallComplete, overallTotal);
    ImGui.Spacing();

    foreach (ExpansionProgress expansion in expansions)
      DrawProgressRow(expansion.Name, expansion.NumComplete, expansion.Total);

    if (categories.Count > 0)
    {
      ImGui.Spacing();
      ImGui.Spacing();
      ImGui.TextColored(HeaderColour, "By Category");
      ImGui.Spacing();
      ImGui.Separator();
      ImGui.Spacing();

      // Excluded sections still show their real numbers, greyed, so nothing
      // silently vanishes -- it is just visibly not counted.
      foreach (CategoryProgress category in categories)
        DrawProgressRow(category.Name, category.NumComplete, category.Total, category.Excluded);

      if (categories.Any((c) => c.Excluded))
        ImGui.TextDisabled("  Greyed categories are shown but not counted in the totals above.");
    }

    // Absent, not zero, until the Achievements window has loaded this login --
    // the same distinction "By Category" draws by hiding when there is nothing
    // to show, rather than printing a heading over a false 0/0.
    if (_achievements.Totals is { } totals)
    {
      ImGui.Spacing();
      ImGui.Spacing();
      ImGui.TextColored(HeaderColour, "Achievements");
      ImGui.Spacing();
      ImGui.Separator();
      ImGui.Spacing();

      DrawProgressRow("Overall", totals.Complete, totals.Total);
    }

    ImGui.Spacing();
    ImGui.Spacing();
    ImGui.Separator();
    ImGui.Spacing();

    DrawSuggestedQuest();
  }

  /// <summary>
  /// The native window has no resize handle; this one does. So its size is
  /// borrowed from here, and persisted, meaning the native window can be sized
  /// even by someone who never opens this one twice.
  ///
  /// Saving is deliberately not done per frame — a drag would write the config
  /// file hundreds of times. It is written once the size has settled.
  /// </summary>
  private void RememberSizeForNativeWindow()
  {
    Vector2 size = ImGui.GetWindowSize();

    if (Math.Abs(size.X - _configuration.NativeWindowWidth) < 1f &&
        Math.Abs(size.Y - _configuration.NativeWindowHeight) < 1f)
    {
      // Unchanged. If a resize just finished, commit it.
      if (_sizeDirty)
      {
        _configuration.Save();
        _sizeDirty = false;
      }

      return;
    }

    _configuration.NativeWindowWidth = size.X;
    _configuration.NativeWindowHeight = size.Y;
    _sizeDirty = true;
  }

  private bool _sizeDirty;

  /// <summary>One aligned "name  complete/total  percent" line.</summary>
  private static void DrawProgressRow(string label, int complete, int total, bool dimmed = false)
  {
    float percentX = ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize("100%").X - 8f;
    float countX = percentX - ImGui.CalcTextSize("00000/00000").X - 16f;

    string count = $"{complete}/{total}";
    string percent = total > 0 ? $"{(int)(complete / (float)total * 100f)}%" : "—";

    if (dimmed)
    {
      ImGui.TextDisabled(label);
      ImGui.SameLine(countX);
      ImGui.TextDisabled(count);
      ImGui.SameLine(percentX);
      ImGui.TextDisabled(percent);
      return;
    }

    ImGui.Text(label);
    ImGui.SameLine(countX);
    ImGui.Text(count);
    ImGui.SameLine(percentX);
    ImGui.Text(percent);
  }

  /// <summary>
  /// The next unfinished quest in release order, with where it sits and where it
  /// starts, so the answer to "what now" is one glance rather than a search.
  /// </summary>
  private void DrawSuggestedQuest()
  {
    ImGui.TextColored(new Vector4(1.0f, 1.0f, 0.5f, 1.0f), "Suggested Quest");
    ImGui.Spacing();

    Types.Quest? quest = _dataService.FindOldestIncomplete(out string expansion, out string category);
    if (quest == null)
    {
      ImGui.TextDisabled("  Nothing left — every tracked quest is complete.");
      return;
    }

    if (expansion.Length > 0) ImGui.TextDisabled($"  {expansion}");
    if (category.Length > 0) ImGui.TextDisabled($"    {category}");

    ImGui.Text($"      {quest.Title}");
    if (quest.Ids.Count > 0)
    {
      ImGui.SameLine();
      ImGui.TextDisabled($"[{quest.Ids[0]}]");
    }

    string where = quest.Area.Length > 0 ? $"Level {quest.Level} • {quest.Area}" : $"Level {quest.Level}";
    ImGui.TextDisabled($"      {where}");
  }

  private void DrawQuestsTab()
  {
    // Settings can now be changed from the native window too, which can hide
    // whatever is currently selected here. Re-checking each draw makes this
    // self-healing rather than requiring every settings control everywhere to
    // remember to notify this window.
    ResetSelections();

    DrawSearchBar();

    float totalWidth = ImGui.GetContentRegionAvail().X;
    float splitterWidth = 4f;
    float leftWidth = Math.Clamp(_leftPanelWidth, 200f, Math.Max(220f, totalWidth - 220f));
    float rightWidth = totalWidth - leftWidth - splitterWidth - (ImGui.GetStyle().ItemSpacing.X * 2);
    float panelHeight = ImGui.GetContentRegionAvail().Y;

    DrawQuestTree(leftWidth, panelHeight);
    DrawSplitter(splitterWidth, panelHeight, totalWidth);

    // Searching replaces the selection view. A tree is the right way to browse
    // seven thousand quests and the wrong way to find one you can already name.
    if (IsSearching) DrawSearchResults(rightWidth, panelHeight);
    else DrawQuestList(rightWidth, panelHeight);
  }

  private bool IsSearching => _searchQuery.Trim().Length >= 2;

  /// <summary>
  /// Where an empty search goes. The Main Scenario is the one article everyone
  /// wants sooner or later, and it is the wiki's own index of the story in
  /// order — a better landing place than the search box with nothing in it.
  /// </summary>
  private const string MainScenarioArticle = "https://ffxiv.consolegameswiki.com/wiki/Main_Scenario_Quests";

  /// <summary>
  /// Opens the wiki's own search rather than guessing an article URL — a quest
  /// name does not reliably map to a page title, and a search that finds
  /// nothing beats a link that 404s.
  ///
  /// With nothing typed this opens the Main Scenario index instead of doing
  /// nothing. The button previously sat there inert, which reads as broken
  /// rather than as "type something first".
  /// </summary>
  internal static void OpenWikiSearch(string term)
  {
    // Quest names from the sheet can start with a game icon glyph from the
    // private-use range (U+E0BF on "For Want of a Memory"). The wiki title has
    // no such character, so leaving it in turns an exact match into a search.
    string query = Uri.EscapeDataString(PrivateUseGlyphs().Replace(term, "").Trim());

    Dalamud.Utility.Util.OpenLink(query.Length == 0
      ? MainScenarioArticle
      : $"https://ffxiv.consolegameswiki.com/mediawiki/index.php?search={query}&title=Special%3ASearch&go=Go");
  }

  [GeneratedRegex(@"[-]")]
  private static partial Regex PrivateUseGlyphs();

  private void DrawSearchBar()
  {
    ImGui.SetNextItemWidth(-150.0f * ImGuiHelpers.GlobalScale);
    ImGui.InputTextWithHint("##questSearch", "Search quests...", ref _searchQuery, 128);

    // This plugin answers "what is left"; the wiki answers "how do I do it".
    // Handing the same words straight across saves retyping them.
    //
    // Deliberately outside the disabled block below: with an empty box this goes
    // to the Main Scenario index, so it always has somewhere to go.
    ImGui.SameLine();
    if (ImGui.Button("Wiki")) OpenWikiSearch(_searchQuery);
    if (ImGui.IsItemHovered())
      ImGui.SetTooltip(_searchQuery.Trim().Length == 0
        ? "Open the FFXIV wiki's Main Scenario index. Type something first to search instead."
        : "Search the FFXIV wiki. Shorthand works too — A8S, TEA, DRS.");

    using (ImRaii.DisabledDisposable disabled = ImRaii.Disabled(_searchQuery.Trim().Length == 0))
    {
      ImGui.SameLine();
      if (ImGui.Button("Clear")) _searchQuery = "";
    }

    ImGui.Spacing();
  }

  private void DrawSearchResults(float width, float height)
  {
    ImGui.SameLine();
    using ImRaii.ChildDisposable child = ImRaii.Child("##searchResults", new Vector2(width, height), true);
    if (!child.Success) return;

    List<(Types.Quest Quest, string Path)> results = _dataService.Search(_searchQuery);

    ImGui.Text($"\"{_searchQuery.Trim()}\"");
    ImGui.SameLine();
    ImGui.TextDisabled($"— {results.Count} result{(results.Count == 1 ? "" : "s")}{(results.Count >= 200 ? " (capped)" : "")}");
    ImGui.Separator();
    ImGui.Spacing();

    if (results.Count == 0)
    {
      ImGui.TextDisabled("Nothing matched.");
      return;
    }

    using ImRaii.TableDisposable table = ImRaii.Table("##searchTable", 4,
      ImGuiTableFlags.ScrollY | ImGuiTableFlags.BordersInnerV, ImGui.GetContentRegionAvail());
    if (!table.Success) return;

    ImGui.TableSetupScrollFreeze(0, 1);
    ImGui.TableSetupColumn("##check", ImGuiTableColumnFlags.WidthFixed, 22f);
    ImGui.TableSetupColumn("##level", ImGuiTableColumnFlags.WidthFixed, 36f);
    ImGui.TableSetupColumn("Title", ImGuiTableColumnFlags.WidthStretch);
    ImGui.TableSetupColumn("Where", ImGuiTableColumnFlags.WidthFixed, 260f);
    ImGui.TableHeadersRow();

    foreach ((Types.Quest quest, string path) in results)
    {
      bool complete = _dataService.IsQuestComplete(quest);

      ImGui.TableNextRow();
      ImGui.TableNextColumn();
      if (complete)
      {
        using (ImRaii.FontDisposable font = ImRaii.PushFont(UiBuilder.IconFont))
          ImGui.TextUnformatted(FontAwesomeIcon.Check.ToIconString());
      }

      ImGui.TableNextColumn();
      ImGui.TextDisabled(quest.Level.ToString());

      ImGui.TableNextColumn();
      string title = quest.Ids.Count > 0 ? $"{quest.Title} [{quest.Ids[0]}]" : quest.Title;
      if (complete) ImGui.TextDisabled(title);
      else ImGui.Text(title);

      // The path is what makes a flat result usable -- otherwise you find the
      // quest but still have no idea where it lives.
      ImGui.TableNextColumn();
      ImGui.TextDisabled(path);
      if (ImGui.IsItemHovered()) ImGui.SetTooltip(path);
    }
  }

  /// <summary>
  /// Left panel: expansion, then journal section, then category. Percentages sit
  /// on a fixed column so they line up regardless of nesting depth.
  /// </summary>
  private void DrawQuestTree(float width, float height)
  {
    using ImRaii.ChildDisposable child = ImRaii.Child("##questTree", new Vector2(width, height), true);
    if (!child.Success) return;

    float percentX = ImGui.GetWindowWidth()
                     - ImGui.CalcTextSize("100%").X
                     - ImGui.GetStyle().WindowPadding.X
                     - ImGui.GetStyle().ScrollbarSize;

    foreach (QuestData expansion in _dataService.QuestData.Categories)
    {
      UnlockState state = _tocService.GetUnlockState(expansion.SortKey);
      if (state != UnlockState.Unlocked)
      {
        DrawLockedExpansion(expansion, state, percentX);
        continue;
      }

      bool expansionOpen = ImGui.TreeNodeEx($"{expansion.Title}##exp_{expansion.Title}", ImGuiTreeNodeFlags.SpanAvailWidth);
      DrawPercentAt(percentX, expansion.NumComplete, expansion.Total);
      if (!expansionOpen) continue;

      foreach (QuestData section in expansion.Categories)
      {
        bool sectionOpen = ImGui.TreeNodeEx($"{section.Title}##sec_{expansion.Title}_{section.Title}", ImGuiTreeNodeFlags.SpanAvailWidth);
        DrawPercentAt(percentX, section.NumComplete, section.Total);
        if (!sectionOpen) continue;

        foreach (QuestData category in section.Categories)
        {
          bool selected = ReferenceEquals(_selectedCategory, category);

          if (ImGui.Selectable($"  {category.Title}##cat_{expansion.Title}_{section.Title}_{category.Title}",
                               selected, ImGuiSelectableFlags.None,
                               new Vector2(Math.Max(percentX - ImGui.GetCursorPosX() - 4f, 1f), 0)))
          {
            _selectedCategory = category;
            _selectedLabel = $"{expansion.Title} — {section.Title} — {category.Title}";
          }

          DrawPercentAt(percentX, category.NumComplete, category.Total);
        }

        ImGui.TreePop();
      }

      ImGui.TreePop();
    }
  }

  /// <summary>
  /// Explains why the tree's percentages can differ from the Overview's. Only
  /// appears when something is actually excluded -- otherwise the two agree and
  /// there is nothing to explain.
  /// </summary>
  private void DrawExclusionNote()
  {
    List<string> excluded = [];
    if (_configuration.ExcludeLevequests) excluded.Add("Levequests");
    if (_configuration.ExcludeOtherQuests) excluded.Add("Other Quests");
    if (excluded.Count == 0) return;

    ImGui.Spacing();
    ImGui.Spacing();
    ImGui.TextDisabled($"{string.Join(" and ", excluded)} {(excluded.Count == 1 ? "is" : "are")} left out of the");
    ImGui.TextDisabled("Overview totals, but shown here in full — so percentages");
    ImGui.TextDisabled("in this tab will not match the Overview.");
  }

  private static void DrawPercentAt(float x, float complete, float total)
  {
    ImGui.SameLine(x);
    ImGui.TextDisabled(total > 0 ? $"{(int)(complete / total * 100f)}%" : "—");
  }

  /// <summary>Draggable divider between the tree and the quest list.</summary>
  private void DrawSplitter(float width, float height, float totalWidth)
  {
    ImGui.SameLine();
    Vector2 pos = ImGui.GetCursorScreenPos();
    ImGui.InvisibleButton("##splitter", new Vector2(width, height));

    bool hovered = ImGui.IsItemHovered();
    bool active = ImGui.IsItemActive();
    if (hovered || active) ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeAll);
    if (active)
      _leftPanelWidth = Math.Clamp(_leftPanelWidth + ImGui.GetIO().MouseDelta.X, 200f, Math.Max(220f, totalWidth - 220f));

    uint colour = active ? ImGui.GetColorU32(ImGuiCol.SeparatorActive)
                  : hovered ? ImGui.GetColorU32(ImGuiCol.SeparatorHovered)
                  : ImGui.GetColorU32(ImGuiCol.Separator);

    float midX = pos.X + (width / 2f);
    ImGui.GetWindowDrawList().AddLine(new Vector2(midX, pos.Y), new Vector2(midX, pos.Y + height), colour, 1f);
  }

  /// <summary>
  /// Right panel: the selected category's quests, grouped under their journal
  /// genre or place name, which is what gives raid series and sidequest areas
  /// their headers.
  /// </summary>
  private void DrawQuestList(float width, float height)
  {
    ImGui.SameLine();
    using ImRaii.ChildDisposable child = ImRaii.Child("##questList", new Vector2(width, height), true);
    if (!child.Success) return;

    if (_selectedCategory == null)
    {
      float centre = (ImGui.GetContentRegionAvail().Y / 2f) - ImGui.GetTextLineHeight();
      ImGui.SetCursorPosY(ImGui.GetCursorPosY() + Math.Max(centre, 0f));
      ImGui.TextDisabled("Select a category on the left.");

      // The tree deliberately shows everything, so its percentages will not match
      // the Overview while an exclusion is on. Said once, here, rather than
      // leaving the difference to be noticed and puzzled over.
      DrawExclusionNote();
      return;
    }

    float statsWidth = ImGui.CalcTextSize($"{_selectedCategory.NumComplete}/{_selectedCategory.Total} 100%").X;
    ImGui.Text(_selectedLabel);
    ImGui.SameLine(ImGui.GetContentRegionAvail().X - statsWidth);
    ImGui.TextDisabled(_selectedCategory.Total > 0
      ? $"{_selectedCategory.NumComplete}/{_selectedCategory.Total} {(int)(_selectedCategory.NumComplete / _selectedCategory.Total * 100f)}%"
      : "—");
    ImGui.Separator();
    ImGui.Spacing();

    // The turn-in column only exists where some leve takes repeat hand-ins.
    // Everywhere else it would be an empty strip. A different table id per
    // shape keeps ImGui from carrying column widths across the two layouts.
    bool turnInColumn = _selectedCategory.Categories.Any((g) => g.Quests.Any((q) => q.TurnIns > 1));

    using ImRaii.TableDisposable table = ImRaii.Table(turnInColumn ? "##questTableTurnIns" : "##questTable", turnInColumn ? 7 : 6,
      ImGuiTableFlags.ScrollY | ImGuiTableFlags.BordersInnerV, ImGui.GetContentRegionAvail());
    if (!table.Success) return;

    ImGui.TableSetupScrollFreeze(0, 1);
    ImGui.TableSetupColumn("##check", ImGuiTableColumnFlags.WidthFixed, 22f);
    ImGui.TableSetupColumn("##level", ImGuiTableColumnFlags.WidthFixed, 36f);
    if (turnInColumn) ImGui.TableSetupColumn("##turnIns", ImGuiTableColumnFlags.WidthFixed, 24f);
    ImGui.TableSetupColumn("Title", ImGuiTableColumnFlags.WidthStretch);
    ImGui.TableSetupColumn("Patch", ImGuiTableColumnFlags.WidthFixed, 46f);
    ImGui.TableSetupColumn("Area", ImGuiTableColumnFlags.WidthFixed, 140f);
    ImGui.TableSetupColumn("Done", ImGuiTableColumnFlags.WidthFixed, 90f);
    ImGui.TableHeadersRow();

    foreach (QuestData genre in _selectedCategory.Categories)
    {
      List<Types.Quest> visible = [.. genre.Quests.Where((q) => !q.Hide)];
      if (visible.Count == 0) continue;

      // Genre header, only when the category actually splits into several.
      if (_selectedCategory.Categories.Count > 1)
      {
        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        ImGui.TableNextColumn();
        if (turnInColumn) ImGui.TableNextColumn();
        ImGui.TableNextColumn();
        ImGui.TextColored(HeaderColour, genre.Title);
        ImGui.TableNextColumn();
        ImGui.TableNextColumn();
        ImGui.TableNextColumn();
      }

      foreach (Types.Quest quest in visible)
      {
        bool complete = _dataService.IsQuestComplete(quest);

        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        if (complete)
        {
          using (ImRaii.FontDisposable font = ImRaii.PushFont(UiBuilder.IconFont))
            ImGui.TextUnformatted(FontAwesomeIcon.Check.ToIconString());
        }

        ImGui.TableNextColumn();
        ImGui.TextDisabled(quest.Level.ToString());

        if (turnInColumn)
        {
          ImGui.TableNextColumn();
          if (quest.TurnIns > 1)
          {
            ImGui.TextDisabled($"x{quest.TurnIns}");
            if (ImGui.IsItemHovered())
              ImGui.SetTooltip($"The items can be turned in up to {quest.TurnIns} times for one leve allowance.");
          }
        }

        ImGui.TableNextColumn();
        string title = quest.Ids.Count > 0 ? $"{quest.Title} [{quest.Ids[0]}]" : quest.Title;
        bool accepted = _dataService.IsLeveAccepted(quest);
        bool itemsHeld = _dataService.HasLeveItems(quest);

        // Items in the bags outranks held: it is the more specific news, and
        // a held leve with its items ready is exactly the one to turn in.
        if (itemsHeld) ImGui.TextColored(LeveItemsHeldColour, title);
        else if (accepted) ImGui.TextColored(LeveAcceptedColour, title);
        else if (complete) ImGui.TextDisabled(title);
        else ImGui.Text(title);
        DrawLeveTitleTooltip(quest, accepted, itemsHeld);
        DrawLeveDetail(quest);

        ImGui.TableNextColumn();
        DrawPatchCell(quest);

        ImGui.TableNextColumn();
        ImGui.TextDisabled(quest.Area);
        if (ImGui.IsItemClicked()) OpenAreaMap(quest);
        string? mapLabel = _questMap.GetIssuerLabel(quest);
        if (mapLabel is not null) DrawUrlTooltip(mapLabel);

        // Quests finished before the journal existed all share one placeholder
        // date, so they are labelled rather than repeating it on every row --
        // and labelled rather than left blank, since an empty column reads as
        // broken rather than as "no date exists for this".
        ImGui.TableNextColumn();
        if (complete && quest.Ids.Count > 0)
        {
          string? done = _journal.GetCompletionDate(quest.Ids[0]);

          if (_journal.IsPriorToTracking(done))
          {
            ImGui.TextDisabled("Pre-Plugin");
            if (ImGui.IsItemHovered())
              ImGui.SetTooltip("Completed before this plugin started recording dates.\nThe game does not store them, so it cannot be recovered.");
          }
          else if (done is not null)
          {
            // Stored with seconds for forensic value; shown as just the date,
            // since the column is about "which day", not "which moment".
            ImGui.TextDisabled(done[..10]);
            if (done.Length > 10 && ImGui.IsItemHovered())
              ImGui.SetTooltip(done);
          }
        }
      }

      // Genre headers need the extra cell now that the table has five columns.
      _ = 0;
    }
  }

  private void DrawSearchResults()
  {
    List<(Types.Quest quest, string categoryPath, QuestData topLevelCategory, QuestData directParentCategory)> allQuests = GetQuests();
    List<(Types.Quest quest, string categoryPath, QuestData topLevelCategory, QuestData directParentCategory)> filteredQuests = allQuests.Where(questWithCategory =>
        questWithCategory.quest.Title.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase) ||
        questWithCategory.quest.Area.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase)).ToList();

    ImGui.Text($"Search Results ({filteredQuests.Count} found)");
    ImGui.Separator();

    Vector2 availableSize = ImGui.GetContentRegionAvail();
    using ImRaii.ChildDisposable child = ImRaii.Child("##searchResultsScroll", availableSize, false, ImGuiWindowFlags.HorizontalScrollbar);
    if (!child.Success) return;

    using ImRaii.TableDisposable table = ImRaii.Table("##globalQuestTable", 5, ImGuiTableFlags.Resizable |
          ImGuiTableFlags.BordersOuter |
          ImGuiTableFlags.BordersV |
          ImGuiTableFlags.ScrollX |
          ImGuiTableFlags.SizingFixedFit);
    if (!table.Success) return;


    ImGui.TableSetupColumn("##check", ImGuiTableColumnFlags.WidthFixed, 30.0f);
    ImGui.TableSetupColumn("Title", ImGuiTableColumnFlags.WidthFixed, 200.0f);
    ImGui.TableSetupColumn("Category", ImGuiTableColumnFlags.WidthFixed, 250.0f);
    ImGui.TableSetupColumn("Area", ImGuiTableColumnFlags.WidthFixed, 180.0f);
    ImGui.TableSetupColumn("Level", ImGuiTableColumnFlags.WidthFixed, 60.0f);
    ImGui.TableHeadersRow();

    foreach ((Types.Quest quest, string categoryPath, QuestData topLevelCategory, QuestData directParentCategory) in filteredQuests)
    {
      if (!quest.Hide)
      {
        ImGui.TableNextColumn();
        if (_dataService.IsQuestComplete(quest))
        {
          ImGui.PushFont(UiBuilder.IconFont);
          ImGui.TextUnformatted(FontAwesomeIcon.Check.ToIconString());
          ImGui.PopFont();
          quest.Hide = _configuration.DisplayOption == 2;
        }

        ImGui.TableNextColumn();
        ImGui.Text(quest.Title);

        ImGui.TableNextColumn();

        // Use the direct parent category title instead of the full path
        if (ImGui.Selectable($"{directParentCategory.Title}##{quest.Ids[0]}_category"))
        {
          NavigateToCategory(topLevelCategory, directParentCategory);
        }

        ImGui.TableNextColumn();
        if (ImGui.Selectable($"{quest.Area}##{quest.Ids[0]}"))
          OpenAreaMap(quest);
        string? mapLabel = _questMap.GetIssuerLabel(quest);
        if (mapLabel is not null) DrawUrlTooltip(mapLabel);
        ImGui.TableNextColumn();
        ImGui.Text($"{quest.Level}");
        ImGui.TableNextRow();
      }
    }
  }

  private List<(Types.Quest quest, string categoryPath, QuestData topLevelCategory, QuestData directParentCategory)> GetQuests()
  {
    List<(Types.Quest quest, string categoryPath, QuestData topLevelCategory, QuestData directParentCategory)> allQuests = [];

    foreach (QuestData category in _dataService.QuestData.Categories)
    {
      if (!category.Hide)
      {
        GetQuestsData(category, category, category.Title, allQuests);
      }
    }

    return allQuests;
  }

  private void GetQuestsData(QuestData currentCategory, QuestData topLevelCategory, string categoryPath, List<(Types.Quest quest, string categoryPath, QuestData topLevelCategory, QuestData directParentCategory)> allQuests)
  {
    foreach (Types.Quest quest in currentCategory.Quests)
    {
      allQuests.Add((quest, categoryPath, topLevelCategory, currentCategory));
    }

    foreach (QuestData subCategory in currentCategory.Categories)
    {
      if (!subCategory.Hide)
      {
        string newPath = $"{categoryPath} > {subCategory.Title}";
        GetQuestsData(subCategory, topLevelCategory, newPath, allQuests);
      }
    }
  }

  private void NavigateToCategory(QuestData topLevelCategory, QuestData directParentCategory)
  {
    _searchQuery = "";
    _selectedCategory = directParentCategory == topLevelCategory
      ? topLevelCategory.Categories.Find((c) => !c.Hide)
      : directParentCategory;
    _selectedLabel = _selectedCategory?.Title ?? "";
  }

  private void GetQuests(QuestData questData, string categoryPath, List<(Types.Quest quest, string categoryPath)> allQuests)
  {
    foreach (Types.Quest quest in questData.Quests)
    {
      allQuests.Add((quest, categoryPath));
    }

    foreach (QuestData subCategory in questData.Categories)
    {
      if (!subCategory.Hide)
      {
        string newPath = $"{categoryPath} > {subCategory.Title}";
        GetQuests(subCategory, newPath, allQuests);
      }
    }
  }

  private void DrawQuestTable(List<Types.Quest> quests)
  {
    using ImRaii.TableDisposable table = ImRaii.Table("##questTable", 4, ImGuiTableFlags.SizingStretchSame);
    if (!table.Success) return;

    ImGui.TableSetupColumn("##check", ImGuiTableColumnFlags.None, 0.10f);
    ImGui.TableSetupColumn("Title");
    ImGui.TableSetupColumn("Area", ImGuiTableColumnFlags.None, 0.70f);
    ImGui.TableSetupColumn("Level", ImGuiTableColumnFlags.None, 0.30f);
    ImGui.TableHeadersRow();
    foreach (Types.Quest quest in quests)
    {
      if (!quest.Hide)
      {
        ImGui.TableNextColumn();
        if (_dataService.IsQuestComplete(quest))
        {
          ImGui.PushFont(UiBuilder.IconFont);
          ImGui.TextUnformatted(FontAwesomeIcon.Check.ToIconString());
          ImGui.PopFont();
          quest.Hide = _configuration.DisplayOption == 2;
        }

        ImGui.TableNextColumn();
        ImGui.Text(quest.Title);
        ImGui.TableNextColumn();
        if (ImGui.Selectable($"{quest.Area}##{quest.Ids[0]}")) OpenAreaMap(quest);
        string? mapLabel = _questMap.GetIssuerLabel(quest);
        if (mapLabel is not null) DrawUrlTooltip(mapLabel);
        ImGui.TableNextColumn();
        ImGui.Text($"{quest.Level}");
        ImGui.TableNextRow();
      }
    }
  }

  private void DrawSettingsTab()
  {
    using ImRaii.ChildDisposable child = ImRaii.Child("##settingsTab", ImGuiHelpers.ScaledVector2(0), true);
    if (!child.Success) return;

    ImGui.SetNextItemWidth(130 * ImGuiHelpers.GlobalScale);
    int displayOption = _configuration.DisplayOption;
    string[] displayList = ["Show All", "Show Complete", "Show Incomplete"];

    using (ImRaii.ComboDisposable combo = ImRaii.Combo("##displayOption", displayList[displayOption]))
    {
      if (combo.Success)
      {
        for (int i = 0; i < displayList.Length; i++)
        {
          if (ImGui.Selectable(displayList[i]))
          {
            _configuration.DisplayOption = i;
            _configuration.Save();
            _dataService.UpdateQuestData(true);
            ResetSelections();
          }

          if (displayOption == i) ImGui.SetItemDefaultFocus();
        }
      }
    }

    ImGui.Spacing();

    bool showCount = _configuration.ShowCount;
    if (ImGui.Checkbox("Show count \"Main Scenario 502/843\"", ref showCount))
    {
      _configuration.ShowCount = showCount;
      _configuration.Save();
    }

    ImGui.Spacing();

    bool showPercentage = _configuration.ShowPercentage;
    if (ImGui.Checkbox("Show percentage \"Tribal Quests 32.13%\"", ref showPercentage))
    {
      _configuration.ShowPercentage = showPercentage;
      _configuration.Save();
    }

    ImGui.Spacing();

    bool excludeOtherQuests = _configuration.ExcludeOtherQuests;
    if (ImGui.Checkbox("Exclude \'Other Quests\' from Overall", ref excludeOtherQuests))
    {
      _configuration.ExcludeOtherQuests = excludeOtherQuests;
      _configuration.Save();
      _dataService.UpdateQuestData(true);
    }

    bool excludeLevequests = _configuration.ExcludeLevequests;
    if (ImGui.Checkbox("Exclude \'Levequests\' from Overall", ref excludeLevequests))
    {
      _configuration.ExcludeLevequests = excludeLevequests;
      _configuration.Save();
      _dataService.UpdateQuestData(true);
    }

    ImGui.Spacing();

    bool showJobQuestsInOldest = _configuration.ShowJobQuestsInOldest;
    if (ImGui.Checkbox("Show job quests in \'Oldest unfinished\'", ref showJobQuestsInOldest))
    {
      _configuration.ShowJobQuestsInOldest = showJobQuestsInOldest;
      _configuration.Save();
      _dataService.UpdateQuestData(true);
    }

    if (ImGui.IsItemHovered())
      ImGui.SetTooltip(
        "Every A Realm Reborn class has a level 1 unlock quest, and they tie on both\n" +
        "sort keys — so a character who has not taken them all can find the shortlist\n" +
        "made of nothing else. Turning this off looks past them.");

    bool showLevequestsInOldest = _configuration.ShowLevequestsInOldest;
    if (ImGui.Checkbox("Show levequests in \'Oldest unfinished\'", ref showLevequestsInOldest))
    {
      _configuration.ShowLevequestsInOldest = showLevequestsInOldest;
      _configuration.Save();
      _dataService.UpdateQuestData(true);
    }

    if (ImGui.IsItemHovered())
      ImGui.SetTooltip(
        "Levequests are plentiful and cluster at low levels in the earliest patches,\n" +
        "so a pile of unclaimed ARR leves can fill the shortlist by itself. Turning\n" +
        "this off looks past them.");

    DrawSpoilerSettings();
    DrawInterfaceSettings();
    DrawFeatureSettings();
    DrawJournalSettings();
  }

  /// <summary>
  /// The optional features, one switch each, in the VanillaPlus manner. All
  /// start off. An enabled feature with a window gets an Open button beside it.
  /// </summary>
  private void DrawFeatureSettings()
  {
    ImGui.Spacing();
    ImGui.TextColored(HeaderColour, "Features");
    ImGui.Separator();
    ImGui.Spacing();

    ImGui.TextDisabled("Optional parts of Tales of Milestones. Turn on the ones that you want.");
    if (_nativeUi.IsReady && ImGui.SmallButton("Open the setup wizard##featureWizard")) _nativeUi.OpenFeatureWizard();
    ImGui.Spacing();

    foreach (Feature feature in _features.Features)
    {
      bool enabled = feature.IsEnabled;
      if (ImGui.Checkbox($"{feature.DisplayName}##feature{feature.Key}", ref enabled))
        _features.SetEnabled(feature, enabled);

      if (feature.IsEnabled && feature.CommandArgument is not null)
      {
        ImGui.SameLine();
        if (ImGui.SmallButton($"Open##featureOpen{feature.Key}")) feature.Open();
        ImGui.SameLine();
        ImGui.TextDisabled($"/tm {feature.CommandArgument}");
      }

      using (ImRaii.PushIndent())
        DrawWrappedDisabled(feature.Description);

      ImGui.Spacing();
    }
  }

  /// <summary>
  /// Lets the user widen the "Pre-Plugin" placeholder forward to a chosen date,
  /// for when some of the journal's real dates are known to be wrong (see the
  /// 29 Aug 2026 cross-character contamination). Scoped to "everything before
  /// this date", not a blanket reset, so genuine history past the cutoff
  /// survives -- see journal-hardening-plan.md for why that scoping matters.
  /// </summary>
  private void DrawJournalSettings()
  {
    ImGui.Spacing();
    ImGui.TextColored(HeaderColour, "Journal");
    ImGui.Separator();
    ImGui.Spacing();

    string? priorDate = _journal.PriorDate;
    if (priorDate is null)
    {
      ImGui.TextDisabled("No journal loaded yet.");
      return;
    }

    ImGui.TextWrapped($"Quests completed on {priorDate} or earlier are currently shown as Pre-Plugin.");
    ImGui.TextWrapped(
      "If some of those dates turned out to be wrong, pick a date below: everything " +
      "completed before it is re-marked Pre-Plugin, and nothing on or after it is " +
      "touched. The journal is backed up first.");

    ImGui.SetNextItemWidth(120 * ImGuiHelpers.GlobalScale);
    ImGui.InputTextWithHint("##rebaselineDate", "YYYY-MM-DD", ref _rebaselineDate, 10);

    bool validDate = DateOnly.TryParseExact(_rebaselineDate, "yyyy-MM-dd", null, DateTimeStyles.None, out DateOnly cutoff);
    bool afterCurrent = validDate && string.CompareOrdinal(cutoff.ToString("yyyy-MM-dd"), priorDate) > 0;
    int affected = afterCurrent ? _journal.CountBefore(cutoff) : 0;

    ImGui.SameLine();
    using (ImRaii.DisabledDisposable disabled = ImRaii.Disabled(!afterCurrent || affected == 0))
    {
      if (ImGui.Button("Set Baseline"))
        ImGui.OpenPopup("Confirm Baseline?");
    }

    if (!validDate)
      ImGui.TextDisabled("Enter a date as YYYY-MM-DD.");
    else if (!afterCurrent)
      ImGui.TextDisabled($"Must be after {priorDate}.");
    else
      ImGui.TextDisabled($"{affected} record(s) dated before {_rebaselineDate} will be marked Pre-Plugin.");

    if (ImGui.BeginPopupModal("Confirm Baseline?", ImGuiWindowFlags.AlwaysAutoResize))
    {
      ImGui.TextWrapped($"Mark {affected} completion(s) dated before {_rebaselineDate} as Pre-Plugin?");
      ImGui.TextWrapped("This cannot be undone from inside the plugin, though a backup file is written first.");
      ImGui.Spacing();

      if (ImGui.Button("Confirm"))
      {
        _journal.Rebaseline(cutoff);
        ImGui.CloseCurrentPopup();
      }

      ImGui.SameLine();
      if (ImGui.Button("Cancel"))
        ImGui.CloseCurrentPopup();

      ImGui.EndPopup();
    }
  }

  /// <summary>
  /// Which of the two windows the plugin opens. Both carry this control, so
  /// whichever one you are looking at can hand you the other.
  /// </summary>
  private void DrawInterfaceSettings()
  {
    ImGui.Spacing();
    ImGui.TextColored(HeaderColour, "Interface");
    ImGui.Separator();
    ImGui.Spacing();

    bool useNative = _configuration.UseNativeUi;
    if (ImGui.Checkbox("Use the game window for /tm", ref useNative))
    {
      _configuration.UseNativeUi = useNative;
      _configuration.Save();
    }

    ImGui.TextDisabled(useNative
      ? "  /tm opens the game window. This one stays available via /tm classic."
      : "  /tm opens this window.");

    ImGui.Spacing();

    int selected = Math.Max(0, Array.FindIndex(LanguageService.Options, o => o.Code == _configuration.Language));
    ImGui.SetNextItemWidth(260f);
    using (ImRaii.ComboDisposable combo = ImRaii.Combo("Language", LanguageService.Options[selected].Label))
    {
      if (combo.Success)
      {
        foreach ((string code, string label) in LanguageService.Options)
        {
          if (!ImGui.Selectable(label, code == _configuration.Language)) continue;
          _configuration.Language = code;
          _configuration.Save();
        }
      }
    }

    ImGui.TextDisabled($"  Showing: {_language.Current}. Only dates use it so far; the news feed is English.");

    ImGui.Spacing();

    // Offered here as well as in the game window's settings: /tmmini can be
    // opened from either, so the setting that governs it should be reachable
    // from either.
    bool alwaysVisible = _configuration.CompanionAlwaysVisible;
    if (ImGui.Checkbox("Keep /tmmini visible when the game hides the UI", ref alwaysVisible))
    {
      _configuration.CompanionAlwaysVisible = alwaysVisible;
      _configuration.Save();
    }

    ImGui.TextDisabled(alwaysVisible
      ? "  Stays up during quest turn-ins — and during cutscenes and screenshots."
      : "  Hides with the rest of the interface, as the game intends.");

    ImGui.Spacing();

    // Offered here as well as in the game window's settings, like the line above:
    // the eye belongs to neither window, so either should be able to turn it off.
    bool turnInEye = _configuration.TurnInFoodEye;
    if (ImGui.Checkbox("Show an eye on the quest turn-in window that opens /tm food", ref turnInEye))
    {
      _configuration.TurnInFoodEye = turnInEye;
      _configuration.Save();
    }

    ImGui.TextDisabled("  Shown only when a reward is food or an option is gear. Takes effect at the next turn-in.");

    ImGui.Spacing();

    if (ImGui.Button("Open the game window")) _nativeUi.Toggle();
    ImGui.SameLine();
    ImGui.TextDisabled("Opens at this window's current size.");
  }

  private const string RepoUrl = "https://github.com/LegendsOfTheGame/TimeMemoriaV3";
  private const string IssuesUrl = RepoUrl + "/issues";
  private const string KofiUrl = "https://ko-fi.com/legendsofthegame";

  /// <summary>
  /// Where the ledger export is meant to be pasted. Both windows read this one
  /// constant. It is on our own domain, so a later move of the app is a
  /// redirect on legendmemoria.org, not a plugin update: every shipped build
  /// keeps this address for ever. The github.io copy still works today, but
  /// its localStorage is separate, so new users should start here.
  /// </summary>
  internal const string LedgerUrl = "https://legendmemoria.org/lunar/";

  /// <summary>
  /// The things people ask about. Everything here is behaviour that is either
  /// deliberate and looks like a bug, or a control that is not where you would
  /// first look for it.
  /// </summary>
  private void DrawHelpTab()
  {
    using ImRaii.ChildDisposable child = ImRaii.Child("##helpTab", ImGuiHelpers.ScaledVector2(0), true);
    if (!child.Success) return;

    DrawHelpEntry("Why is a whole expansion greyed out?",
      "You have not reached this expansion yet. The plugin hides its name and quest count. Go to Settings > Story Visibility > Spoiler Mode to show them.",
      "Free Trial Mode is different. You cannot turn off this limit. A Free Trial account has no hidden data to show.");

    DrawHelpEntry("Why does a quest say \"Pre-Plugin\" instead of a date?",
      "You completed this quest before you installed the plugin. The plugin has no record of the date. The plugin records the date for every quest you complete after that.");

    DrawHelpEntry("Why is my playtime blank or out of date?",
      "The game shows your total playtime only in the reply to the /playtime command. The plugin does not run this command for you. Type /playtime yourself. The plugin then reads the reply and stores the figure. The timestamp beside the figure shows when the plugin last read it, not the current time.");

    DrawHelpEntry("Why is session pacing empty?",
      "Session pacing counts quests you complete after you log in. Complete one quest this session. Then the plugin can calculate an average.");

    DrawHelpEntry("Where do the percentages come from?",
      "The plugin removes quests your character cannot take from the total. Examples: quests for a starting city you did not pick, quests for a class route you did not pick, and quests for a Grand Company you did not join. Because of this, two characters can correctly show different totals.",
      "Settings also lets you remove Other Quests and Levequests from the total.");

    DrawHelpEntry("Why do collectables say \"see I Collected That\"?",
      "The game does not keep a running count. The count exists only inside an achievement record. The game client downloads an achievement record only when you view that achievement. You can view that achievement in the Achievements window. You can also press \"Read achievement counts\" or \"Read counts, copy everything\" on the Progression tab. The plugin then asks the game server for 19 counts: gathered collectables, crafted collectables, duties, and the 16 A and S rank hunt groups. These two buttons send the only requests that the plugin sends to the game server, and only when you press one. The other copy buttons and the chat commands do not send requests.",
      "A number with a plus sign is a minimum value, not your exact count. This happens on a tier you already completed: the plugin shows that tier's requirement instead of your real total. To see your exact count, press \"Read achievement counts\", or open a later tier that you have not completed.");

    DrawHelpEntry("The Wiki button beside the quest search",
      "This button sends your search text to the FFXIV wiki's search function. If the text matches a page title exactly, the wiki opens that page directly.",
      "This also works for shorthand terms such as A8S, TEA, and DRS. These terms are not quest names, so the quest search cannot find them. The wiki redirects each term to its correct page.",
      "If the search box is empty, the button opens the wiki's Main Scenario index. This index lists the main story in order.");

    DrawHelpEntry("Why does Overview show a smaller total than the Quests tree?",
      "The Overview tab applies your exclusion settings. The Overview tab shows an excluded category in grey and removes it from the total. The Quests tree does not apply exclusion settings. You use the Quests tree to open a quest. An excluded category stays visible in the tree, so you can still reach its quests.");

    DrawHelpEntry("An event is running in game but not listed. Or the reverse.",
      "The Active Events list reads data from the game client. An event appears in the list as soon as the game turns it on, even before a news article announces it. The plugin gets event end dates from a public news file on GitHub, which a script builds from the Lodestone news that lodestonenews.com collects. If the file does not report an event, the event stays in the list without an end date.");

    DrawHelpEntry("What does the Quests tab do that is not obvious?",
      "Drag the divider between the two panes to resize them. Click a quest to open its map marker. The search feature covers every expansion at once, including expansions the tree is hiding.");

    DrawHelpEntry("Where does my exported data go?",
      "Exported data goes to your clipboard only. The plugin sends it nowhere else. The plugin makes one network request: it downloads that public news file from GitHub. The request sends no character or account data.",
      "The Progression tab has a \"Copy for Adventurer's Ledger\" button. This button copies data for the Adventurer's Ledger, a separate web tracker for routines and Ocean Fishing windows. Paste this data into the Ledger. The Ledger stores what you paste only in your browser. A button beside the export opens the Ledger.");

    ImGui.Spacing();
    ImGui.TextColored(HeaderColour, "Commands");
    ImGui.Separator();
    ImGui.Spacing();
    ImGui.TextDisabled("  /timememoria    the window chosen in Settings  (/tm for short)");
    ImGui.TextDisabled("  /tm classic     this window, whichever is chosen");
    ImGui.TextDisabled("  /tm native      the game-styled window, whichever is chosen");
    ImGui.TextDisabled("  /tmmini         playtime, pacing and jobs, in a small window");
    ImGui.TextDisabled("  /tmwiki         your accepted quests, linked to the wiki");
    ImGui.TextDisabled("  /tm food        the best meal you hold for each role");
    ImGui.TextDisabled("  /tm reset      rebuild the quest tree");
    ImGui.Spacing();
    ImGui.Indent();
    DrawWrappedDisabled("The plugin registers these commands. The plugin never sends a command itself.");
    ImGui.Unindent();

    ImGui.Spacing();
    ImGui.Spacing();
    ImGui.TextColored(HeaderColour, "What this plugin will never do");
    ImGui.Separator();
    ImGui.Spacing();
    ImGui.TextDisabled("  No damage meters, combat logs or duty results.");
    ImGui.TextDisabled("  No automation, and no commands issued on your behalf.");
    ImGui.TextDisabled("  No toasts or overlays interrupting your play.");
    ImGui.TextDisabled("  No reading of other characters' data.");
    ImGui.Spacing();
    ImGui.Indent();
    DrawWrappedDisabled("This plugin only tracks quest progress. This plugin does not rank your performance. The maintainer declines any feature request that needs an action listed above.");
    ImGui.Spacing();
    DrawWrappedDisabled("One button sits in a game window. When a quest reward is food, or when a reward option is gear, the quest turn-in window shows an eye beside \"Reward\". Click the eye to open /tm food. For gear, that window shows how each option changes the bonuses that your current class uses. The option with the largest total gain is marked \"Most improved\". The eye opens nothing by itself, and it changes nothing in the game window. You can turn it off in Settings.");
    ImGui.Unindent();

    ImGui.Spacing();
    ImGui.Spacing();
    ImGui.TextColored(HeaderColour, "Something wrong, or missing?");
    ImGui.Separator();
    ImGui.Spacing();
    ImGui.Indent();
    DrawWrappedDisabled("Report miscounts and missing quests. Quest data changes with every game patch. The maintainer cannot test all of it by hand.");
    ImGui.Spacing();
    DrawWrappedDisabled("You must have a GitHub account to open an issue.");
    ImGui.Unindent();
    ImGui.Spacing();

    if (ImGui.Button("Open the issue tracker")) Dalamud.Utility.Util.OpenLink(IssuesUrl);
    DrawUrlTooltip(IssuesUrl);
  }

  /// <summary>
  /// Each paragraph is one full string, wrapped to the window's current
  /// width rather than pre-broken into fixed-width lines, so resizing the
  /// window reflows the text instead of clipping or leaving it ragged.
  /// </summary>
  private static void DrawHelpEntry(string question, params string[] paragraphs)
  {
    ImGui.TextColored(HeaderColour, question);
    ImGui.Indent();
    using (ImRaii.PushColor(ImGuiCol.Text, ImGui.GetStyle().Colors[(int)ImGuiCol.TextDisabled]))
      foreach (string paragraph in paragraphs)
      {
        ImGui.TextWrapped(paragraph);
        ImGui.Spacing();
      }
    ImGui.Unindent();
    ImGui.Spacing();
  }

  /// <summary>A single disabled-colour paragraph, wrapped to the window's current width.</summary>
  private static void DrawWrappedDisabled(string text)
  {
    using (ImRaii.PushColor(ImGuiCol.Text, ImGui.GetStyle().Colors[(int)ImGuiCol.TextDisabled]))
      ImGui.TextWrapped(text);
  }

  /// <summary>
  /// This plugin is other people's work with a different front end on it. The
  /// data layer, the festival names and the patch numbers each came from
  /// somewhere, and none of it was owed.
  /// </summary>
  private void DrawCreditsTab()
  {
    using ImRaii.ChildDisposable child = ImRaii.Child("##creditsTab", ImGuiHelpers.ScaledVector2(0), true);
    if (!child.Success) return;

    ImGui.TextColored(HeaderColour, "Built on");
    ImGui.Separator();
    ImGui.Spacing();

    DrawCredit("isaiahcat", "QuestTracker, the plugin this one descends from.",
      "https://github.com/isaiahcat/QuestTracker");
    DrawCredit("keifufu", "Rebuilt QuestTracker's quest data from the game's own",
      "https://github.com/keifufu/QuestTracker", "journal tables. That work is this plugin's data layer.");
    DrawCredit("maxiin", "Kept QuestTracker current through Dawntrail.",
      "https://github.com/maxiin/QuestTracker");

    ImGui.Spacing();
    ImGui.TextColored(HeaderColour, "Data that the game does not provide");
    ImGui.Separator();
    ImGui.Spacing();

    DrawCredit("Critical-Impact", "LuminaSupplemental, whose crowd-sourced festival",
      "https://github.com/Critical-Impact/LuminaSupplemental", "list names the events the game leaves blank. GPL-3.0.");
    DrawCredit("Garland Tools", "Which patch introduced which quest — nowhere in the",
      "https://garlandtools.org", "game files, and derived here from XIVAPI dumps.");
    DrawCredit("skyborn-industries", "lodestonenews.com, which the news feed reads for",
      "https://lodestonenews.com", "maintenance windows and event dates.");

    ImGui.Spacing();
    ImGui.TextColored(HeaderColour, "Framework");
    ImGui.Separator();
    ImGui.Spacing();

    DrawCredit("goatcorp", "Dalamud.",
      "https://github.com/goatcorp/Dalamud");
    // A separate project Dalamud depends on, not goatcorp's (KazWolfe, 27 Oct 2026).
    DrawCredit("aers", "FFXIVClientStructs, how the plugin reads the game's memory.",
      "https://github.com/aers/FFXIVClientStructs");
    DrawCredit("MidoriKami", "KamiToolKit, for native game windows.",
      "https://github.com/MidoriKami/KamiToolKit");

    ImGui.Spacing();
    ImGui.TextColored(HeaderColour, "This plugin");
    ImGui.Separator();
    ImGui.Spacing();

    ImGui.TextDisabled("  Licensed AGPL-3.0. The source, including the data files, is");
    ImGui.TextDisabled("  public — nothing needed to rebuild it is held back.");
    ImGui.Spacing();

    if (ImGui.Button("Open the repository")) Dalamud.Utility.Util.OpenLink(RepoUrl);
    DrawUrlTooltip(RepoUrl);

    // Sits under the repository button, not in a banner: it is offered, never
    // asked for, and nothing in the plugin changes for people who do not use it.
    ImGui.Spacing();
    ImGui.TextDisabled("  Free, and staying free. Support is optional.");
    if (ImGui.Button("Support on Ko-fi")) Dalamud.Utility.Util.OpenLink(KofiUrl);
    DrawUrlTooltip(KofiUrl);

    ImGui.Spacing();
    ImGui.Spacing();
    ImGui.TextDisabled("  FINAL FANTASY XIV © SQUARE ENIX CO., LTD. This plugin is");
    ImGui.TextDisabled("  unaffiliated with and unendorsed by Square Enix.");
  }

  /// <summary>A clickable name, with what it is owed for underneath.</summary>
  private static void DrawCredit(string who, string what, string url, string? more = null)
  {
    ImGui.Text(who);
    if (ImGui.IsItemHovered())
    {
      ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
      ImGui.SetTooltip(url);
    }
    if (ImGui.IsItemClicked()) Dalamud.Utility.Util.OpenLink(url);

    ImGui.TextDisabled($"  {what}");
    if (more is not null) ImGui.TextDisabled($"  {more}");
    ImGui.Spacing();
  }

  /// <summary>
  /// A leve title's tooltip: its state in words, since the title colour alone
  /// says nothing to a reader who cannot tell the colours apart, then the
  /// required items. Ctrl+click copies those items in the "1x Item Name" lines
  /// Teamcraft and Allagan Tools import; the tooltip shows the exact text, so
  /// a copy needs no confirmation of its own.
  /// Call straight after drawing the title, while it is the last item.
  /// </summary>
  private static void DrawLeveTitleTooltip(Types.Quest quest, bool accepted, bool itemsHeld)
  {
    if (!quest.IsLeve || !ImGui.IsItemHovered()) return;

    List<string> lines = [];
    if (accepted) lines.Add("Accepted.");
    if (itemsHeld) lines.Add("Your bags or armoury chest hold the items for one turn-in.");

    string items = string.Join("\n", quest.RequiredItems);
    if (items.Length > 0)
    {
      if (lines.Count > 0) lines.Add("");
      lines.Add("Ctrl+click to copy for Teamcraft or Allagan Tools:");
      lines.Add(items);

      if (ImGui.GetIO().KeyCtrl && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
        ImGui.SetClipboardText(items);
    }

    if (lines.Count > 0) ImGui.SetTooltip(string.Join("\n", lines));
  }

  /// <summary>
  /// Who can take a leve, beside its title. The journal section names the
  /// leve's type, not its job. The turn-in count has its own column.
  /// </summary>
  private static void DrawLeveDetail(Types.Quest quest)
  {
    if (!quest.IsLeve || quest.Job is not { Length: > 0 }) return;

    ImGui.SameLine();
    ImGui.TextDisabled($"— {quest.Job}");
  }

  /// <summary>
  /// The patch a quest arrived in, which the game itself does not record — its
  /// tables know a quest is Endwalker, not that it is 6.3.
  /// </summary>
  private void DrawPatchCell(Types.Quest quest)
  {
    string? patch = _questPatch.GetPatch(quest.Ids);

    if (patch is null)
    {
      ImGui.TextDisabled("—");
      if (ImGui.IsItemHovered()) ImGui.SetTooltip("No patch recorded for this quest.");
      return;
    }

    ImGui.TextDisabled(patch);

    // A quest carrying several ids was reissued, and its ids disagree about the
    // patch. Worth explaining on the row rather than leaving the number looking
    // arbitrary to anyone who knows the quest has a later version.
    if (quest.Ids.Count > 1 && ImGui.IsItemHovered())
      ImGui.SetTooltip($"This quest has {quest.Ids.Count} ids from different patches.\n" +
                       "Showing the earliest — when the content first existed.");
  }

  /// <summary>Shows where a control leads before it is clicked.</summary>
  private static void DrawUrlTooltip(string url)
  {
    if (!ImGui.IsItemHovered()) return;
    ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
    ImGui.SetTooltip(url);
  }

  public void Reset()
  {
    ResetSelections(true);
  }

  private void ResetSelections(bool force = false)
  {
    if (force || _selectedCategory == null || _selectedCategory.Hide)
    {
      _selectedCategory = null;
      _selectedLabel = "";
    }
  }

  private string GetDisplayText(QuestData? questData)
  {
    if (questData == null) return "";
    string text = $"{questData.Title}";
    if (_configuration.ShowCount) text += $" {questData.NumComplete}/{questData.Total}";
    if (_configuration.ShowPercentage) text += $" {questData.NumComplete / questData.Total:P2}";
    return text;
  }

  private void OpenAreaMap(Types.Quest quest)
  {
    _questMap.OpenIssuerOnMap(quest);
  }

  /// <summary>Role colours, following the game's own tank/healer/DPS convention.</summary>
  private static readonly Dictionary<string, Vector4> RoleColours = new()
  {
    ["Tank"] = new(0.34f, 0.58f, 0.92f, 1.0f),
    ["Healer"] = new(0.35f, 0.78f, 0.47f, 1.0f),
    ["DPS"] = new(0.85f, 0.40f, 0.38f, 1.0f),
    ["Crafter"] = new(0.72f, 0.58f, 0.88f, 1.0f),
    ["Gatherer"] = new(0.88f, 0.72f, 0.38f, 1.0f)
  };

  private string _copyFeedback = "";
  private DateTime _copyShownAt = DateTime.MinValue;

  private void DrawProgressionTab()
  {
    using ImRaii.ChildDisposable child = ImRaii.Child("##progressionTab", ImGuiHelpers.ScaledVector2(0), true);
    if (!child.Success) return;

    List<ClassJobProgress> progress = _classJobProgress.GetProgress();
    List<ClassJobProgress> unlocked = [.. progress.Where((p) => p.IsUnlocked)];

    if (unlocked.Count == 0)
    {
      ImGui.TextDisabled("No character loaded.");
      return;
    }

    // The least progressed job in each role. Compared on level plus the fraction
    // through it -- the same figure the ledger encodes -- because two jobs at the
    // same level are not equally far along, and the one with less experience is
    // the one actually worth levelling.
    Dictionary<string, float> lowestByRole = unlocked
      .GroupBy((p) => p.Role)
      .ToDictionary((g) => g.Key, (g) => g.Min(Effective));

    ImGui.TextColored(HeaderColour, "Class & Job Progression");
    ImGui.SameLine();
    ImGui.TextDisabled($"({unlocked.Count} of {progress.Count} unlocked)");
    ImGui.Separator();
    ImGui.Spacing();

    DrawExportRow();

    ImGui.Spacing();

    using ImRaii.TableDisposable table = ImRaii.Table("##progressionTable", 4,
      ImGuiTableFlags.ScrollY | ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.RowBg,
      ImGui.GetContentRegionAvail());
    if (!table.Success) return;

    ImGui.TableSetupScrollFreeze(0, 1);
    ImGui.TableSetupColumn("Job", ImGuiTableColumnFlags.WidthFixed, 165f);
    ImGui.TableSetupColumn("Level", ImGuiTableColumnFlags.WidthFixed, 50f);
    ImGui.TableSetupColumn("Progress", ImGuiTableColumnFlags.WidthStretch);
    ImGui.TableSetupColumn("EXP", ImGuiTableColumnFlags.WidthFixed, 170f);
    ImGui.TableHeadersRow();

    foreach (ClassJobProgress job in unlocked)
    {
      bool isLowest = lowestByRole.TryGetValue(job.Role, out float lowest)
                      && Math.Abs(Effective(job) - lowest) < 0.0005f;

      ImGui.TableNextRow();

      ImGui.TableNextColumn();
      Vector4 colour = RoleColours.GetValueOrDefault(job.Role, new Vector4(1f, 1f, 1f, 1f));
      ImGui.TextColored(colour, isLowest ? $"▸ {job.Name}" : $"   {job.Name}");
      if (ImGui.IsItemHovered())
        ImGui.SetTooltip(isLowest ? $"{job.Role} — lowest of your {job.Role.ToLowerInvariant()}s" : job.Role);

      ImGui.TableNextColumn();
      ImGui.TextUnformatted(job.Level.ToString());

      ImGui.TableNextColumn();
      if (job.IsMaxLevel) ImGui.TextDisabled("Max level");
      else ImGui.ProgressBar(job.Fraction, new Vector2(-1f, 0f), string.Empty);

      ImGui.TableNextColumn();
      ImGui.TextDisabled(job.IsMaxLevel ? "—" : $"{job.Experience:N0} / {job.ExperienceToNext:N0}");
    }
  }

  /// <summary>Level plus progress through it, rounded the way the export rounds it.</summary>
  private static float Effective(ClassJobProgress job)
    => job.Level + (float)Math.Round(job.Fraction, 3, MidpointRounding.AwayFromZero);

  private void DrawExportRow()
  {
    if (ImGui.Button("Copy for Adventurer's Ledger"))
      CopyToClipboard(_ledgerExport.BuildLedgerJson, $"Copied in ledger format. {_achievements.CountsAge}");

    // Both in one paste, for when the Ledger should take everything at once.
    ImGui.SameLine();
    if (ImGui.Button("Copy everything"))
      CopyToClipboard(_ledgerExport.BuildFullJson, $"Copied progress and collections together. {_achievements.CountsAge}");

    // Copies only when the read ends, so the paste never holds older counts.
    ImGui.SameLine();
    using (ImRaii.Disabled(_achievements.RequestRunning))
      if (ImGui.Button("Read counts, copy everything"))
        _achievements.RequestCounts(() => CopyToClipboard(_ledgerExport.BuildFullJson,
          $"Copied progress and collections together. {_achievements.CountsAge}"));
    if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
      ImGui.SetTooltip("Reads the achievement counts (about 12 seconds), then copies everything to your clipboard.");

    // Fade the confirmation rather than leaving it on screen forever.
    if (_copyFeedback.Length > 0 && DateTime.UtcNow - _copyShownAt < TimeSpan.FromSeconds(4))
    {
      ImGui.SameLine();
      ImGui.TextDisabled(_copyFeedback);
    }

    ImGui.TextDisabled("Nothing is sent anywhere — the export stays on your clipboard.");
    ImGui.Spacing();

    // This and "Read counts, copy everything" are the only buttons that ask the
    // game server for something: the three running counts and the 16 A/S hunt
    // groups, for the Ledger.
    using (ImRaii.Disabled(_achievements.RequestRunning))
      if (ImGui.Button("Read achievement counts")) _achievements.RequestCounts();
    if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
      ImGui.SetTooltip("Asks the game for your gathered, crafted and duty counts, and for your count in each \"Mark of the ...\" achievement, one at a time (about 12 seconds).\nThe export then carries them for the Ledger.");
    ImGui.SameLine();
    ImGui.TextDisabled(_achievements.RequestStatus);
    ImGui.Spacing();

    // The ledger is where the second button's output is meant to go, so the
    // way there belongs beside it rather than buried in Help.
    if (ImGui.Button("Open Adventurer's Ledger")) Dalamud.Utility.Util.OpenLink(LedgerUrl);
    DrawUrlTooltip(LedgerUrl);

    ImGui.SameLine();
    ImGui.TextDisabled("Paste the ledger export there. It keeps everything in your browser.");

    ImGui.Spacing();
    ImGui.Separator();
    ImGui.Spacing();

    if (ImGui.Button("Open the at-a-glance window")) _nativeUi.ToggleCompanion();
    ImGui.SameLine();
    ImGui.TextDisabled("Playtime, pacing and the battle jobs furthest behind.");
  }


  private void CopyToClipboard(Func<string> build, string successMessage)
  {
    try
    {
      ImGui.SetClipboardText(build());
      _copyFeedback = successMessage;
    }
    catch (Exception ex)
    {
      _copyFeedback = $"Copy failed: {ex.Message}";
    }

    _copyShownAt = DateTime.UtcNow;
  }

  private void DrawNewsTab()
  {
    using ImRaii.ChildDisposable child = ImRaii.Child("##newsTab", ImGuiHelpers.ScaledVector2(0), true);
    if (!child.Success) return;

    _newsService.Poll();

    DrawCharacterSection();
    ImGui.Spacing();
    ImGui.Spacing();
    DrawPacingSection();
    ImGui.Spacing();
    ImGui.Spacing();

    NewsEvent? data = _newsService.Latest;
    if (data == null)
    {
      ImGui.TextDisabled(_newsService.IsLoading ? "Loading world state..." : "No world state available.");
      if (_newsService.FetchError != null)
      {
        ImGui.Spacing();
        ImGui.TextDisabled($"Last error: {_newsService.FetchError}");
      }
      return;
    }

    DrawMaintenanceSection(data);

    DrawEventsSection(data);
  }

  private static void DrawMaintenanceSection(NewsEvent data)
  {
    ImGui.TextColored(HeaderColour, "Maintenance");
    ImGui.Separator();
    ImGui.Spacing();

    MaintenanceStatus.Result status = MaintenanceStatus.Build(data);

    if (status.Current is null)
    {
      ImGui.TextDisabled("No upcoming maintenance.");
    }
    else
    {
      MaintenanceStatus.Current m = status.Current;

      // Three states, because the useful number differs in each: how long until
      // it starts, how long until servers return, or nothing once it is over.
      if (m.State == MaintenanceStatus.State.ServersDown)
        ImGui.TextColored(new Vector4(1.0f, 0.6f, 0.4f, 1.0f), $"[Servers down]  {m.Title}");
      else if (m.State == MaintenanceStatus.State.Upcoming)
        ImGui.Text($"[Upcoming]  {m.Title}");
      else
        ImGui.Text($"[Completed]  {m.Title}");

      if (m.Remaining is not null) ImGui.TextDisabled($"  {m.Remaining}");
      if (m.StartsAt is not null) ImGui.TextDisabled($"  {m.StartsAt}");
      if (m.EndsAt is not null) ImGui.TextDisabled($"  {m.EndsAt}");
      DrawLink(m.Url);
    }

    ImGui.Spacing();

    if (status.Last is not null)
    {
      ImGui.TextDisabled($"Last:  {status.Last.Title}");
      if (status.Last.Ended is not null) ImGui.TextDisabled($"  {status.Last.Ended}");
      DrawLink(status.Last.Url);
    }
  }

  /// <summary>
  /// Events from the feed, plus anything the client says is running that the
  /// feed does not carry. The feed only recognises events whose titles match a
  /// known list, so collaborations and one-offs fall through it; the client has
  /// no such blind spot, but also has no end dates.
  /// </summary>
  private void DrawEventsSection(NewsEvent data)
  {
    ImGui.TextColored(HeaderColour, "Active Events");
    if (data.LastUpdated > 0) ImGui.TextDisabled(TimeFormat.FeedUpdated(data.LastUpdated, _language.Current));
    ImGui.Separator();
    ImGui.Spacing();

    EventsSummary.Result summary = EventsSummary.Build(data, _festivals.GetActive());

    foreach (EventsSummary.Line line in summary.Lines)
    {
      ImGui.Text($"{(line.State == EventsSummary.State.Active ? "[Active]" : "[Upcoming]")}  {line.Title}");
      if (line.Timing is not null) ImGui.TextDisabled($"  {line.Timing}");
      DrawLink(line.Url);
      ImGui.Spacing();
    }

    if (summary.Lines.Count == 0) ImGui.TextDisabled("No active or upcoming events.");

    if (summary.Footer is not null)
    {
      ImGui.Spacing();
      ImGui.TextDisabled($"  {summary.Footer}");
      if (ImGui.IsItemHovered()) ImGui.SetTooltip(EventsSummary.Result.FooterTooltip);
    }
  }

  private static void DrawLink(string? url)
  {
    if (string.IsNullOrWhiteSpace(url)) return;

    ImGui.SameLine();
    ImGui.TextDisabled("[read]");
    if (ImGui.IsItemHovered())
    {
      ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
      ImGui.SetTooltip(url);
    }
    if (ImGui.IsItemClicked()) Dalamud.Utility.Util.OpenLink(url);
  }

  /// <summary>
  /// A locked expansion still occupies a row, so the shape of the story stays
  /// visible, but neither its name nor its counts give anything away.
  /// </summary>
  private static void DrawLockedExpansion(QuestData expansion, UnlockState state, float percentX)
  {
    using (ImRaii.ColorDisposable colour = ImRaii.PushColor(ImGuiCol.Text, ImGui.GetStyle().Colors[(int)ImGuiCol.TextDisabled]))
      ImGui.TreeNodeEx($"{expansion.Title}##locked_{expansion.Title}",
        ImGuiTreeNodeFlags.Leaf | ImGuiTreeNodeFlags.NoTreePushOnOpen | ImGuiTreeNodeFlags.SpanAvailWidth);

    if (ImGui.IsItemHovered())
    {
      ImGui.SetTooltip(state == UnlockState.FreeTrialLocked
        ? "Requires the full version of FINAL FANTASY XIV.\nFree Trial Mode is on in Settings."
        : "You have not reached this expansion yet.\nTurn on Spoiler Mode in Settings to browse it anyway.");
    }

    ImGui.SameLine(percentX);
    ImGui.TextDisabled(state == UnlockState.FreeTrialLocked ? "trial" : "—");
  }

  private void DrawSpoilerSettings()
  {
    ImGui.Spacing();
    ImGui.TextColored(HeaderColour, "Story Visibility");
    ImGui.Separator();
    ImGui.Spacing();

    bool spoilerMode = _configuration.SpoilerMode;
    if (ImGui.Checkbox("Spoiler Mode (show expansions you have not reached)", ref spoilerMode))
    {
      _configuration.SpoilerMode = spoilerMode;
      _configuration.Save();
      ResetSelections(true);
    }

    ImGui.Spacing();

    // Not shown once the character has started Endwalker: a free trial account
    // cannot get there (Haven, 6 Dec 2026).
    if (_tocService.HasPassedFreeTrial) return;

    bool freeTrialMode = _configuration.FreeTrialMode;
    if (ImGui.Checkbox("Free Trial Mode (restrict to Shadowbringers and earlier)", ref freeTrialMode))
    {
      _configuration.FreeTrialMode = freeTrialMode;
      _configuration.Save();
      ResetSelections(true);
    }

    ImGui.TextDisabled(_tocService.IsTrialAccount
      ? "  This account looks like a free trial account."
      : "  This account owns content beyond the free trial.");
    ImGui.TextDisabled("  Free Trial Mode cannot be overridden by Spoiler Mode.");
  }

  /// <summary>
  /// Who this character is, read straight from player state. The previous plugin
  /// worked some of this out by testing whether particular quest ids were
  /// complete, which broke on anything unusual.
  /// </summary>
  private unsafe void DrawCharacterSection()
  {
    ImGui.TextColored(HeaderColour, "Character Information");
    ImGui.Separator();
    ImGui.Spacing();

    if (!_playerState.IsLoaded)
    {
      ImGui.TextDisabled("  No character loaded.");
      return;
    }

    FFXIVClientStructs.FFXIV.Client.Game.UI.PlayerState* state =
      FFXIVClientStructs.FFXIV.Client.Game.UI.PlayerState.Instance();

    // PlayerState documents Sex as 0 = male, 1 = female.
    bool feminine = state is not null && state->Sex == 1;

    string race = Pick(_playerState.Race.ValueNullable?.Masculine.ToString(),
                       _playerState.Race.ValueNullable?.Feminine.ToString(), feminine);
    string tribe = Pick(_playerState.Tribe.ValueNullable?.Masculine.ToString(),
                        _playerState.Tribe.ValueNullable?.Feminine.ToString(), feminine);

    DrawLabelled("Race:", race.Length > 0 && tribe.Length > 0 ? $"{race} — {tribe}" : Name(race));
    DrawLabelled("Guardian:", Name(_playerState.GuardianDeity.ValueNullable?.Name.ToString()));
    DrawLabelled("Nameday:", Nameday(_playerState.BirthMonth, _playerState.BirthDay));

    ImGui.Spacing();

    DrawLabelled("Starting City:", Name(_playerState.StartTown.ValueNullable?.Name.ToString()));
    DrawLabelled("Starting Class:", Name(_playerState.FirstClass.ValueNullable?.Name.ToString()));

    string company = Name(_playerState.GrandCompany.ValueNullable?.Name.ToString(), "None");
    if (state is not null && _playerState.GrandCompany.RowId != 0)
    {
      byte rank = _playerState.GetGrandCompanyRank(_playerState.GrandCompany.ValueNullable!.Value);
      if (rank > 0) company += $"  (rank {rank})";
    }
    DrawLabelled("Grand Company:", company);

    // Two flags worth keeping: one marks a 1.0 veteran, the other a returning
    // player's mentor. Neither exists anywhere else in the plugin.
    List<string> marks = [];
    if (state is not null && state->IsLegacy) marks.Add("Legacy");
    if (state is not null && state->IsWarriorOfLight) marks.Add("Warrior of Light");
    if (marks.Count > 0) DrawLabelled("Standing:", string.Join(", ", marks));

    ImGui.Spacing();
    ImGui.TextColored(HeaderColour, "Social");
    ImGui.Separator();
    ImGui.Spacing();

    DrawLabelled("Commendations:", _playerState.PlayerCommendations.ToString());
    DrawLabelled("Delivery Moogle:", $"carrier level {_playerState.DeliveryLevel}");

    List<string> standing = [];
    if (_playerState.IsBattleMentor) standing.Add("Battle Mentor");
    if (_playerState.IsTradeMentor) standing.Add("Trade Mentor");
    if (_playerState.IsMentor && standing.Count == 0) standing.Add("Mentor");
    if (_playerState.IsNovice) standing.Add("Novice");
    if (_playerState.IsReturner) standing.Add("Returner");

    DrawLabelled("Status:", standing.Count > 0 ? string.Join(", ", standing) : "—");

    ImGui.Spacing();
    DrawPlaytimeLine();
  }

  /// <summary>
  /// Total playtime with the moment it was captured, in local time. The game
  /// only reveals this through the /playtime response, so the figure is exactly
  /// as old as the last time the player ran it -- which makes the timestamp part
  /// of the reading rather than decoration.
  /// </summary>
  private void DrawPlaytimeLine()
  {
    PlaytimeRecord? record = _playtime.Current;

    if (record is null || record.LifetimePlaytime <= TimeSpan.Zero)
    {
      DrawLabelled("Playtime:", "—");
      ImGui.TextDisabled("    Run /playtime once to record it.");
      return;
    }

    TimeSpan total = record.LifetimePlaytime;
    DrawLabelled("Playtime:", $"{(int)total.TotalDays}d {total.Hours}h {total.Minutes}m");

    if (!record.LifetimePlaytimeUpdatedUtc.HasValue)
    {
      ImGui.TextDisabled("    Recorded before this version; age unknown.");
      return;
    }

    DateTime recorded = record.LifetimePlaytimeUpdatedUtc.Value.ToLocalTime();
    ImGui.TextDisabled($"    as of {recorded:MMM d, yyyy, h:mm tt} ({Ago(DateTime.UtcNow - record.LifetimePlaytimeUpdatedUtc.Value)})");
  }

  private static string Ago(TimeSpan span)
  {
    if (span < TimeSpan.Zero) return "just now";
    if (span.TotalMinutes < 1) return "just now";
    if (span.TotalHours < 1) return $"{(int)span.TotalMinutes}m ago";
    if (span.TotalDays < 1) return $"{(int)span.TotalHours}h ago";
    return $"{(int)span.TotalDays}d ago";
  }

  private static string Pick(string? masculine, string? feminine, bool useFeminine)
  {
    string chosen = useFeminine ? feminine ?? "" : masculine ?? "";
    if (chosen.Length == 0) chosen = masculine ?? feminine ?? "";
    return ClassJobProgressService.ToDisplayName(chosen);
  }

  /// <summary>
  /// Eorzean namedays alternate Astral and Umbral moons, so month 1 is the 1st
  /// Astral Moon, month 2 the 1st Umbral, and so on.
  /// </summary>
  private static string Nameday(byte month, byte day)
  {
    if (month is 0 or > 12 || day is 0 or > 31) return "—";

    string moon = month % 2 == 1 ? "Astral" : "Umbral";
    int index = (month + 1) / 2;
    return $"{Ordinal(day)} Sun of the {Ordinal(index)} {moon} Moon";
  }

  private static string Ordinal(int n)
  {
    string suffix = (n % 100) is >= 11 and <= 13
      ? "th"
      : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
    return $"{n}{suffix}";
  }

  /// <summary>
  /// Session pacing is a delta: quests finished since login over time played
  /// since login. Overall is the character's whole history. Both are
  /// observational -- no thresholds, no judgement.
  /// </summary>
  private void DrawPacingSection()
  {
    ImGui.TextColored(HeaderColour, "Quest Pacing");
    ImGui.Separator();
    ImGui.Spacing();

    double? session = _pacing.SessionMinutesPerQuest;
    DrawLabelled("Session pacing:", session.HasValue ? PacingService.Format(session.Value) : "—");

    if (_pacing.SessionQuests > 0)
      ImGui.TextDisabled($"    {_pacing.SessionQuests} quest{(_pacing.SessionQuests == 1 ? "" : "s")} this session");

    double? overall = _pacing.OverallMinutesPerQuest;
    DrawLabelled("Overall pacing:", overall.HasValue ? PacingService.Format(overall.Value) : "—");

    if (!_pacing.HasLifetimePlaytime)
      ImGui.TextDisabled("    Run /playtime once to enable overall pacing.");
    else
      ImGui.TextDisabled($"    across {_pacing.TotalComplete} completed quests");

    // Same figure as the Native window's "Main Scenario" row, so the two windows match.
    double? msq = _pacing.MsqMinutesPerQuest;
    DrawLabelled("Main Scenario:", msq.HasValue ? PacingService.Format(msq.Value) : "—");

    ImGui.Spacing();
    ImGui.Spacing();
    DrawStoryEstimates();
  }

  /// <summary>
  /// How much Main Scenario is left, and what that has historically cost in
  /// hours. Descriptive only -- it reports the rate this character has actually
  /// managed, and makes no claim about how fast anyone ought to be.
  ///
  /// The arithmetic moved to <see cref="StoryEstimate"/> so the Native window can
  /// show the same figures; this method is now only the drawing of them. The two
  /// spaces in front of every string are this window's indentation, which is why
  /// the helper returns text without them.
  /// </summary>
  private void DrawStoryEstimates()
  {
    ImGui.TextColored(HeaderColour, "Story Remaining");
    ImGui.Separator();
    ImGui.Spacing();

    StoryEstimate.Result story = StoryEstimate.Build(_dataService.MsqProgress, _pacing.MsqMinutesPerQuest);

    if (story.Complete)
    {
      ImGui.TextDisabled("  Every Main Scenario quest is complete.");
      return;
    }

    if (story.Gate is { } gate) ImGui.TextDisabled($"  {gate}");

    ImGui.Spacing();

    foreach (StoryEstimate.Line line in story.Lines)
    {
      ImGui.TextDisabled($"  {line.Name}");
      ImGui.SameLine(170.0f);
      ImGui.Text(line.Left);
      ImGui.SameLine(250.0f);
      ImGui.TextDisabled(line.Estimate);
    }

    ImGui.Spacing();

    if (story.Total is { } total)
    {
      ImGui.TextDisabled($"  {total}");
      ImGui.TextDisabled($"  {story.TotalTail}");
    }
    else
    {
      ImGui.TextDisabled("  Run /playtime once to enable estimates.");
    }
  }

  /// <summary>
  /// Sheet names arrive lowercase ("marauder") while the game presents them
  /// capitalised, so they are re-cased for display.
  /// </summary>
  private static string Name(string? raw, string fallback = "Unknown")
    => string.IsNullOrWhiteSpace(raw) ? fallback : ClassJobProgressService.ToDisplayName(raw);

  private static void DrawLabelled(string label, string value)
  {
    ImGui.TextDisabled($"  {label}");
    ImGui.SameLine(150.0f);
    ImGui.Text(value);
  }

  /// <summary>
  /// Drops any addition still SeasonalAvailability.NotYetAvailable -- shipped
  /// by a patch but gated behind an event that has never run. Once that event
  /// starts, the quest is Available and reappears here on its own; nothing
  /// needs to notice the transition.
  /// </summary>
  private List<NewQuest> FilterAvailable(IReadOnlyList<NewQuest> additions)
  {
    HashSet<uint> activeNow = [.. _festivals.GetActive().Select((f) => f.Id)];

    return [.. additions.Where((q) =>
      DataService.ClassifySeasonalAvailability(q.FestivalId, activeNow.Contains(q.FestivalId), _festivals.WasEverActive(q.FestivalId))
        != SeasonalAvailability.NotYetAvailable)];
  }

  /// <summary>
  /// Quests that have appeared since the plugin first looked. Nothing in the
  /// game files says which patch a quest belongs to, so the only way to know
  /// something is new is to have seen what came before.
  /// </summary>
  private void DrawWhatsNewTab()
  {
    using ImRaii.ChildDisposable child = ImRaii.Child("##whatsNewTab", ImGuiHelpers.ScaledVector2(0), true);
    if (!child.Success) return;

    ImGui.TextColored(HeaderColour, "New Quests");
    ImGui.Separator();
    ImGui.Spacing();

    List<NewQuest> additions = FilterAvailable(_snapshot.Additions);

    if (additions.Count == 0)
    {
      ImGui.TextDisabled("  Nothing new since this plugin started watching.");
      ImGui.Spacing();
      ImGui.TextDisabled($"  Baseline: {_snapshot.KnownQuests} quests, taken {_snapshot.BaselineDate}");
      ImGui.TextDisabled($"  Game build: {_snapshot.GameVersion}");
      ImGui.Spacing();
      ImGui.TextDisabled("  Anything a patch adds from here will be listed, with the");
      ImGui.TextDisabled("  build it arrived in and whether you have done it.");
      return;
    }

    ImGui.TextDisabled($"  {additions.Count} quest{(additions.Count == 1 ? "" : "s")} added since {_snapshot.BaselineDate}");
    ImGui.Spacing();

    // Seasonal quests not yet available are filtered out above by
    // SeasonalAvailability -- see FilterAvailable. This covers what that gate
    // cannot see: a non-seasonal quest, with no Festival id to detect it by,
    // that still shipped before it was actually playable.
    ImGui.TextDisabled("  A quest with no seasonal tag can still ship before it's actually playable — not detectable yet.");
    ImGui.Spacing();

    using ImRaii.TableDisposable table = ImRaii.Table("##whatsNewTable", 6,
      ImGuiTableFlags.ScrollY | ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.RowBg,
      ImGui.GetContentRegionAvail());
    if (!table.Success) return;

    ImGui.TableSetupScrollFreeze(0, 1);
    ImGui.TableSetupColumn("##check", ImGuiTableColumnFlags.WidthFixed, 22f);
    ImGui.TableSetupColumn("##level", ImGuiTableColumnFlags.WidthFixed, 36f);
    ImGui.TableSetupColumn("Title", ImGuiTableColumnFlags.WidthStretch);
    ImGui.TableSetupColumn("Patch", ImGuiTableColumnFlags.WidthFixed, 46f);
    ImGui.TableSetupColumn("Where", ImGuiTableColumnFlags.WidthFixed, 200f);
    ImGui.TableSetupColumn("Seen", ImGuiTableColumnFlags.WidthFixed, 90f);
    ImGui.TableHeadersRow();

    foreach (NewQuest quest in additions)
    {
      bool complete = QuestManager.IsQuestComplete(quest.Id);

      ImGui.TableNextRow();
      ImGui.TableNextColumn();
      if (complete)
      {
        using (ImRaii.FontDisposable font = ImRaii.PushFont(UiBuilder.IconFont))
          ImGui.TextUnformatted(FontAwesomeIcon.Check.ToIconString());
      }

      ImGui.TableNextColumn();
      ImGui.TextDisabled(quest.Level.ToString());

      ImGui.TableNextColumn();
      if (complete) ImGui.TextDisabled($"{quest.Title} [{quest.Id}]");
      else ImGui.Text($"{quest.Title} [{quest.Id}]");

      // A quest new to this plugin is not necessarily new to the game -- it may
      // simply be one the patch map already knew about. The two columns
      // together say which: an old patch beside a recent "Seen" date means the
      // plugin only just noticed it.
      ImGui.TableNextColumn();
      string? patch = _questPatch.GetPatch([quest.Id]);
      ImGui.TextDisabled(patch ?? "—");
      if (patch is null && ImGui.IsItemHovered())
        ImGui.SetTooltip("No patch recorded yet — likely newer than the patch map.");

      ImGui.TableNextColumn();
      ImGui.TextDisabled($"{quest.Expansion} › {quest.Section}");

      ImGui.TableNextColumn();
      ImGui.TextDisabled(quest.SeenOn);
      if (ImGui.IsItemHovered()) ImGui.SetTooltip($"Game build {quest.GameVersion}");
    }
  }
}
