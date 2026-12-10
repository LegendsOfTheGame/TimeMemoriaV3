using FFXIVClientStructs.FFXIV.Component.GUI;

namespace TimeMemoria.Windows.Native;

/// <summary>
/// The settings: a view of the configuration rather than the owner of it.
///
/// That is why <see cref="Refresh"/> writes a control only when its value has
/// drifted from the configuration. Assigning every frame would fight a click
/// still being processed, and a change made elsewhere (the setup wizard) has
/// to show up here regardless.
/// </summary>
public class SettingsPanelNode : TabPanelNode
{
  private const float RowHeight = 28.0f;

  private static readonly string[] DisplayOptions = ["Show All", "Show Complete", "Show Incomplete"];

  public required Configuration Config { get; init; }

  /// <summary>Hides Free Trial Mode once the character has started Endwalker.</summary>
  public required ITocService Toc { get; init; }
  public required IDataService DataService { get; init; }

  /// <summary>For the Journal section. Assigned before Features in the initializer, and used only from Refresh and clicks.</summary>
  public required IQuestJournalService Journal { get; init; }

  /// <summary>
  /// The feature rows are built when this is assigned, not in the constructor:
  /// the object initializer sets it only after the constructor returns, and the
  /// rows need the list of features. The Ko-fi footer is added after them, so
  /// it stays last.
  /// </summary>
  public required IFeatureService Features
  {
    get => _features;
    init
    {
      _features = value;
      AddGroupRows();
      AddFeatureRows();
      AddJournalRows();
      AddFooter();
    }
  }

  private readonly IFeatureService _features = null!;
  /// <summary>Opens the feature setup wizard. Static, as the panel is built in two windows; NativeUiService sets it.</summary>
  public static System.Action? OpenWizard { get; set; }

  private readonly List<(Feature Feature, CheckboxNode Box, TextButtonNode Open)> _featureRows = [];

  private readonly ScrollingNode<StableVerticalListNode> _scroll;
  private readonly StringDropDownNode _display;
  private readonly StringDropDownNode _language;
  private readonly CheckboxNode _showCount;
  private readonly CheckboxNode _showPercentage;
  private readonly CheckboxNode _excludeOther;
  private readonly CheckboxNode _excludeLeves;
  private readonly CheckboxNode _showJobQuestsInOldest;
  private readonly CheckboxNode _showLevequestsInOldest;
  private readonly CheckboxNode _companionAlwaysVisible;
  private readonly CheckboxNode _turnInEye;
  private readonly CheckboxNode _shopEye;
  private readonly CheckboxNode _shopChat;
  private readonly CheckboxNode _nextSteps;
  private readonly List<(NextStepGoal Goal, CheckboxNode Box)> _nextStepGoals = [];
  private readonly CheckboxNode _spoiler;
  private readonly CheckboxNode _freeTrial;
  private TextButtonNode _kofi = null!;

  private const string KofiUrl = "https://ko-fi.com/legendsofthegame";

  public SettingsPanelNode()
  {
    // The callbacks below close over Config and DataService, which are `required`
    // and therefore not yet assigned at this point in construction — the object
    // initializer sets them only after this constructor returns. The compiler
    // correctly can't prove that, hence CS8602 on every reference. It is safe in
    // practice: KamiToolKit only invokes OnClick/OnOptionSelected in response to
    // user input, never synchronously during construction, so every callback
    // fires long after the required properties are set.
#pragma warning disable CS8602
    // The dropdown sits above the scroll, not inside it: the scroll clips its
    // content, and an open option list would be cut off at the scroll's edge.
    _display = new StringDropDownNode
    {
      Size = new Vector2(220.0f, RowHeight),
      IsVisible = true,
      MaxListOptions = DisplayOptions.Length,
      Options = [.. DisplayOptions],
      OnOptionSelected = (option) =>
      {
        Config.DisplayOption = Math.Max(0, Array.IndexOf(DisplayOptions, option));
        Config.Save();
        DataService.UpdateQuestData(true);
      }
    };

    _display.AttachNode(this);

    // Beside the display dropdown, above the scroll, for the same clipping reason.
    _language = new StringDropDownNode
    {
      Size = new Vector2(260.0f, RowHeight),
      IsVisible = true,
      MaxListOptions = LanguageService.Options.Length,
      Options = [.. LanguageService.Options.Select(o => o.Label)],
      OnOptionSelected = (option) =>
      {
        int index = Array.FindIndex(LanguageService.Options, o => o.Label == option);
        Config.Language = LanguageService.Options[Math.Max(0, index)].Code;
        Config.Save();
      }
    };

    _language.AttachNode(this);

    // The list outgrew the window once the Ko-fi button joined it. ContentNode
    // properties are set before Size, as ScrollingNode requires.
    _scroll = new ScrollingNode<StableVerticalListNode> { IsVisible = true, AutoHideScrollBar = true };
    _scroll.ContentNode.ItemSpacing = 6.0f;
    _scroll.ContentNode.FitContents = true;
    _scroll.AttachNode(this);

    _showCount = AddCheckbox("Show count", (value) => { Config.ShowCount = value; Config.Save(); });
    _showPercentage = AddCheckbox("Show percentage", (value) => { Config.ShowPercentage = value; Config.Save(); });

    _excludeOther = AddCheckbox("Exclude 'Other Quests' from Overall", (value) =>
    {
      Config.ExcludeOtherQuests = value;
      Config.Save();
      DataService.UpdateQuestData(true);
    });

    _excludeLeves = AddCheckbox("Exclude 'Levequests' from Overall", (value) =>
    {
      Config.ExcludeLevequests = value;
      Config.Save();
      DataService.UpdateQuestData(true);
    });

    // Forces a recount, like the two exclusions above: the shortlist is built
    // during the tree walk, so it does not change until the next one.
    _showJobQuestsInOldest = AddCheckbox("Show job quests in 'Oldest unfinished'", (value) =>
    {
      Config.ShowJobQuestsInOldest = value;
      Config.Save();
      DataService.UpdateQuestData(true);
    });

    _showLevequestsInOldest = AddCheckbox("Show levequests in 'Oldest unfinished'", (value) =>
    {
      Config.ShowLevequestsInOldest = value;
      Config.Save();
      DataService.UpdateQuestData(true);
    });

    _nextSteps = AddCheckbox("Show the Next Steps row", (value) => { Config.ShowNextSteps = value; Config.Save(); });
    _nextSteps.TextTooltip = "Takes effect the next time this window opens.";

    foreach ((NextStepGoal goal, string label) in new[]
    {
      (NextStepGoal.MainScenario, "main scenario"),
      (NextStepGoal.MentorTank, "Battle Mentor tank role quests"),
      (NextStepGoal.MentorHealer, "Battle Mentor healer role quests"),
      (NextStepGoal.Duty, "duties not cleared"),
      (NextStepGoal.Relic, "relic weapon stages"),
      (NextStepGoal.JobQuest, "job quests")
    })
      _nextStepGoals.Add((goal, AddCheckbox($"Next Steps: {label}", (value) =>
      {
        if (value) Config.HiddenNextSteps.Remove(goal);
        else Config.HiddenNextSteps.Add(goal);
        Config.Save();
      })));

    _companionAlwaysVisible = AddCheckbox("Keep /tmmini visible when the game hides the UI",
      (value) => { Config.CompanionAlwaysVisible = value; Config.Save(); });

    _turnInEye = AddCheckbox("Show an eye on the quest turn-in window that opens /tm food",
      (value) => { Config.TurnInFoodEye = value; Config.Save(); });
    _turnInEye.TextTooltip = "Shown only when a reward is food or an option is gear. Takes effect at the next turn-in.";

    _shopEye = AddCheckbox("Show an eye on the Currency Exchange window that opens Held leves",
      (value) => { Config.ShopLeveEye = value; Config.Save(); });
    _shopEye.TextTooltip = "Shown only when the shop sells an item that a held leve still needs. Takes effect when the shop opens next.";

    _shopChat = AddCheckbox("Print a chat line at the Currency Exchange with what held leves need",
      (value) => { Config.ShopLeveChatLine = value; Config.Save(); });
    _shopChat.TextTooltip = "One line in your own chat log, once each time the shop opens, only when the shop sells an item that a held leve still needs. Nobody else sees it.";

    _spoiler = AddCheckbox("Spoiler Mode (show expansions you have not reached)",
      (value) => { Config.SpoilerMode = value; Config.Save(); });

    _freeTrial = AddCheckbox("Free Trial Mode (restrict to Shadowbringers and earlier)",
      (value) => { Config.FreeTrialMode = value; Config.Save(); });

#pragma warning restore CS8602
  }

  /// <summary>The group that the window opens on: one checkbox per group, one ticked at a time. The setup wizard has the same checkboxes.</summary>
  private readonly List<(string Group, CheckboxNode Box)> _groupRows = [];

  private void AddGroupRows()
  {
    _scroll.ContentNode.AddNode(new TextNode
    {
      Size = new Vector2(360.0f, 22.0f),
      FontSize = 14,
      String = "/tm opens on this group (one only)",
      IsVisible = true
    });

    foreach (string group in Configuration.MainWindowGroups)
    {
      CheckboxNode box = AddCheckbox(group, (on) =>
      {
        // A click on the ticked box changes nothing: SyncGroupRows ticks it again.
        if (on) Config.SetStartGroup(group);
        SyncGroupRows();
      });
      box.TextTooltip = "The next time that /tm opens, this group is open in the left list and its first row shows on the right. The other groups are closed.";
      _groupRows.Add((group, box));
    }
  }

  private void SyncGroupRows()
  {
    string start = Config.StartGroup();
    foreach ((string group, CheckboxNode box) in _groupRows)
      if (box.IsChecked != (group == start)) box.SetValueSilent(group == start);
  }

  /// <summary>
  /// One checkbox per optional feature, with its description as the tooltip,
  /// and an Open button under it while the feature is on.
  /// </summary>
  private void AddFeatureRows()
  {
    _scroll.ContentNode.AddNode(new TextNode
    {
      Size = new Vector2(360.0f, 22.0f),
      FontSize = 14,
      String = "Features — optional, turn on the ones that you want",
      IsVisible = true
    });

    // The setup wizard has the same switches, one page each (TMv4 P18).
    _scroll.ContentNode.AddNode(new TextButtonNode
    {
      Size = new Vector2(220.0f, RowHeight),
      String = "Open the setup wizard",
      IsVisible = true,
      OnClick = () => OpenWizard?.Invoke()
    });

    foreach (Feature feature in _features.Features)
    {
      CheckboxNode box = AddCheckbox(feature.DisplayName, (value) => _features.SetEnabled(feature, value));
      box.TextTooltip = feature.Description;

      TextButtonNode open = new()
      {
        Size = new Vector2(220.0f, RowHeight),
        String = $"Open {feature.DisplayName}",
        OnClick = feature.Open
      };

      _scroll.ContentNode.AddNode(open);
      _scroll.ContentNode.SetHidden(open, !(feature.IsEnabled && feature.CommandArgument is not null));
      _featureRows.Add((feature, box, open));
    }
  }

  // ---- Journal re-baseline (parity with the Classic Settings tab) ----
  //
  // Same rule as MainWindow.DrawJournalSettings: pick a date after the current
  // Pre-Plugin date; every completion dated before it is re-marked Pre-Plugin,
  // nothing on or after it changes, and the journal is backed up first.
  // Native windows have no modal, so the confirm is a second click on the same
  // button within RebaselineArmTime.

  private static readonly TimeSpan RebaselineArmTime = TimeSpan.FromSeconds(5);

  private TextNode _journalStatus = null!;
  private TextInputNode _rebaselineInput = null!;
  private TextButtonNode _rebaselineButton = null!;
  private TextNode _rebaselineInfo = null!;
  private string _rebaselineDate = DateTime.Now.ToString("yyyy-MM-dd");
  private DateTime _rebaselineArmedUntil = DateTime.MinValue;

  private void AddJournalRows()
  {
    _scroll.ContentNode.AddNode(new TextNode
    {
      Size = new Vector2(360.0f, 22.0f),
      FontSize = 14,
      String = "Journal",
      IsVisible = true
    });

    _journalStatus = new TextNode
    {
      Size = new Vector2(600.0f, 36.0f),
      FontSize = 12,
      TextColor = NativeTheme.Text,
      TextFlags = TextFlags.WordWrap | TextFlags.MultiLine,
      String = "",
      IsVisible = true
    };
    _scroll.ContentNode.AddNode(_journalStatus);

    HorizontalListNode row = new() { Size = new Vector2(400.0f, RowHeight), ItemSpacing = 8.0f, IsVisible = true };

    // No TextTooltip on the input: a tooltip stops a TextInputNode receiving
    // clicks (kamitoolkit-node-pitfalls). The callback is set last.
    _rebaselineInput = new TextInputNode
    {
      Size = new Vector2(130.0f, RowHeight),
      // No MaxCharacters. With a limit, the game draws a "0/10" count over the
      // date, and ShowLimitText = false did not stop it (seen in game, 6 Dec
      // 2026). RebaselineTarget rejects any text that is not a YYYY-MM-DD date.
      ShowLimitText = false,
      PlaceholderString = "YYYY-MM-DD",
      String = _rebaselineDate,
      IsVisible = true,
      OnInputReceived = (text) => { _rebaselineDate = text.ToString().Trim(); _rebaselineArmedUntil = DateTime.MinValue; }
    };
    row.AddNode(_rebaselineInput);

    _rebaselineButton = new TextButtonNode
    {
      Size = new Vector2(200.0f, RowHeight),
      String = "Set Baseline",
      IsVisible = true,
      OnClick = OnRebaselineClick
    };
    row.AddNode(_rebaselineButton);
    _scroll.ContentNode.AddNode(row);

    _rebaselineInfo = new TextNode
    {
      Size = new Vector2(600.0f, 18.0f),
      FontSize = 11,
      TextColor = NativeTheme.Text,
      String = "",
      IsVisible = true
    };
    _scroll.ContentNode.AddNode(_rebaselineInfo);
  }

  /// <summary>The cutoff and how many records it moves, or null when the date cannot be used.</summary>
  private (DateOnly Cutoff, int Affected)? RebaselineTarget(string priorDate)
  {
    if (!DateOnly.TryParseExact(_rebaselineDate, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out DateOnly cutoff))
      return null;
    if (string.CompareOrdinal(cutoff.ToString("yyyy-MM-dd"), priorDate) <= 0) return null;

    int affected = Journal.CountBefore(cutoff);
    return affected > 0 ? (cutoff, affected) : null;
  }

  private void OnRebaselineClick()
  {
    if (Journal.PriorDate is not { } prior || RebaselineTarget(prior) is not { } target) return;

    if (DateTime.UtcNow > _rebaselineArmedUntil)
    {
      _rebaselineArmedUntil = DateTime.UtcNow + RebaselineArmTime;
      return;
    }

    _rebaselineArmedUntil = DateTime.MinValue;
    Journal.Rebaseline(target.Cutoff);
  }

  private void RefreshJournal()
  {
    string? prior = Journal.PriorDate;

    if (prior is null)
    {
      Set(_journalStatus, "No journal loaded yet.");
      Set(_rebaselineInfo, "");
      _rebaselineButton.IsEnabled = false;
      return;
    }

    Set(_journalStatus, $"Quests completed on {prior} or earlier are shown as Pre-Plugin. To correct wrong dates, enter a later date: " +
      "everything completed before it is re-marked Pre-Plugin, and nothing on or after it changes. The journal is backed up first.");

    (DateOnly Cutoff, int Affected)? target = RebaselineTarget(prior);
    bool armed = target is not null && DateTime.UtcNow <= _rebaselineArmedUntil;

    _rebaselineButton.IsEnabled = target is not null;
    Set(_rebaselineButton, armed ? $"Confirm: mark {target!.Value.Affected}" : "Set Baseline");

    bool validDate = DateOnly.TryParseExact(_rebaselineDate, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out _);
    Set(_rebaselineInfo,
      !validDate ? "Enter a date as YYYY-MM-DD."
      : target is null ? $"Must be after {prior}, with completions before it."
      : armed ? "Click again to confirm. This cannot be undone in the plugin; a backup file is written first."
      : $"{target.Value.Affected} record(s) dated before {_rebaselineDate} will be marked Pre-Plugin.");
  }

  /// <summary>Writes a node's text only when it changed: Refresh runs often.</summary>
  private static void Set(TextNode node, string text)
  {
    if (node.String.ToString() != text) node.String = text;
  }

  private static void Set(TextButtonNode node, string text)
  {
    if (node.String.ToString() != text) node.String = text;
  }

  private void AddFooter()
  {
    // Last in the list, below every real setting: it is offered, never asked
    // for, and opens the default browser only when clicked.
    _kofi = new TextButtonNode
    {
      Size = new Vector2(180.0f, RowHeight),
      String = "Support on Ko-fi",
      IsVisible = true,
      OnClick = () => Dalamud.Utility.Util.OpenLink(KofiUrl)
    };

    _scroll.ContentNode.AddNode(_kofi);
  }

  public override void Refresh()
  {
    Sync(_showCount, Config.ShowCount);
    Sync(_showPercentage, Config.ShowPercentage);
    Sync(_excludeOther, Config.ExcludeOtherQuests);
    Sync(_excludeLeves, Config.ExcludeLevequests);
    Sync(_showJobQuestsInOldest, Config.ShowJobQuestsInOldest);
    Sync(_showLevequestsInOldest, Config.ShowLevequestsInOldest);
    Sync(_companionAlwaysVisible, Config.CompanionAlwaysVisible);
    Sync(_turnInEye, Config.TurnInFoodEye);
    Sync(_shopEye, Config.ShopLeveEye);
    Sync(_shopChat, Config.ShopLeveChatLine);
    Sync(_nextSteps, Config.ShowNextSteps);
    foreach ((NextStepGoal goal, CheckboxNode box) in _nextStepGoals) Sync(box, !Config.HiddenNextSteps.Contains(goal));
    Sync(_spoiler, Config.SpoilerMode);
    Sync(_freeTrial, Config.FreeTrialMode);
    RefreshJournal();

    SyncGroupRows();

    // A feature switched on or off in either window shows or hides its Open
    // button here; the list then closes the gap and the scroll range follows.
    bool relayout = false;

    // Free Trial Mode is hidden once the character has started Endwalker: a
    // free trial account cannot get there (Haven, 6 Dec 2026).
    relayout |= _scroll.ContentNode.SetHidden(_freeTrial, Toc.HasPassedFreeTrial);

    foreach ((Feature feature, CheckboxNode box, TextButtonNode open) in _featureRows)
    {
      Sync(box, feature.IsEnabled);

      // Recorded in the list, not read back from the game's Visible flag:
      // see StableVerticalListNode.
      bool showOpen = feature.IsEnabled && feature.CommandArgument is not null;
      relayout |= _scroll.ContentNode.SetHidden(open, !showOpen);
    }

    if (relayout)
    {
      _scroll.ContentNode.UpdateLayout();
      _scroll.UpdateLayout();
    }

    string expected = DisplayOptions[Math.Clamp(Config.DisplayOption, 0, DisplayOptions.Length - 1)];
    if (_display.SelectedOption != expected) _display.SelectedOption = expected;

    int language = Math.Max(0, Array.FindIndex(LanguageService.Options, o => o.Code == Config.Language));
    string expectedLanguage = LanguageService.Options[language].Label;
    if (_language.SelectedOption != expectedLanguage) _language.SelectedOption = expectedLanguage;
  }

  protected override void OnSizeChanged()
  {
    base.OnSizeChanged();

    _display.Position = new Vector2(0.0f, 0.0f);
    _language.Position = new Vector2(_display.Width + 12.0f, 0.0f);

    float scrollY = RowHeight + 6.0f;
    _scroll.Size = new Vector2(Width, Height - scrollY);
    _scroll.Position = new Vector2(0.0f, scrollY);

    foreach (CheckboxNode box in
      new[] { _showCount, _showPercentage, _excludeOther, _excludeLeves, _showJobQuestsInOldest,
        _showLevequestsInOldest, _companionAlwaysVisible, _turnInEye, _shopEye, _shopChat, _nextSteps, _spoiler, _freeTrial })
      box.Size = new Vector2(Width - 24.0f, RowHeight);

    foreach ((_, CheckboxNode box, _) in _featureRows)
      box.Size = new Vector2(Width - 24.0f, RowHeight);

    foreach ((_, CheckboxNode box) in _nextStepGoals)
      box.Size = new Vector2(Width - 24.0f, RowHeight);

    foreach ((_, CheckboxNode box) in _groupRows)
      box.Size = new Vector2(Width - 24.0f, RowHeight);

    // Three lines: in the window's right pane the text wraps to three
    // lines, and two lines of height let it draw over the date box.
    _journalStatus.Size = new Vector2(Width - 24.0f, 54.0f);
    _rebaselineInfo.Size = new Vector2(Width - 24.0f, 18.0f);

    // The list first, then the scroll range. Without the list pass, rows kept
    // the places they had before the resize, and the Journal heading drew over
    // the Open button above it (seen in the TMv4 preview, 6 Dec 2026).
    _scroll.ContentNode.UpdateLayout();
    _scroll.UpdateLayout();
  }

  private static void Sync(CheckboxNode node, bool value)
  {
    if (node.IsChecked != value) node.IsChecked = value;
  }

  private CheckboxNode AddCheckbox(string label, Action<bool> onClick)
  {
    CheckboxNode node = new()
    {
      Size = new Vector2(360.0f, RowHeight),
      String = label,
      IsVisible = true,
      OnChecked = onClick
    };

    _scroll.ContentNode.AddNode(node);
    return node;
  }
}
