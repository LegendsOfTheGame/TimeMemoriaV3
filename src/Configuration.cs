namespace TimeMemoria;

[Serializable]
public class Configuration : IPluginConfiguration
{
  public int Version { get; set; } = 0;
  public int DisplayOption { get; set; } = 0;
  public bool ShowCount { get; set; } = true;
  public bool ShowPercentage { get; set; } = true;
  public bool ExcludeOtherQuests { get; set; } = false;
  public bool ExcludeLevequests { get; set; } = false;

  /// <summary>
  /// Whether class and job quests can appear in "Oldest unfinished".
  ///
  /// On by default, because they genuinely are the oldest thing outstanding and
  /// hiding work by default is not this plugin's habit. But every class in A
  /// Realm Reborn has a level 1 patch 2.0 unlock quest, and they tie on both
  /// sort keys, so a character who has not taken every class sees a shortlist
  /// made of nothing else. Someone who does not intend to level the rest wants
  /// that corner of the backlog out of the way; someone working through them
  /// wants it exactly as it is. Neither is wrong, which is why it is a setting.
  ///
  /// Scoped to that one list. It is a statement about what to be *recommended*,
  /// not about what the character has done, so it does not reach the tree, the
  /// totals, or the export.
  /// </summary>
  public bool ShowJobQuestsInOldest { get; set; } = true;

  /// <summary>
  /// Whether levequests can appear in "Oldest unfinished".
  ///
  /// On by default, for the same reason job quests are: they are genuinely
  /// outstanding, and this plugin does not hide work by default. But levequests
  /// are plentiful and cluster at low levels in the earliest patches, so a
  /// character sitting on a pile of unclaimed ARR leves can find the shortlist
  /// made almost entirely of them. Someone not chasing levequests wants that
  /// backlog out of the way; someone working through them wants it as is.
  ///
  /// Scoped to that one list, exactly like <see cref="ShowJobQuestsInOldest"/>:
  /// it does not reach the tree, the totals, or the export — that is what
  /// <see cref="ExcludeLevequests"/> is for.
  /// </summary>
  public bool ShowLevequestsInOldest { get; set; } = true;

  /// <summary>Whether the Next Steps row is in the main window. Read when the window opens.</summary>
  public bool ShowNextSteps { get; set; } = true;

  /// <summary>Goals the player turned off in Next Steps. The export leaves them out too.</summary>
  public HashSet<Services.NextStepGoal> HiddenNextSteps { get; set; } = [];

  /// <summary>Show story the character has not reached yet.</summary>
  public bool SpoilerMode { get; set; } = false;

  /// <summary>Restrict to what a free trial account can actually play.</summary>
  public bool FreeTrialMode { get; set; } = false;

  /// <summary>Keyed by "CharacterName@WorldName".</summary>
  public Dictionary<string, PlaytimeRecord> PlaytimeRecords { get; set; } = [];

  /// <summary>
  /// Collectable counts per character, keyed the same way playtime is.
  ///
  /// Persisted because the number only appears when the Achievements window is
  /// opened. Forgetting it on logout would mean the display is blank far more
  /// often than not.
  /// </summary>
  public Dictionary<string, StoredReadings> AchievementReadings { get; set; } = [];

  /// <summary>
  /// Cosmic Tool research progress per character, keyed the same way playtime is.
  ///
  /// Persisted because the module backing it can only be read while physically
  /// inside a Cosmic Exploration zone. Forgetting it on leaving would mean the
  /// export omits real progress the moment the character travels anywhere else.
  /// </summary>
  public Dictionary<string, CosmicToolReading> CosmicToolReadings { get; set; } = [];

  /// <summary>
  /// Completed and gold stellar missions per character, keyed the same way
  /// playtime is. Persisted for the same reason as CosmicToolReadings: the
  /// flags can only be read inside a Cosmic Exploration zone.
  /// </summary>
  public Dictionary<string, StellarMissionReading> StellarMissionReadings { get; set; } = [];

  /// <summary>
  /// Retainer names by retainer id. The game has the names only after a
  /// summoning bell visit in the session (RetainerManager), and neither the
  /// Search for Item cache nor Allagan Tools' IPC has them, so they are saved
  /// whenever the list is ready (InventoryService). Retainer ids are unique,
  /// so no character key.
  /// </summary>
  public Dictionary<ulong, string> RetainerNames { get; set; } = [];

  /// <summary>
  /// Hunting Log per character, keyed the same way playtime is. Persisted so
  /// the export has it in the moment after login before the server's data
  /// arrives; see HuntingLogService.
  /// </summary>
  public Dictionary<string, HuntLogReading> HuntLogReadings { get; set; } = [];

  /// <summary>
  /// When each free company action ends (UTC), per character, keyed the same
  /// way playtime is, then by Status id. The game gives the time left only
  /// while the Free Company window is open; see ActiveBonusService.
  /// </summary>
  public Dictionary<string, Dictionary<uint, DateTime>> FreeCompanyActionEnds { get; set; } = [];

  /// <summary>
  /// Every festival id this install has ever seen active. Global rather than
  /// per-character — see <see cref="TimeMemoria.Services.FestivalService"/>.
  ///
  /// A set, not a high-water mark: festival ids are not guaranteed to be
  /// allocated in the order their events run.
  /// </summary>
  public HashSet<uint> SeenActiveFestivalIds { get; set; } = [];

  /// <summary>
  /// Keys of the optional features switched on (<see cref="Features.Feature.Key"/>).
  /// Empty by default: every feature starts off.
  /// </summary>
  public HashSet<string> EnabledFeatures { get; set; } = [];

  /// <summary>
  /// Keys of every feature this config has met. A feature that is not in the
  /// set is new to this player: when it is <see cref="Features.Feature.OnByDefault"/>,
  /// it is switched on once and added here, so a later "off" stays off.
  /// </summary>
  public HashSet<string> KnownFeatures { get; set; } = [];

  /// <summary>
  /// The group of the main window that is open when it opens. One group only
  /// (Haven, 10 Dec 2026); before that, any number could be chosen, so a saved
  /// config can hold several or none. Read it through <see cref="StartGroup"/>,
  /// which handles those. Used only when <see cref="OpenGroupsChosen"/> is
  /// true. The set starts empty: a default value in the set would come back on
  /// every load, because the config loader adds saved values to it.
  /// </summary>
  public HashSet<string> OpenGroupsOnLoad { get; set; } = [];

  /// <inheritdoc cref="OpenGroupsOnLoad"/>
  public bool OpenGroupsChosen { get; set; } = false;

  /// <summary>The group that opens when the player has not chosen.</summary>
  public const string DefaultOpenGroup = "Expansions";

  /// <summary>
  /// The groups of the main window, in order. Settings and the setup wizard
  /// list them for <see cref="StartGroup"/>. Keep in step with
  /// MainAddon.BuildSections.
  /// </summary>
  public static readonly string[] MainWindowGroups =
    ["Expansions", "Categories", "Achievements", "Active Bonuses", "Updates", "Character", "Specialities", "Plugin"];

  /// <summary>
  /// The one group that /tm opens on. A saved config with several groups, with
  /// none, or with a name that is no longer a group gives the default.
  /// A method, not a property, so that it is not written to the config file.
  /// </summary>
  public string StartGroup()
    => OpenGroupsChosen && OpenGroupsOnLoad.Count == 1 && MainWindowGroups.Contains(OpenGroupsOnLoad.First())
      ? OpenGroupsOnLoad.First()
      : DefaultOpenGroup;

  /// <summary>The Settings and setup wizard checkboxes both write through this. Replaces the group chosen before.</summary>
  public void SetStartGroup(string group)
  {
    OpenGroupsOnLoad = [group];
    OpenGroupsChosen = true;
    Save();
  }


  /// <summary>
  /// The eye button on the quest turn-in window that opens /tm food, for
  /// food rewards and (24 Nov 2026) gear options. On by default (Haven, 30 Oct 2026), so a saved config without the key reads as
  /// on too. Not a <see cref="Features.Feature"/>: features start off, and this
  /// one belongs to the native window's lifetime (see TurnInFoodEye).
  /// </summary>
  public bool TurnInFoodEye { get; set; } = true;

  /// <summary>
  /// The eye button on the Currency Exchange window (ShopExchangeCurrency)
  /// that opens Levequests, Held leves. Shown only when the shop sells
  /// something a held leve still needs. On by default, like
  /// <see cref="TurnInFoodEye"/>. Prime Directive amendment of 8 Dec 2026.
  /// </summary>
  public bool ShopLeveEye { get; set; } = true;

  /// <summary>
  /// One local chat line when the Currency Exchange window opens: what the
  /// held leves still need from that shop, and the cost. IChatGui.Print
  /// only, never a chat command. Off by default: the player chooses chat
  /// text. Prime Directive amendment of 8 Dec 2026.
  /// </summary>
  public bool ShopLeveChatLine { get; set; } = false;

  /// <summary>
  /// "auto", or a language code ("en", "de", "fr", "ja"). Stored as a code
  /// rather than an enum index so adding a language never shifts saved values.
  /// See <see cref="TimeMemoria.Services.LanguageService"/>.
  /// </summary>
  public string Language { get; set; } = TimeMemoria.Services.LanguageService.Auto;

  /// <summary>
  /// Keep the at-a-glance window visible when the game hides its interface.
  ///
  /// Off by default, and deliberately: the plugin does not put itself in front
  /// of anything you did not ask it to. But the game hides addons during quest
  /// turn-ins, which is exactly when the numbers change, and someone who wants
  /// it up regardless should be able to have that.
  ///
  /// It is the general hide-the-UI mechanism rather than a turn-in specific one,
  /// so this also keeps the window up during cutscenes and screenshots.
  /// </summary>
  public bool CompanionAlwaysVisible { get; set; } = false;

  /// <summary>
  /// Size for the native window, which has no resize handle of its own. It was
  /// tracked from the ImGui window, which TMv4 removed (R1), so nothing reads
  /// or writes it now. Kept for R6, the native size control, so a saved size
  /// is not lost before then.
  ///
  /// The default is a size actually settled on in use rather than a guess: the
  /// quest tree and its list both fit without scrolling sideways, and the eight
  /// tabs fit on one row.
  /// </summary>
  public float NativeWindowWidth { get; set; } = 956f;

  /// <inheritdoc cref="NativeWindowWidth"/>
  public float NativeWindowHeight { get; set; } = 689f;

  [NonSerialized]
  private IDalamudPluginInterface PluginInterface = null!;

  public void Initialize(IDalamudPluginInterface pluginInterface)
  {
    PluginInterface = pluginInterface;
  }

  public void Save()
  {
    PluginInterface.SavePluginConfig(this);
  }
}
