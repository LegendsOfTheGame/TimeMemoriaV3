using FFXIVClientStructs.FFXIV.Component.GUI;
using TimeMemoria.Features;

namespace TimeMemoria.Windows.Native;

/// <summary>
/// The feature setup wizard (TMv4 P18, Haven, 6 December 2026). The player
/// turns the optional features on or off: /hunt, /bmap, /tmwiki and the
/// features that come later.
///
/// Built like the Allagan Tools configuration wizard: the pages in a list on
/// the left, one page per feature on the right, and Back, Next and Close
/// buttons.
///
/// It opens only when the player asks: "/tm setup", or the button in
/// Settings. It never opens by itself. Haven, 6 Dec 2026: "we shouldn't have
/// windows pop up" (Prime Directive: no pop-ups). Every switch here is also in Settings:
/// both write the same EnabledFeatures value through <see cref="IFeatureService"/>.
/// </summary>
public unsafe class FeatureWizardAddon : NativeAddon
{
  public required IFeatureService Features { get; init; }
  public required Configuration Config { get; init; }

  /// <summary>The page to open on, or null for the first page. Set before Open.</summary>
  public string? StartPage { get; set; }

  private const string WelcomePage = "Welcome";
  private const string MainWindowPage = "Main window";
  private const string GameWindowsPage = "Game windows";
  private const string DonePage = "Done";
  private const float ListWidth = 200.0f;
  private const float ButtonWidth = 100.0f;
  private const float ButtonHeight = 28.0f;
  private const float Gap = 10.0f;

  private readonly List<string> _pages = [];
  private readonly Dictionary<string, Feature> _featureOf = [];

  private ListNode<string, StringListItemNode>? _list;
  private TextNode? _heading;
  private TextNode? _body;
  private TextNode? _commands;
  private CheckboxNode? _switch;

  /// <summary>The Main window page: one checkbox per group of the main window, one ticked at a time (Haven, 10 Dec 2026).</summary>
  private readonly List<(string Group, CheckboxNode Box)> _groupBoxes = [];

  /// <summary>
  /// The Game windows page: the buttons and the chat line that Tales of
  /// Milestones adds to game windows (Haven, 8 Dec 2026). Each reads and
  /// writes its Configuration value.
  /// </summary>
  private readonly List<(CheckboxNode Box, Func<bool> Get)> _gameBoxes = [];
  private TextButtonNode? _back;
  private TextButtonNode? _next;
  private string _page = WelcomePage;

  protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan)
  {
    base.OnSetup(addon, atkValueSpan);

    _pages.Clear();
    _featureOf.Clear();
    _pages.Add(WelcomePage);
    _pages.Add(MainWindowPage);
    _pages.Add(GameWindowsPage);
    foreach (Feature feature in Features.Features)
    {
      _pages.Add(feature.DisplayName);
      _featureOf[feature.DisplayName] = feature;
    }
    _pages.Add(DonePage);

    Vector2 start = ContentStartPosition;
    Vector2 size = ContentSize;
    float bottom = start.Y + size.Y - ButtonHeight;
    float rightX = start.X + ListWidth + Gap * 2;
    float rightWidth = size.X - ListWidth - Gap * 2;

    _list = new ListNode<string, StringListItemNode>
    {
      Position = start,
      Size = new Vector2(ListWidth, bottom - start.Y - Gap),
      IsVisible = true,
      ShowPlaceholderString = false,
      OnOptionSelected = (page) => ShowPage(page),
      Options = [.. _pages]
    };
    AddNode(_list);

    _heading = Text(new Vector2(rightX, start.Y), new Vector2(rightWidth, 28.0f),
      NativeTheme.HeadingFont, NativeTheme.HeadingFontSize + 2, AlignmentType.Left);

    _body = Text(new Vector2(rightX, start.Y + 40.0f), new Vector2(rightWidth, 160.0f),
      FontType.Axis, NativeTheme.BodyFontSize, AlignmentType.TopLeft);
    _body.TextFlags = TextFlags.WordWrap | TextFlags.MultiLine;

    _switch = new CheckboxNode
    {
      Position = new Vector2(rightX, start.Y + 210.0f),
      Size = new Vector2(rightWidth, 24.0f),
      IsVisible = false,
      OnChecked = (on) =>
      {
        if (_featureOf.TryGetValue(_page, out Feature? feature)) Features.SetEnabled(feature, on);
        ShowPage(_page);
      }
    };
    AddNode(_switch);

    // The Main window page: the groups in two columns, under its text.
    _groupBoxes.Clear();
    float columnWidth = rightWidth / 2.0f;
    int perColumn = (Configuration.MainWindowGroups.Length + 1) / 2;
    for (int i = 0; i < Configuration.MainWindowGroups.Length; i++)
    {
      string group = Configuration.MainWindowGroups[i];
      CheckboxNode box = new()
      {
        Position = new Vector2(rightX + (i / perColumn) * columnWidth, start.Y + 150.0f + (i % perColumn) * 28.0f),
        Size = new Vector2(columnWidth - Gap, 24.0f),
        String = group,
        IsVisible = false,
        OnChecked = (on) =>
        {
          // One group only. A click on the ticked box changes nothing: ShowPage ticks it again.
          if (on) Config.SetStartGroup(group);
          ShowPage(_page);
        }
      };
      AddNode(box);
      _groupBoxes.Add((group, box));
    }

    // The Game windows page: one switch per line, under its text.
    _gameBoxes.Clear();
    (string Label, Func<bool> Get, Action<bool> Set)[] gameSwitches =
    [
      ("Eye on the quest turn-in window (opens /tm food)",
        () => Config.TurnInFoodEye, (on) => Config.TurnInFoodEye = on),
      ("Eye on the Currency Exchange window (opens Held leves)",
        () => Config.ShopLeveEye, (on) => Config.ShopLeveEye = on),
      ("Chat line at the Currency Exchange window",
        () => Config.ShopLeveChatLine, (on) => Config.ShopLeveChatLine = on)
    ];
    for (int i = 0; i < gameSwitches.Length; i++)
    {
      (string label, Func<bool> get, Action<bool> set) = gameSwitches[i];
      CheckboxNode box = new()
      {
        Position = new Vector2(rightX, start.Y + 190.0f + i * 28.0f),
        Size = new Vector2(rightWidth, 24.0f),
        String = label,
        IsVisible = false,
        OnChecked = (on) => { set(on); Config.Save(); }
      };
      AddNode(box);
      _gameBoxes.Add((box, get));
    }

    _commands = Text(new Vector2(rightX, start.Y + 244.0f), new Vector2(rightWidth, 60.0f),
      FontType.Axis, NativeTheme.BodyFontSize, AlignmentType.TopLeft);
    _commands.TextFlags = TextFlags.WordWrap | TextFlags.MultiLine;
    _commands.TextColor = NativeTheme.Dimmed;

    float x = start.X + size.X - ButtonWidth;
    TextButtonNode close = Button(x, bottom, "Close", Finish);
    _next = Button(x -= ButtonWidth + Gap, bottom, "Next", () => Step(1));
    _back = Button(x - ButtonWidth - Gap, bottom, "Back", () => Step(-1));
    close.TextTooltip = "Close the wizard. Your choices are already saved.";

    ShowPage(StartPage is not null && _pages.Contains(StartPage) ? StartPage : WelcomePage);
    StartPage = null;
  }

  private TextNode Text(Vector2 position, Vector2 nodeSize, FontType font, uint fontSize, AlignmentType align)
  {
    TextNode node = new()
    {
      Position = position,
      Size = nodeSize,
      FontType = font,
      FontSize = fontSize,
      AlignmentType = align,
      TextColor = NativeTheme.Text,
      IsVisible = true
    };
    AddNode(node);
    return node;
  }

  private TextButtonNode Button(float x, float y, string label, System.Action onClick)
  {
    TextButtonNode button = new()
    {
      Position = new Vector2(x, y),
      Size = new Vector2(ButtonWidth, ButtonHeight),
      String = label,
      IsVisible = true,
      OnClick = onClick
    };
    AddNode(button);
    return button;
  }

  private void Step(int direction)
  {
    int index = _pages.IndexOf(_page) + direction;
    if (index >= _pages.Count)
    {
      Finish();
      return;
    }

    ShowPage(_pages[Math.Clamp(index, 0, _pages.Count - 1)]);
  }

  private void ShowPage(string page)
  {
    if (_heading is null || _body is null || _commands is null || _switch is null || _list is null) return;

    _page = page;

    // The list follows the Back and Next buttons as well as clicks.
    _list.SelectedOptions.Clear();
    _list.SelectedOptions.Add(page);
    _list.Update();

    _heading.String = page;

    bool mainWindow = page == MainWindowPage;
    foreach ((string group, CheckboxNode box) in _groupBoxes)
    {
      box.SetValueSilent(group == Config.StartGroup());
      box.IsVisible = mainWindow;
    }

    bool gameWindows = page == GameWindowsPage;
    foreach ((CheckboxNode box, Func<bool> get) in _gameBoxes)
    {
      box.SetValueSilent(get());
      box.IsVisible = gameWindows;
    }

    if (gameWindows)
    {
      _switch.IsVisible = false;
      _commands.String = "";
      _body.String = "Tales of Milestones can add a button to some game windows. Each button is an eye. "
        + "It shows only when it has something to show, and it opens the main window only when you click it.\n\n"
        + "At the Currency Exchange, it can also print one line in your own chat log: "
        + "what your held leves still need from that shop, and the cost. Nobody else sees the line.\n\n"
        + "Your choice is saved at once. You can also change it in Settings.";
    }
    else if (mainWindow)
    {
      _switch.IsVisible = false;
      _commands.String = "";
      _body.String = "Select the group that the main window (/tm) opens on. You can select one. "
        + "Its first row shows on the right. The other groups are closed. You can open them with their headers.\n\n"
        + "Your choice is saved at once. You can also change it in Settings.";
    }
    else if (_featureOf.TryGetValue(page, out Feature? feature))
    {
      _body.String = feature.Description;
      _switch.String = $"Turn on {feature.DisplayName}";
      _switch.SetValueSilent(feature.IsEnabled);
      _switch.IsVisible = true;

      List<string> commands = [.. feature.SlashCommands];
      if (feature.CommandArgument is { } argument) commands.Add($"/tm {argument}");
      _commands.String = commands.Count == 0 ? ""
        : $"Opens with {string.Join(" or ", commands)}. "
          + (feature.SlashCommands.Length > 0
            ? $"Typing {feature.SlashCommands[0]} also turns the feature on."
            : "");
    }
    else
    {
      _switch.IsVisible = false;
      _commands.String = "";
      _body.String = page == WelcomePage
        ? "This wizard sets up Tales of Milestones. First, select the group that the main window opens on. "
          + "Then turn on the optional features that you want. Each feature adds a window and a command.\n\n"
          + "Each step has a page in the list on the left. Select Next to go through them in order. "
          + "Your choices are saved at once.\n\n"
          + "You can change them later in Settings, or open this wizard again with /tm setup."
        : "Your choices are saved.\n\n"
          + "The features that are on show in the Specialities group of the main window. "
          + "To change a feature later, use Settings, or open this wizard again with /tm setup.";
    }

    _back!.IsEnabled = page != WelcomePage;
    _next!.String = page == DonePage ? "Finish" : "Next";
  }

  /// <summary>Close and Finish. The choices are already saved.</summary>
  private void Finish() => Close();

  protected override void OnFinalize(AtkUnitBase* addon)
  {
    _list = null;
    _heading = _body = _commands = null;
    _switch = null;
    _groupBoxes.Clear();
    _gameBoxes.Clear();
    _back = _next = null;
    base.OnFinalize(addon);
  }
}
