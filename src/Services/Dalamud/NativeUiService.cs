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

  /// <summary>Opens the window (if closed) at the Settings row.</summary>
  void OpenSettings();

  /// <summary>Opens the window (if closed) at the Food row: /tm food, /tm eat and the turn-in eye.</summary>
  void ShowFood();

  /// <summary>Opens the window (if closed) at Levequests, Held leves: /tm leve and the Currency Exchange eye.</summary>
  void ShowHeldLeves();

  /// <summary>Shows or hides the small at-a-glance window.</summary>
  void ToggleCompanion();

  /// <summary>Closes the full window and opens the at-a-glance one in its place.</summary>
  void SwapToCompanion();

  /// <summary>Closes the at-a-glance window and opens the full one in its place.</summary>
  void SwapToMain();

  /// <summary>Opens the window (if closed) at an expansion, on the Quests tab, filtered to To Do.</summary>
  void ShowExpansionToDo(uint expansionId);

  /// <summary>False until <see cref="Create"/> has run.</summary>
  bool IsReady { get; }

  /// <summary>Opens the feature setup wizard (TMv4 P18), at a page when one is named.</summary>
  void OpenFeatureWizard(string? page = null);

#if DEBUG
  /// <summary>Debug builds only: the window of heading fonts, for choosing one by eye.</summary>
  void ToggleFontTest();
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
  ILanguageService _language, IQuestJournalService _journal,
  IGearRewardService _gearRewards, IDalamudPluginInterface _pluginInterface, ITocService _toc,
  IActiveBonusService _bonuses, IRestedService _rested, ILeveNeedsService _leveNeeds, INextStepsService _nextSteps)
  : INativeUiService
{
  private MainAddon? _window;
  private CompanionAddon? _companion;
  private FeatureWizardAddon? _wizard;
  private TurnInFoodEye? _turnInEye;
  private CurrencyExchangeNotice? _shopNotice;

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

    string dataDirectory = Path.Combine(_pluginInterface.AssemblyLocation.Directory!.FullName, "data");
    _window = new MainAddon
    {
      InternalName = "TimeMemoria",
      // Subtitle set to empty, or KamiToolKit adds its default — the plugin name, a second time.
      Title = "Tales of Milestones",
      Subtitle = "",
      Size = WindowSize,
      DataService = _dataService,
      PatchService = _questPatch,
      MapService = _questMap,
      LeveNeeds = _leveNeeds,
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
      NextSteps = _nextSteps,
      DataDirectory = dataDirectory,
      OnSwapRequested = SwapToCompanion,
      Duties = DutyShorthands.Load(_logger, dataDirectory)
    };

    Feature.ShowInMainWindow = (feature) => _window?.ShowFeature(feature);

    // The plugin installer's Open and Settings buttons. They were in
    // WindowService with the ImGui windows until TMv4 (R1).
    _pluginInterface.UiBuilder.OpenMainUi += Open;
    _pluginInterface.UiBuilder.OpenConfigUi += OpenSettings;

    // AddonController must be enabled on the main thread; Create may not be on it.
    _turnInEye = new TurnInFoodEye(_configuration, _food, _gearRewards, ShowFood);
    _framework.RunOnFrameworkThread(_turnInEye.Enable);
    _shopNotice = new CurrencyExchangeNotice(_configuration, _leveNeeds, _logger, ShowHeldLeves);
    _framework.RunOnFrameworkThread(_shopNotice.Enable);

    SettingsPanelNode.OpenWizard = () => OpenFeatureWizard();

    _logger.Debug("[NativeUi] Window created.");
  }

  public void Toggle()
  {
    if (_window is null)
    {
      _logger.Error("[NativeUi] Toggled before the window was created.");
      return;
    }

    _window.Toggle();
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

    _window.Open();
  }

  public void OpenSettings()
  {
    if (_window is null)
    {
      _logger.Error("[NativeUi] OpenSettings called before the window was created.");
      return;
    }

    _window.ShowSettings();
  }

  public void ShowFood()
  {
    if (_window is null)
    {
      _logger.Error("[NativeUi] ShowFood called before the window was created.");
      return;
    }

    _window.ShowFood();
  }

  public void ShowHeldLeves()
  {
    if (_window is null)
    {
      _logger.Error("[NativeUi] ShowHeldLeves called before the window was created.");
      return;
    }

    _window.ShowHeldLeves();
  }

  public void ShowExpansionToDo(uint expansionId)
  {
    if (_window is null)
    {
      _logger.Error("[NativeUi] ShowExpansionToDo called before the window was created.");
      return;
    }

    _window.ShowExpansionToDo(expansionId);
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
  /// The size the main window was laid out for. KamiToolKit windows have no
  /// resize handle, and the size the classic window used to pass on
  /// (NativeWindowWidth and NativeWindowHeight) went with it: a native size
  /// control is TMv4 R6.
  /// </summary>
  private static readonly Vector2 WindowSize = new(1000.0f, 640.0f);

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

    _pluginInterface.UiBuilder.OpenMainUi -= Open;
    _pluginInterface.UiBuilder.OpenConfigUi -= OpenSettings;
    Feature.ShowInMainWindow = null;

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

    if (_shopNotice is not null)
    {
      await _framework.RunOnFrameworkThread(_shopNotice.Dispose);
      _shopNotice = null;
    }

    _logger.Debug("[NativeUi] Windows disposed.");
  }
}
