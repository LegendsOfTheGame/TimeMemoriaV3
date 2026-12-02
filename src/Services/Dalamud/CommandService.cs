using Dalamud.Bindings.ImGui;

namespace TimeMemoria.Services;

public interface ICommandService : IHostedService;

/// <summary>
/// The plugin's chat commands.
///
/// These were <c>/questtracker</c> and <c>/qt</c>, inherited from the plugin
/// this one descends from — which is still installed for plenty of people,
/// including anyone comparing the two. Registering another plugin's commands is
/// a collision, so they are gone.
/// </summary>
public class CommandService(ILogger _logger, IDataService _dataService, IWindowService _windowService,
  INativeUiService _nativeUi, Configuration _configuration, ICommandManager _commandManager,
  ILedgerExportService _ledgerExport, IFeatureService _features, IFoodService _food,
  IAchievementService _achievements) : ICommandService
{
  private const string MainCommand = "/timememoria";
  private const string MainAlias = "/tm";
  private const string GlanceCommand = "/tmmini";
  private const string WikiCommand = "/tmwiki";

  /// <summary>
  /// Both "sb" and "stb" resolve to Stormblood: which one a player reaches for
  /// depends on when they started — pre-Shadowbringers players call it SB,
  /// anyone who started at Shadowbringers or later calls it StB. Case
  /// insensitive, since these are typed shorthand rather than the exact-case
  /// literal keywords the rest of the command uses.
  /// </summary>
  private static readonly Dictionary<string, (uint Id, string Name)> ExpansionArgs =
    new(StringComparer.OrdinalIgnoreCase)
    {
      ["arr"] = (0, "A Realm Reborn"),
      ["hw"] = (1, "Heavensward"),
      ["sb"] = (2, "Stormblood"),
      ["stb"] = (2, "Stormblood"),
      ["shb"] = (3, "Shadowbringers"),
      ["ew"] = (4, "Endwalker"),
      ["dt"] = (5, "Dawntrail"),

      // Not released yet (due 23 February 2027) — nothing under expansion id 6 will
      // match anything until then, so this just sits ready rather than needing
      // a same-day patch when it ships.
      ["ec"] = (6, "Evercold")
    };

  /// <summary>
  /// The short keyword for an expansion, so the All Unfinished rows can print the
  /// command they stand for and teach it by being clicked.
  ///
  /// Derived from the table above rather than listed again: a second copy would
  /// drift, and a row advertising a command that no longer works is worse than a
  /// row with no command on it. Shortest wins where an expansion has aliases, so
  /// Stormblood shows "sb" and not "stb".
  /// </summary>
  public static string? KeywordFor(uint expansionId)
    => ExpansionArgs
      .Where((pair) => pair.Value.Id == expansionId)
      .OrderBy((pair) => pair.Key.Length)
      .Select((pair) => pair.Key)
      .FirstOrDefault();

  public Task StartAsync(CancellationToken cancellationToken)
  {
    _commandManager.AddHandler(MainCommand, new CommandInfo(OnCommand)
    {
      HelpMessage = $"Open Tales of Milestones. See '{MainCommand} help' for more.",
      ShowInHelp = true
    });

    _commandManager.AddHandler(MainAlias, new CommandInfo(OnCommand)
    {
      HelpMessage = $"Alias for {MainCommand}.",
      ShowInHelp = true
    });

    _commandManager.AddHandler(GlanceCommand, new CommandInfo(OnGlanceCommand)
    {
      HelpMessage = "Open the at-a-glance window: playtime, pacing and jobs.",
      ShowInHelp = true
    });

    _commandManager.AddHandler(WikiCommand, new CommandInfo((_, _) => _windowService.ToggleWiki())
    {
      HelpMessage = "Open your accepted quests, each linked to its wiki page.",
      ShowInHelp = true
    });

    return _logger.ServiceLifecycle();
  }

  public Task StopAsync(CancellationToken cancellationToken)
  {
    _commandManager.RemoveHandler(MainCommand);
    _commandManager.RemoveHandler(MainAlias);
    _commandManager.RemoveHandler(GlanceCommand);
    _commandManager.RemoveHandler(WikiCommand);

    return _logger.ServiceLifecycle();
  }

  private void OnGlanceCommand(string command, string arguments) => _nativeUi.ToggleCompanion();

  /// <summary>
  /// Command handlers run on the framework thread, the same one ImGui renders
  /// on, so writing the clipboard from here is safe — the window's copy buttons
  /// do it from the same place.
  /// </summary>
  private void Copy(Func<string> build, string done)
  {
    try
    {
      ImGui.SetClipboardText(build());
      _logger.Chat(done);
    }
    catch (Exception ex)
    {
      _logger.Chat($"Copy failed: {ex.Message}");
      _logger.Error(ex, "Clipboard copy failed");
    }
  }

  private void OnCommand(string command, string arguments)
  {
    _logger.Debug($"command::'{command}' arguments::'{arguments}'");

    string[] args = arguments.Split(" ", StringSplitOptions.RemoveEmptyEntries);
    if (args.Length == 0)
    {
      if (_configuration.UseNativeUi) _nativeUi.Toggle();
      else _windowService.Toggle();

      return;
    }

    switch (args[0])
    {
      case "help":
      case "?":
        _logger.Chat("Available commands:");
        _logger.Chat($"  {MainCommand} — open the window you have chosen in Settings");
        _logger.Chat($"  {MainCommand} classic — the classic window, whatever is chosen");
        _logger.Chat($"  {MainCommand} native — the game-styled window, whatever is chosen");
        _logger.Chat($"  {MainCommand} ledger — copy your progress to the clipboard");
        _logger.Chat($"  {MainCommand} collections — copy your collections to the clipboard");
        _logger.Chat($"  {MainCommand} full — copy progress and collections together");
        _logger.Chat($"  {MainCommand} food — the best meal you hold for each role, and where it is");
        _logger.Chat($"  {MainCommand} eat dps | tank | healer | battle | craft | gather | all — eat your one meal of that kind, or open the Bonuses tab to choose");
        _logger.Chat($"  {MainCommand} reset — reset the quest tree");
        _logger.Chat($"  {MainCommand} arr | hw | sb/stb | shb | ew | dt | ec — open every unfinished quest in that expansion (Native UI)");
        foreach (Feature feature in _features.Features.Where((f) => f.CommandArgument is not null))
        {
          _logger.Chat($"  {MainCommand} {feature.CommandArgument} — open {feature.DisplayName}" +
            (feature.IsEnabled ? "" : " (turn it on in Settings first)"));
          if (feature.SlashCommands.Length > 0)
            _logger.Chat($"  {string.Join(" | ", feature.SlashCommands)} — turn on and open {feature.DisplayName}");
        }
        _logger.Chat($"  {GlanceCommand} — open the at-a-glance window");
        _logger.Chat($"  {WikiCommand} — open your accepted quests, linked to the wiki");
        break;

      // Straight to the clipboard rather than by way of the window. Nothing
      // leaves the machine either way; this only removes the two clicks between
      // wanting the figures and having them.
      case "ledger":
      case "progress":
        Copy(_ledgerExport.BuildLedgerJson, $"Copied your progress in ledger format. {_achievements.CountsAge}");
        break;

      case "collections":
        Copy(_ledgerExport.BuildCollectionsJson, "Copied your collections.");
        break;

      case "full":
        Copy(_ledgerExport.BuildFullJson, $"Copied your progress and collections together. {_achievements.CountsAge}");
        break;

      // Named explicitly so neither window can become unreachable. Choosing the
      // native one and then finding it broken should not leave anybody stuck.
      case "classic":
        _windowService.Toggle();
        break;

      case "native":
        _nativeUi.Toggle();
        break;

      case "food":
        _windowService.ToggleFood();
        break;

      // Eats only when there is nothing to choose: exactly one meal of that kind
      // in the inventory. Otherwise the Bonuses tab opens and the player picks.
      // No chat line either way -- Well Fed appearing, or the window opening, is
      // the answer. PAC feedback and Haven's rules, 7 Nov 2026.
      case "eat":
        EatResult? result = args.Length > 1 ? _food.EatOnly(args[1]) : null;
        if (result is null) goto default;
        if (result == EatResult.Choose) _nativeUi.OpenBonuses();
        break;

#if DEBUG
      // Debug builds only, to choose a heading look by eye; never shipped.
      // "/tm fonttest" opens a window with every font, plain and bold, at once.
      // "/tm fonttest next" steps the real panels' headings through the same set.
      case "fonttest":
        if (args.Length > 1 && args[1] == "next") _logger.Chat(Windows.Native.NativeTheme.NextHeadingStyle());
        else _nativeUi.ToggleFontTest();
        break;

      // Debug builds only: the TMv4 layout preview, to see it in game. Never shipped.
      case "v4":
        _nativeUi.ToggleV4Preview();
        break;
#endif

      case "reset":
        _dataService.Reset();
        break;

      default:
        if (_features.TryOpen(args[0])) break;

        // A feature that is switched off says so, rather than "Invalid command":
        // the command is right, the feature is just not on.
        if (_features.Features.FirstOrDefault((f) =>
              string.Equals(f.CommandArgument, args[0], StringComparison.OrdinalIgnoreCase)) is { } off)
        {
          _logger.Chat($"{off.DisplayName} is switched off. Turn it on under Settings → Features.");
          break;
        }

        if (ExpansionArgs.TryGetValue(args[0], out (uint Id, string Name) expansion))
        {
          List<Types.Quest> quests = _dataService.IncompleteByExpansion(expansion.Id);

          // Zero means two different things: every quest is done, or the sheets
          // don't have the expansion's quests yet (Evercold, today). Whether the
          // expansion node exists at all is what tells those apart — not the id,
          // so this reads correctly for whatever ships after Evercold too.
          bool released = _dataService.QuestData.Categories.Any((e) => e.SortKey == expansion.Id);
          string emptyMessage = released
            ? $"Congratulations — every quest in {expansion.Name} is complete."
            : $"{expansion.Name} hasn't released yet.";

          _nativeUi.ShowUnfinished($"Unfinished  ({quests.Count})  —  {expansion.Name}", quests, emptyMessage);
          break;
        }

        _logger.Chat("Invalid command:");
        _logger.Chat($"  {command} {arguments}");
        goto case "help";
    }
  }
}
