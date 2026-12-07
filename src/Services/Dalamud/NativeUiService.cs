using KamiToolKit;
using TimeMemoria.Windows.Native;

namespace TimeMemoria.Services;

public interface INativeUiService : IAsyncDisposable
{
  /// <summary>Builds the window. Must run after KamiToolKit is initialised.</summary>
  void Create();

  /// <summary>Shows or hides the native window.</summary>
  void Toggle();

  /// <summary>Opens the native window if it is closed. Never closes it.</summary>
  void Open();

  /// <summary>Opens the native window (if closed) to the Settings tab.</summary>
  void OpenSettings();

  /// <summary>Opens the native window (if closed) to the Bonuses tab.</summary>
  void OpenBonuses();

  /// <summary>Shows or hides the small at-a-glance window.</summary>
  void ToggleCompanion();

  /// <summary>Closes the full window and opens the at-a-glance one in its place.</summary>
  void SwapToCompanion();

  /// <summary>Closes the at-a-glance window and opens the full one in its place.</summary>
  void SwapToMain();

  /// <summary>Opens the window (if closed) to the Quests tab, showing every incomplete quest in one expansion.</summary>
  void ShowUnfinished(string title, List<Types.Quest> quests, string emptyMessage);

  /// <summary>False until <see cref="Create"/> has run.</summary>
  bool IsReady { get; }

  /// <summary>Opens the feature setup wizard (TMv4 P18), at a page when one is named.</summary>
  void OpenFeatureWizard(string? page = null);

#if DEBUG
  /// <summary>Debug builds only: the window of heading fonts, for choosing one by eye.</summary>
  void ToggleFontTest();

  /// <summary>Debug builds only: the TMv4 layout preview (/tm v4).</summary>
  void ToggleV4Preview();

  /// <summary>Debug builds only: /tm v4 at the Food row, as the turn-in eye opens it (/tm food4).</summary>
  void ShowV4Food();
#endif
}

/// <summary>
/// Owns the native game window.
///
/// Deliberately not a hosted service. The host disposes its services
/// synchronously, and a native addon cannot be torn down that way: closing one
/// plays an animation lasting several frames, so <c>Dispose</c> returns before
/// the addon is actually gone. Awaiting <c>DisposeAsync</c> is the only way to
/// be sure, and that has to happen off the main thread or the game deadlocks
/// waiting for frames that cannot advance.
///
/// So <see cref="Plugin"/> drives this class's lifetime by hand, in the order
/// KamiToolKit requires: the addon awaited first, then the library's own
/// cleanup, which conversely must be back on the main thread.
/// </summary>
public class NativeUiService(ILogger _logger, IClassJobProgressService _classJobProgress, IDataService _dataService,
  Configuration _configuration, IQuestPatchService _questPatch, IPlaytimeService _playtime, IPacingService _pacing,
  IQuestSnapshotService _snapshot, IFestivalService _festivals, INewsService _news, IPlayerState _playerState,
  ILedgerExportService _ledgerExport, IAchievementService _achievements, IAlliedSocietyService _societies,
  IFoodService _food, IQuestMapService _questMap, IFramework _framework, IFeatureService _features,
  ILanguageService _language, FoodWindow _foodWindow, IQuestJournalService _journal,
  IGearRewardService _gearRewards, IDalamudPluginInterface _pluginInterface, ITocService _toc,
  IActiveBonusService _bonuses, IRestedService _rested)
  : INativeUiService
{
  private MainAddon? _window;
  private CompanionAddon? _companion;
  private FeatureWizardAddon? _wizard;
  private TurnInFoodEye? _turnInEye;

#if DEBUG
  private FontTestAddon? _fontTest;

  public void ToggleFontTest()
  {
    _fontTest ??= new FontTestAddon
    {
      InternalName = "TimeMemoriaFontTest",
      Title = "Heading fonts",
      Size = new Vector2(560.0f, 430.0f)
    };

    _fontTest.Toggle();
  }

  private Tmv4PreviewAddon? _v4Preview;

  public void ToggleV4Preview() => V4Preview().Toggle();

  /// <summary>The turn-in eye in Debug builds: /tm v4 at the Food row, the native home of /tm food (TMv4 R2).</summary>
  public void ShowV4Food() => V4Preview().ShowFood();

  private Tmv4PreviewAddon V4Preview()
  {
    _v4Preview ??= new Tmv4PreviewAddon
    {
      InternalName = "TimeMemoriaV4Preview",
      // Subtitle set, or KamiToolKit adds its default — the plugin name, a second time.
      Title = "Tales of Milestones",
      Subtitle = "TMv4 preview",
      Size = new Vector2(1000.0f, 640.0f),
      DataService = _dataService,
      PatchService = _questPatch,
      MapService = _questMap,
      Achievements = _achievements,
      Playtime = _playtime,
      Pacing = _pacing,
      Festivals = _festivals,
      News = _news,
      Language = _language,
      Snapshot = _snapshot,
      PlayerState = _playerState,
      Logger = _logger,
      ProgressService = _classJobProgress,
      LedgerExport = _ledgerExport,
      Config = _configuration,
      Journal = _journal,
      Features = _features,
      Toc = _toc,
      Food = _food,
      GearRewards = _gearRewards,
      Bonuses = _bonuses,
      Rested = _rested,
      DataDirectory = Path.Combine(_pluginInterface.AssemblyLocation.Directory!.FullName, "data"),
      OnSwapRequested = () =>
      {
        _v4Preview?.Close();
        _companion?.Open();
      },
      Duties = DutyShorthands.Load(_logger,
        Path.Combine(_pluginInterface.AssemblyLocation.Directory!.FullName, "data"))
    };

    return _v4Preview;
  }
#endif

  public bool IsReady => _window is not null;

  public void Create()
  {
    if (_window is not null) return;

    _companion = new CompanionAddon
    {
      InternalName = "TimeMemoriaGlance",
      Title = "Tales of Milestones",
      Size = new Vector2(310.0f, 400.0f),
      ProgressService = _classJobProgress,
      Playtime = _playtime,
      Pacing = _pacing,
      Achievements = _achievements,
      Food = _food,
      DataService = _dataService,
      Societies = _societies,
      Config = _configuration,
      OnSwapRequested = SwapToMain
    };

    _window = new MainAddon
    {
      InternalName = "TimeMemoria",
      Title = "Tales of Milestones",
      Size = new Vector2(900.0f, 640.0f),
      DataService = _dataService,
      PatchService = _questPatch,
      MapService = _questMap,
      ProgressService = _classJobProgress,
      LedgerExport = _ledgerExport,
      Snapshot = _snapshot,
      Playtime = _playtime,
      Pacing = _pacing,
      Festivals = _festivals,
      News = _news,
      Language = _language,
      PlayerState = _playerState,
      Food = _food,
      Achievements = _achievements,
      Features = _features,
      Toc = _toc,
      Journal = _journal,
      Config = _configuration,
      Logger = _logger,
      OnSwapRequested = SwapToCompanion
    };

    // AddonController must be enabled on the main thread; Create may not be on it.
#if DEBUG
    _turnInEye = new TurnInFoodEye(_configuration, _food, _gearRewards, ShowV4Food);
#else
    _turnInEye = new TurnInFoodEye(_configuration, _food, _gearRewards, () =>
    {
      _foodWindow.IsOpen = true;
      _foodWindow.BringToFront();
    });
#endif
    _framework.RunOnFrameworkThread(_turnInEye.Enable);

    SettingsPanelNode.OpenWizard = () => OpenFeatureWizard();

    _logger.Debug("[NativeUi] Window created.");
  }

  /// <summary>
  /// KamiToolKit windows have no resize handle, so the size is taken from the
  /// ImGui window instead — that one the player can drag, and this one inherits
  /// whatever they settled on. Size is read when the window is built, which
  /// happens on open, so setting it first is enough.
  /// </summary>
  public void Toggle()
  {
    if (_window is null)
    {
      _logger.Error("[NativeUi] Toggled before the window was created.");
      return;
    }

    ApplyConfiguredSize();

    _window.Toggle();
  }

  /// <summary>
  /// Size is read when the window is built, which happens on open, so a
  /// closed window only needs this before it opens.
  ///
  /// A window that is already open is a different case: it was sized once,
  /// at whatever <see cref="MinimumSize"/> was on the day it opened, and nothing
  /// after that ever shrinks or grows it live — there is no resize handle. If
  /// <see cref="MinimumSize"/> is raised later (as it was, from 700 to 956, so
  /// the tab bar and the Help panel's text stop truncating), a window opened
  /// under the old floor stays stuck below the new one until it happens to
  /// close and reopen. Growing it here, on every toggle, closes that gap
  /// immediately instead of waiting on a coincidence.
  /// </summary>
  private void ApplyConfiguredSize()
  {
    if (_window is null) return;

    if (_window.IsOpen)
    {
      Vector2 grown = new(
        Math.Max(_window.Size.X, MinimumSize.X),
        Math.Max(_window.Size.Y, MinimumSize.Y));

      if (grown == _window.Size) return;

      _window.SetWindowSize(grown);
      _logger.Debug($"[NativeUi] Grew open window to {grown.X:F0}x{grown.Y:F0} to meet the minimum size.");
      return;
    }

    Vector2 size = new(
      Math.Clamp(_configuration.NativeWindowWidth, MinimumSize.X, MaximumSize.X),
      Math.Clamp(_configuration.NativeWindowHeight, MinimumSize.Y, MaximumSize.Y));

    if (size == _window.Size) return;

    _window.Size = size;
    _logger.Debug($"[NativeUi] Opening at {size.X:F0}x{size.Y:F0}.");
  }

  /// <summary>
  /// The two windows are alternatives rather than companions, so swapping closes
  /// one before opening the other. Leaving both up would put the same numbers on
  /// screen twice.
  /// </summary>
  public void SwapToCompanion()
  {
    if (_window is null || _companion is null)
    {
      _logger.Error("[NativeUi] Swap requested before the windows were created.");
      return;
    }

    _window.Close();
    _companion.Open();
  }

  /// <inheritdoc cref="SwapToCompanion"/>
  public void SwapToMain()
  {
    if (_window is null || _companion is null)
    {
      _logger.Error("[NativeUi] Swap requested before the windows were created.");
      return;
    }

    _companion.Close();

    ApplyConfiguredSize();
    _window.Open();
  }

  public void Open()
  {
    if (_window is null)
    {
      _logger.Error("[NativeUi] Open called before the window was created.");
      return;
    }

    if (_window.IsOpen) return;

    ApplyConfiguredSize();
    _window.Open();
  }

  public void OpenSettings()
  {
    if (_window is null)
    {
      _logger.Error("[NativeUi] OpenSettings called before the window was created.");
      return;
    }

    Open();
    _window.OpenSettings();
  }

  public void OpenBonuses()
  {
    if (_window is null)
    {
      _logger.Error("[NativeUi] OpenBonuses called before the window was created.");
      return;
    }

    Open();
    _window.OpenBonuses();
  }

  public void ShowUnfinished(string title, List<Types.Quest> quests, string emptyMessage)
  {
    if (_window is null)
    {
      _logger.Error("[NativeUi] ShowUnfinished called before the window was created.");
      return;
    }

    if (!_window.IsOpen)
    {
      ApplyConfiguredSize();
      _window.Open();

      // A freshly allocated native addon does not finish settling within this
      // same call — KamiToolKit hits the same gap opening a text input's
      // selection (see TextInputNode.OnInputFocusStarted) and waits a tick for
      // the same reason. Selecting the bundle immediately here would land on
      // whatever OnSetup's own default tab is instead.
      _framework.RunOnTick(() => _window.ShowUnfinished(title, quests, emptyMessage), delayTicks: 1);
      return;
    }

    _window.ShowUnfinished(title, quests, emptyMessage);
  }

  public void ToggleCompanion()
  {
    if (_companion is null)
    {
      _logger.Error("[NativeUi] Companion toggled before it was created.");
      return;
    }

    _companion.Toggle();
  }

  /// <summary>
  /// Below this the tree and quest list stop being usable. The width also
  /// matches the shared default in <see cref="Configuration.NativeWindowWidth"/>
  /// (956, the same number MainWindow opens at) rather than a narrower value,
  /// because the tab bar splits its width evenly across all eight tabs and the
  /// Help panel's text cannot wrap — both truncate below the width they were
  /// written to fit, and this floor stops that at the source instead of at
  /// whatever width the classic window last saved.
  /// </summary>
  private static readonly Vector2 MinimumSize = new(956.0f, 460.0f);

  private static readonly Vector2 MaximumSize = new(2400.0f, 1600.0f);

  public void OpenFeatureWizard(string? page = null)
  {
    _wizard ??= new FeatureWizardAddon
    {
      InternalName = "TimeMemoriaSetup",
      Title = "Tales of Milestones",
      Subtitle = "Feature setup",
      Size = new Vector2(760.0f, 440.0f),
      Features = _features,
      Config = _configuration
    };

    _wizard.StartPage = page;
    if (_wizard.IsOpen) _wizard.Close();
    _wizard.Open();
  }

  public async ValueTask DisposeAsync()
  {
    GC.SuppressFinalize(this);

    if (_wizard is not null)
    {
      await _wizard.DisposeAsync();
      _wizard = null;
    }

#if DEBUG
    if (_fontTest is not null)
    {
      await _fontTest.DisposeAsync();
      _fontTest = null;
    }

    if (_v4Preview is not null)
    {
      await _v4Preview.DisposeAsync();
      _v4Preview = null;
    }
#endif

    if (_companion is not null)
    {
      await _companion.DisposeAsync();
      _companion = null;
    }

    if (_window is not null)
    {
      await _window.DisposeAsync();
      _window = null;
    }

    // Last, after the addons. The eye's dispose must run on the main thread,
    // and the code after that await resumes there too — so an addon awaited
    // after it threw "On main thread!" and every unload failed (3.11.0.15,
    // found 1 Nov 2026). Still before Plugin runs KamiToolKitLibrary.Dispose.
    if (_turnInEye is not null)
    {
      await _framework.RunOnFrameworkThread(_turnInEye.Dispose);
      _turnInEye = null;
    }

    _logger.Debug("[NativeUi] Windows disposed.");
  }
}
