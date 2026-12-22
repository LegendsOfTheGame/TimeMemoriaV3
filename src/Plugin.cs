using KamiToolKit;
using Microsoft.Extensions.Logging;
using ILogger = TimeMemoria.Services.ILogger;

namespace TimeMemoria;

/// <summary>
/// Implemented as <see cref="IAsyncDalamudPlugin"/> rather than
/// <see cref="IDalamudPlugin"/> because native windows cannot be disposed
/// synchronously. See <see cref="DisposeAsync"/>.
/// </summary>
public sealed class Plugin : IAsyncDalamudPlugin
{
  private readonly IHost _host;
  private readonly IFramework _framework;
  private readonly IDalamudPluginInterface _pluginInterface;

  public Plugin(
    IChatGui chatGui,
    IGameGui gameGui,
    IPluginLog pluginLog,
    IFramework framework,
    IPlayerState playerState,
    IClientState clientState,
    IDataManager dataManager,
    IAetheryteList aetheryteList,
    ICommandManager commandManager,
    IDalamudPluginInterface pluginInterface
  )
  {
    _framework = framework;
    _pluginInterface = pluginInterface;

    _host = new HostBuilder()
      .UseContentRoot(pluginInterface.ConfigDirectory.FullName)
      .ConfigureLogging(lb =>
      {
        lb.ClearProviders();
        lb.SetMinimumLevel(LogLevel.Trace);
      })
      .ConfigureServices(collection =>
      {
        collection.AddSingleton(chatGui);
        collection.AddSingleton(gameGui);
        collection.AddSingleton(pluginLog);
        collection.AddSingleton(framework);
        collection.AddSingleton(playerState);
        collection.AddSingleton(clientState);
        collection.AddSingleton(dataManager);
        collection.AddSingleton(aetheryteList);
        collection.AddSingleton(commandManager);
        collection.AddSingleton(pluginInterface);

        collection.AddSingleton<Features.Wiki.WikiJournal>();

        collection.AddSingleton<ILogger, Logger>();
        collection.AddSingleton<IDataService, DataService>();
        collection.AddSingleton<IClassJobProgressService, ClassJobProgressService>();
        collection.AddSingleton<IExportHistoryService, ExportHistoryService>();
        collection.AddSingleton<ILedgerExportService, LedgerExportService>();
        collection.AddSingleton<INewsService, NewsService>();
        collection.AddSingleton<ILanguageService, LanguageService>();
        collection.AddSingleton<IPlaytimeService, PlaytimeService>();
        collection.AddSingleton<ITocService, TocService>();
        collection.AddSingleton<IPacingService, PacingService>();
        collection.AddSingleton<IFestivalService, FestivalService>();
        collection.AddSingleton<IQuestJournalService, QuestJournalService>();
        collection.AddSingleton<IQuestSnapshotService, QuestSnapshotService>();
        collection.AddSingleton<IQuestPatchService, QuestPatchService>();
        collection.AddSingleton<IQuestMapService, QuestMapService>();
        collection.AddSingleton<IInventoryService, InventoryService>();
        collection.AddSingleton<ILeveNeedsService, LeveNeedsService>();
        collection.AddSingleton<IAchievementService, AchievementService>();
        collection.AddSingleton<IFoodService, FoodService>();
        collection.AddSingleton<IActiveBonusService, ActiveBonusService>();
        collection.AddSingleton<IRestedService, RestedService>();
        collection.AddSingleton<IGearRewardService, GearRewardService>();
        collection.AddSingleton<IAlliedSocietyService, AlliedSocietyService>();
        collection.AddSingleton<ICosmicToolProgressService, CosmicToolProgressService>();
        collection.AddSingleton<IHuntingLogService, HuntingLogService>();
        collection.AddSingleton<IStellarMissionService, StellarMissionService>();
        collection.AddSingleton<INextStepsService, NextStepsService>();
        collection.AddSingleton<ICommandService, CommandService>();

        // Optional features, listed in Settings. One line each.
        collection.AddSingleton<Feature, Features.Bestiary.BestiaryFeature>();
        collection.AddSingleton<Feature, Features.HuntingLog.HuntingLogFeature>();
        collection.AddSingleton<Feature, Features.Wiki.WikiFeature>();
        collection.AddSingleton<IFeatureService, FeatureService>();

        // Not registered as a hosted service on purpose -- its disposal has to
        // be awaited, and the host cannot do that. Plugin owns it instead.
        collection.AddSingleton<INativeUiService, NativeUiService>();

        collection.AddSingleton(InitializeConfiguration);

        collection.AddHostedService(sp => sp.GetRequiredService<IDataService>());
        collection.AddHostedService(sp => sp.GetRequiredService<INewsService>());
        collection.AddHostedService(sp => sp.GetRequiredService<IPlaytimeService>());
        collection.AddHostedService(sp => sp.GetRequiredService<ITocService>());
        collection.AddHostedService(sp => sp.GetRequiredService<IPacingService>());
        collection.AddHostedService(sp => sp.GetRequiredService<IQuestJournalService>());
        collection.AddHostedService(sp => sp.GetRequiredService<IQuestSnapshotService>());
        collection.AddHostedService(sp => sp.GetRequiredService<IQuestPatchService>());
        collection.AddHostedService(sp => sp.GetRequiredService<IAchievementService>());
        collection.AddHostedService(sp => sp.GetRequiredService<ICosmicToolProgressService>());
        collection.AddHostedService(sp => sp.GetRequiredService<IHuntingLogService>());
        collection.AddHostedService(sp => sp.GetRequiredService<IStellarMissionService>());
        collection.AddHostedService(sp => sp.GetRequiredService<IFestivalService>());
        collection.AddHostedService(sp => sp.GetRequiredService<IRestedService>());
        collection.AddHostedService(sp => sp.GetRequiredService<IActiveBonusService>());
        collection.AddHostedService(sp => sp.GetRequiredService<IFeatureService>());
        collection.AddHostedService(sp => sp.GetRequiredService<ICommandService>());
      }).Build();
  }

  /// <summary>
  /// Dalamud calls this after construction. KamiToolKit has to be initialised
  /// before any addon exists, so that ordering is explicit here rather than
  /// left to whenever the container happens to resolve something.
  /// </summary>
  public async Task LoadAsync(CancellationToken cancellationToken)
  {
    // No default subtitle: the title already says "Tales of Milestones", and a
    // default repeated it beside the title on every window (Haven, 7 Dec 2026).
    await KamiToolKitLibrary.InitializeAsync(_pluginInterface);

    await _host.StartAsync(cancellationToken);

    _host.Services.GetRequiredService<INativeUiService>().Create();
  }

  private Configuration InitializeConfiguration(IServiceProvider s)
  {
    IDalamudPluginInterface pluginInterface = s.GetRequiredService<IDalamudPluginInterface>();
    Configuration configuration = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
    configuration.Initialize(pluginInterface);
    return configuration;
  }

  /// <summary>
  /// Order here is not a preference, it is KamiToolKit's contract, and getting
  /// it wrong crashed the game during an earlier attempt:
  ///
  /// 1. Await each addon. Closing one plays an animation lasting several
  ///    frames, so the synchronous Dispose returns while the addon is still
  ///    alive. This await must not happen on the main thread — it waits on
  ///    frames, and the main thread is what advances them.
  /// 2. Then the library's own cleanup, which is the opposite: it silently
  ///    does nothing off the main thread, hence RunOnFrameworkThread.
  /// 3. Then the host, last, because it owns the services the addons read.
  /// </summary>
  public async ValueTask DisposeAsync()
  {
    await _host.Services.GetRequiredService<INativeUiService>().DisposeAsync();
    await _framework.RunOnFrameworkThread(KamiToolKitLibrary.Dispose);

    await _host.StopAsync();
    _host.Dispose();
  }
}
