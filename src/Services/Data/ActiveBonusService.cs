using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Client.Game.Event;
using FFXIVClientStructs.FFXIV.Client.Game.InstanceContent;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using StatusRow = Lumina.Excel.Sheets.Status;
using CompanyActionRow = Lumina.Excel.Sheets.CompanyAction;

namespace TimeMemoria.Services;

/// <summary>One bonus that is active on the player now, in the game's own words.</summary>
/// <param name="StatusId">The Status sheet row.</param>
/// <param name="Name">The game's name for the status. A free company action has its rank ("The Heat of Battle III").</param>
/// <param name="Description">The game's description, as plain text.</param>
/// <param name="FreeCompany">True for a free company action (Status.IsFcBuff).</param>
/// <param name="Param">The status value. For a free company action it is the bonus percent.</param>
/// <param name="NoEffect">
/// True when the bonus is active but changes nothing with the gear worn now.
/// Only Sanction can be so: it improves only gear with a Sanction effect.
/// </param>
/// <param name="Calculated">
/// True when the game does not show the bonus and TM calculates it. Only the
/// Armoury Bonus is so (<see cref="ActiveBonusService.ArmouryBonusId"/>); Param is its percent.
/// </param>
/// <param name="RemainingSeconds">
/// The time left, from the status slot. A status that the sheet marks as
/// permanent reports no real time there (a free company action reports 30 s),
/// so it is zero, except a free company action with a stored end time.
/// </param>
/// <param name="Progress">
/// How far the bonus has to go, when it ends at a level and not at a time.
/// Only Elemental EXP Up: "9/20", the elemental level of 20.
/// </param>
public record ActiveBonus(uint StatusId, string Name, string Description, bool FreeCompany, ushort Param,
  bool NoEffect = false, bool Calculated = false, float RemainingSeconds = 0, string? Progress = null);

/// <summary>One piece of gear that Sanction improves, from the item sheet.</summary>
/// <param name="Name">The item name.</param>
/// <param name="GrandCompany">The GrandCompany sheet row: 1 Maelstrom, 2 Order of the Twin Adder, 3 Immortal Flames.</param>
/// <param name="GrandCompanyName">The game's name for the Grand Company.</param>
/// <param name="Level">The level to equip it.</param>
/// <param name="ItemLevel">The item level.</param>
/// <param name="Jobs">The game's class and job list ("MRD WAR").</param>
/// <param name="Icon">The item icon.</param>
/// <param name="Rarity">The item rarity: 1 white, 2 green, 3 blue, 4 purple.</param>
/// <param name="ItemId">The Item sheet row.</param>
/// <param name="JobCategory">The ClassJobCategory sheet row: who can equip it.</param>
public record SanctionGear(string Name, uint GrandCompany, string GrandCompanyName, int Level, int ItemLevel,
  string Jobs, uint Icon, byte Rarity, uint ItemId, uint JobCategory);

public interface IActiveBonusService : IHostedService
{
  /// <summary>True when the player's character has a free company tag.</summary>
  bool InFreeCompany();

  /// <summary>
  /// Every piece of gear that Sanction improves, in the game's order: by item
  /// level, then Grand Company, then the game's item category order. Read from
  /// the sheet once.
  /// </summary>
  IReadOnlyList<SanctionGear> SanctionGearList();

  /// <summary>
  /// The English abbreviation of the player's current class or job ("WAR"),
  /// or "" when no character is loaded.
  /// </summary>
  string CurrentJob();

  /// <summary>Whether the class or job <paramref name="job"/> (from <see cref="CurrentJob"/>) can equip the piece.</summary>
  bool Wearable(SanctionGear gear, string job);

  /// <summary>
  /// Whether the player has the piece in the bags, the armoury chest or worn.
  /// Retainers and the saddlebag are not checked.
  /// </summary>
  bool Owned(SanctionGear gear);

  /// <summary>
  /// The bonuses on the player now, in status-bar order. Empty when no
  /// character is loaded. Food (Well Fed) is not in the list: the Food row
  /// shows it, with the food itself.
  /// </summary>
  List<ActiveBonus> Read();
}

/// <summary>
/// Reads the bonuses that are active on the player: free company actions, Road
/// to 90, Graces, Squadron manuals, Medicated and others (TMv4 P17).
///
/// A bonus is a player status (probed 6 Dec 2026, memory active-bonus-reads).
/// Not every helpful status is a bonus: crafting and combat actions such as
/// Manipulation and Innovation are helpful statuses too. So a status counts
/// only when the sheet marks it as a free company action, or when it is in
/// <see cref="BonusIds"/>.
///
/// Presence, name and description only. The time left is never read: no
/// countdowns (Prime Directive).
/// </summary>
public unsafe class ActiveBonusService(IDataManager _dataManager, Configuration _configuration, IPlayerState _playerState,
  IFramework _framework, IChatGui _chatGui, ILogger _logger)
  : IActiveBonusService
{
  private long _checkedSecond;

  public Task StartAsync(CancellationToken cancellationToken)
  {
    _framework.Update += OnUpdate;
    _chatGui.ChatMessage += OnChatMessage;
    return _logger.ServiceLifecycle();
  }

  public Task StopAsync(CancellationToken cancellationToken)
  {
    _framework.Update -= OnUpdate;
    _chatGui.ChatMessage -= OnChatMessage;
    return _logger.ServiceLifecycle();
  }

  /// <summary>A free company action lasts 24 hours (FFXIV Wiki, "Free Company").</summary>
  private static readonly TimeSpan FreeCompanyActionLength = TimeSpan.FromHours(24);

  /// <summary>How long a message waits for its status to show on the character.</summary>
  private static readonly TimeSpan ActivationWait = TimeSpan.FromSeconds(10);

  /// <summary>Status id and message time of each free company message not yet matched to a status.</summary>
  private readonly List<(uint StatusId, DateTime At, int Channel)> _activations = [];

  private List<(uint Id, string Name)>? _freeCompanyStatuses;

  /// <summary>Every free company status (Status.IsFcBuff), with its name ("The Heat of Battle").</summary>
  private List<(uint Id, string Name)> FreeCompanyStatuses => _freeCompanyStatuses ??=
    [.. _dataManager.GetExcelSheet<StatusRow>()
      .Where((row) => row.IsFcBuff)
      .Select((row) => (row.RowId, row.Name.ExtractText()))
      .Where((status) => status.Item2.Length > 0)];

  /// <summary>
  /// A member starts an action: the game writes "Atana Alveron executes the
  /// company action 'Reduced Rates II'." (seen 6 Dec 2026). TM reads that
  /// message only; it sends nothing (Haven, 7 Dec 2026). The end time is the
  /// message time plus 24 hours, so the Free Company window is not necessary.
  ///
  /// The message is matched by the status name in it, so the match does not
  /// depend on the English words. The end of an action has a message with the
  /// name too ("... is no longer active"), so the end time is stored only when
  /// the status is on the character within ActivationWait (see MatchActivations).
  /// </summary>
  private void OnChatMessage(IHandleableChatMessage message)
  {
    // Free company announcements only (channel 69). Read from the Chat 2 history,
    // 7 Dec 2026: "executes the company action" and "is no longer active" are
    // both on 69 with no sender; the member is a link in the text. Channel 69
    // is a game channel, so a player who types an action name in chat does not
    // start a time. The low 7 bits of LogKind are the channel.
    int channel = (int)message.LogKind & 0x7F;
    if (channel != (int)XivChatType.FreeCompanyAnnouncement) return;

    string text = message.Message.TextValue;
    foreach ((uint id, string name) in FreeCompanyStatuses)
      if (text.Contains(name, StringComparison.Ordinal)) _activations.Add((id, DateTime.UtcNow, channel));
  }

  /// <summary>
  /// Stores the end time of each message whose status is on the character now,
  /// unless TM already has a later end time for that status.
  /// </summary>
  private void MatchActivations()
  {
    if (_activations.Count == 0) return;

    DateTime now = DateTime.UtcNow;
    HashSet<uint> active = ActiveStatusIds();
    if (CharacterKey is not { } key) return;
    if (!_configuration.FreeCompanyActionEnds.TryGetValue(key, out Dictionary<uint, DateTime>? ends)) ends = [];

    bool changed = false;
    for (int i = _activations.Count - 1; i >= 0; i--)
    {
      (uint id, DateTime at, int channel) = _activations[i];
      if (!active.Contains(id))
      {
        if (now - at > ActivationWait) _activations.RemoveAt(i);
        continue;
      }

      _activations.RemoveAt(i);

      // An end time that is still ahead is from the same action: keep it.
      if (ends.TryGetValue(id, out DateTime known) && known > now) continue;

      ends[id] = at + FreeCompanyActionLength;
      changed = true;
      _logger.Debug($"[Bonuses] Free company status {id} started {at:HH:mm:ss} UTC (channel {channel}), ends {ends[id]:HH:mm:ss} UTC");
    }

    if (!changed) return;
    _configuration.FreeCompanyActionEnds[key] = ends;
    _configuration.Save();
  }

  private HashSet<uint> ActiveStatusIds()
  {
    HashSet<uint> ids = [];
    BattleChara* player = Control.GetLocalPlayer();
    StatusManager* statuses = player == null ? null : player->GetStatusManager();
    if (statuses == null) return ids;

    for (int i = 0; i < StatusSlots; i++)
      if (statuses->Status[i].StatusId != 0) ids.Add(statuses->Status[i].StatusId);
    return ids;
  }

  /// <summary>
  /// Once a second, while the Free Company window is open, stores the end
  /// times of the free company actions. Without this, TM would store them only
  /// when the TM window is open at the same time.
  /// </summary>
  private void OnUpdate(IFramework framework)
  {
    long second = Environment.TickCount64 / 1000;
    if (second == _checkedSecond) return;
    _checkedSecond = second;

    MatchActivations();

    AgentFreeCompany* agent = AgentFreeCompany.Instance();
    if (agent != null && agent->IsAgentActive()) Read();
  }

  /// <summary>Food. Shown by the Food row, so left out here.</summary>
  private const uint WellFed = 48;

  /// <summary>
  /// Bonus statuses that the sheet does not mark as free company actions. From
  /// the Status sheet, read 6 Dec 2026.
  /// </summary>
  private static readonly HashSet<uint> BonusIds =
  [
    49,                     // Medicated
    45, 46,                 // Crafter's Grace, Gatherer's Grace
    1080, 1081, 1082, 1083, // Squadron manuals
    1078,                   // Priority Seal Allowance
    245,                    // Sanction
    1050,                   // EXP Bonus (mentor, new adventurer and returner parties)
    536, 537,               // Companion EXP Up
    1411,                   // Preferred World Bonus (the Road to 90)
    1461, 1463,             // Elemental Blessing: EXP, Damage (Eureka Elementals, "fairies")
    1583                    // Elemental EXP Up (Eureka, elemental level below 20)
  ];

  /// <summary>The game's status list has 30 slots. A fixed sweep, as FoodService reads it.</summary>
  private const int StatusSlots = 30;

  public List<ActiveBonus> Read()
  {
    List<ActiveBonus> bonuses = [];

    BattleChara* player = Control.GetLocalPlayer();
    if (player is null) return bonuses;

    StatusManager* statuses = player->GetStatusManager();
    if (statuses is null) return bonuses;

    // The Armoury Bonus first: it is not a status, so it has no place in the status order.
    if (Armoury() is { } armoury) bonuses.Add(armoury);

    var sheet = _dataManager.GetExcelSheet<StatusRow>();

    for (int i = 0; i < StatusSlots; i++)
    {
      uint id = statuses->Status[i].StatusId;
      if (id == 0 || id == WellFed) continue;
      if (!sheet.TryGetRow(id, out StatusRow row)) continue;
      if (!row.IsFcBuff && !BonusIds.Contains(id)) continue;

      // The same status can be in two slots. One row is enough.
      if (bonuses.Any((b) => b.StatusId == id)) continue;

      string name = row.Name.ExtractText();
      ushort param = statuses->Status[i].Param;
      if (row.IsFcBuff) name = RankedName(name, param);

      bonuses.Add(new ActiveBonus(id, name, row.Description.ExtractText(), row.IsFcBuff, param,
        NoEffect: id == SanctionStatus && !WearsSanctionGear(),
        RemainingSeconds: row.IsPermanent ? 0 : Math.Max(0, statuses->Status[i].RemainingTime),
        Progress: id == ElementalExpUp ? ElementalProgress() : null));
    }

    FillFreeCompanyTimes(bonuses);
    return bonuses;
  }

  public bool InFreeCompany()
  {
    BattleChara* player = Control.GetLocalPlayer();
    return player != null && !string.IsNullOrEmpty(((Character*)player)->FreeCompanyTagString);
  }

  /// <summary>A small difference between two readings of one end time. Not a new end.</summary>
  private const double EndTolerance = 5.0;

  /// <summary>
  /// The time left of the free company actions (Haven, 6 Dec 2026).
  ///
  /// The status slot holds a fixed 30 s for them, and the status bar shows no
  /// time. AgentFreeCompany.ActionTimeRemaining has the real time, but only
  /// while the Free Company window is open (probe "bonustime", 6 Dec 2026:
  /// zeros with the window closed; 8007 and 8010 with it open, 99 lower 98 s
  /// later). TimeRemainingAtUpdate[n] is seconds left at the last update, and
  /// TimeSinceUpdate is the seconds since that update.
  ///
  /// Value n is the n-th active action. The Actions tab, the agent and the
  /// status slots list the actions in the same order (seen 6 Dec 2026: The
  /// Heat of Battle III, then Reduced Rates II). TM stores each end time, so
  /// the time left also shows where the window is not available, for
  /// example in Eureka. With no stored end time, the row shows no time.
  /// </summary>
  private void FillFreeCompanyTimes(List<ActiveBonus> bonuses)
  {
    List<int> rows = [];
    for (int i = 0; i < bonuses.Count; i++)
      if (bonuses[i].FreeCompany) rows.Add(i);
    if (rows.Count == 0 || CharacterKey is not { } key) return;

    if (!_configuration.FreeCompanyActionEnds.TryGetValue(key, out Dictionary<uint, DateTime>? ends))
      ends = [];
    DateTime now = DateTime.UtcNow;

    // 1. Store the end times while the Free Company window fills them.
    AgentFreeCompany* agent = AgentFreeCompany.Instance();
    if (agent != null && agent->IsAgentActive())
    {
      var timer = agent->ActionTimeRemaining;
      int filled = 0;
      while (filled < timer.TimeRemainingAtUpdate.Length && timer.TimeRemainingAtUpdate[filled] > 0) filled++;

      // Only when each active action has one value: else the order is not certain.
      if (filled == rows.Count)
      {
        bool changed = false;
        for (int n = 0; n < filled; n++)
        {
          uint id = bonuses[rows[n]].StatusId;
          double left = (double)timer.TimeRemainingAtUpdate[n] - timer.TimeSinceUpdate;
          DateTime end = now.AddSeconds(Math.Max(0, left));
          if (ends.TryGetValue(id, out DateTime old) && Math.Abs((old - end).TotalSeconds) <= EndTolerance) continue;
          ends[id] = end;
          changed = true;
        }

        if (changed)
        {
          _configuration.FreeCompanyActionEnds[key] = ends;
          _configuration.Save();
        }
      }
    }

    // 2. The time left, from the stored end times.
    foreach (int index in rows)
    {
      if (!ends.TryGetValue(bonuses[index].StatusId, out DateTime end) || end <= now) continue;
      bonuses[index] = bonuses[index] with { RemainingSeconds = (float)(end - now).TotalSeconds };
    }
  }

  /// <summary>Keyed exactly as the playtime, achievement and hunting log readings are.</summary>
  private string? CharacterKey
  {
    get
    {
      if (!_playerState.IsLoaded) return null;

      string world = _playerState.HomeWorld.ValueNullable?.Name.ToString() ?? "Unknown";
      return $"{_playerState.CharacterName}@{world}";
    }
  }

  /// <summary>Elemental EXP Up: more elemental EXP while the elemental level is below 20.</summary>
  private const uint ElementalExpUp = 1583;

  /// <summary>
  /// The level where Elemental EXP Up stops, from its description ("lower than 20").
  /// Not PublicContentEureka.MaxElementalLevel: that is the level cap of the zone,
  /// 20 in Anemos and higher in the later zones.
  /// </summary>
  private const uint ElementalExpUpLevel = 20;

  /// <summary>
  /// "9/20": the elemental level of the ElementalExpUpLevel. From
  /// PublicContentEureka.GetCurrentLevel() (probe "bonustime", 6 Dec 2026:
  /// level 9 in Anemos). Null outside Eureka.
  /// </summary>
  private static string? ElementalProgress()
  {
    var eureka = (PublicContentEureka*)EventFramework.GetPublicContentDirectorByType(PublicContentDirectorType.Eureka);
    return eureka == null ? null : $"{eureka->GetCurrentLevel()}/{ElementalExpUpLevel}";
  }

  /// <summary>A row id for the Armoury Bonus that no Status row uses.</summary>
  public const uint ArmouryBonusId = uint.MaxValue;

  /// <summary>ClassJobCategory rows: Disciples of War, Disciples of Magic.</summary>
  private const uint DiscipleOfWar = 30;
  private const uint DiscipleOfMagic = 31;

  /// <summary>
  /// The Armoury Bonus, calculated. The game does not show it: MemoriaProbe
  /// "armoury" (6 Dec 2026) found no sign in the EXP bar text, the HUD arrays
  /// or the _Exp window between MCH 100 and SCH 44. So TM uses the rule on the
  /// FFXIV Wiki "Experience" page (read 6 Dec 2026): a combat class below the
  /// highest combat level gets +100% EXP up to the level cap minus 11, and
  /// +50% from the cap minus 10. Enemies and FATEs only. The rule is not
  /// confirmed in game.
  ///
  /// The real level, from ClassJobLevels: PlayerState.CurrentLevel is the
  /// synced level (Eureka read 70 on a level 100 job).
  /// </summary>
  private ActiveBonus? Armoury()
  {
    var state = FFXIVClientStructs.FFXIV.Client.Game.UI.PlayerState.Instance();
    if (state is null || !state->IsLoaded) return null;

    var jobs = _dataManager.GetExcelSheet<Lumina.Excel.Sheets.ClassJob>();
    if (!jobs.TryGetRow(state->CurrentClassJobId, out var job)) return null;
    if (job.ClassJobCategory.RowId is not (DiscipleOfWar or DiscipleOfMagic) || job.ExpArrayIndex < 0) return null;

    int level = state->ClassJobLevels[job.ExpArrayIndex];
    int highest = 0;
    foreach (var other in jobs)
    {
      if (other.ClassJobCategory.RowId is not (DiscipleOfWar or DiscipleOfMagic) || other.ExpArrayIndex < 0) continue;
      highest = Math.Max(highest, (int)state->ClassJobLevels[other.ExpArrayIndex]);
    }

    int cap = state->MaxLevel;
    if (level <= 0 || level >= highest || level >= cap) return null;

    ushort percent = level >= cap - 10 ? (ushort)50 : (ushort)100;
    string description =
      $"EXP from defeating enemies and from FATEs is increased by {percent}%. "
      + $"This job is level {level}, and your highest combat class or job is level {highest}.";

    return new ActiveBonus(ArmouryBonusId, "Armoury Bonus", description, false, percent, Calculated: true);
  }

  /// <summary>Sanction. It improves only gear that has a Sanction effect.</summary>
  private const uint SanctionStatus = 245;

  /// <summary>
  /// The ItemSpecialBonus row "Sanction: ". The item sheet marks every piece of
  /// gear that Sanction improves with it: 135 items, all Grand Company gear
  /// (Sergeant's weapons, Officer's armor, Elite and Captain's weapons). Read
  /// from the sheet on 6 Dec 2026.
  /// </summary>
  private const uint SanctionSpecialBonus = 4;

  private List<SanctionGear>? _sanctionGear;

  public string CurrentJob()
  {
    var state = FFXIVClientStructs.FFXIV.Client.Game.UI.PlayerState.Instance();
    if (state is null || state->CurrentClassJobId == 0) return "";

    // English, because ClassJobCategory's columns are named by the English
    // abbreviation whatever language the game runs in (as GearRewardService).
    return _dataManager.GetExcelSheet<Lumina.Excel.Sheets.ClassJob>(Dalamud.Game.ClientLanguage.English)
      .GetRowOrDefault(state->CurrentClassJobId)?.Abbreviation.ExtractText() ?? "";
  }

  /// <summary>Answers by category and job, so the reflection runs once per pair.</summary>
  private readonly Dictionary<(uint Category, string Job), bool> _wearable = [];

  public bool Wearable(SanctionGear gear, string job)
  {
    if (job.Length == 0) return true;
    if (_wearable.TryGetValue((gear.JobCategory, job), out bool known)) return known;

    bool fits = false;
    if (_dataManager.GetExcelSheet<Lumina.Excel.Sheets.ClassJobCategory>()
          .TryGetRow(gear.JobCategory, out var category))
    {
      object row = category;
      fits = row.GetType().GetProperty(job)?.GetValue(row) is true;
    }

    _wearable[(gear.JobCategory, job)] = fits;
    return fits;
  }

  public bool Owned(SanctionGear gear)
  {
    InventoryManager* manager = InventoryManager.Instance();
    if (manager is null) return false;

    // Normal quality and high quality, each with worn gear and the armoury chest.
    return manager->GetInventoryItemCount(gear.ItemId, false, true, true)
         + manager->GetInventoryItemCount(gear.ItemId, true, true, true) > 0;
  }

  public IReadOnlyList<SanctionGear> SanctionGearList()
  {
    if (_sanctionGear is not null) return _sanctionGear;

    var companies = _dataManager.GetExcelSheet<Lumina.Excel.Sheets.GrandCompany>();

    _sanctionGear = _dataManager.GetExcelSheet<Lumina.Excel.Sheets.Item>()
      .Where((item) => item.ItemSpecialBonus.RowId == SanctionSpecialBonus)
      .OrderBy((item) => item.LevelItem.RowId)
      .ThenBy((item) => item.GrandCompany.RowId)
      .ThenBy((item) => item.ItemUICategory.ValueNullable?.OrderMajor ?? 0)
      .ThenBy((item) => item.ItemUICategory.ValueNullable?.OrderMinor ?? 0)
      .ThenBy((item) => item.RowId)
      .Select((item) => new SanctionGear(
        item.Name.ExtractText(),
        item.GrandCompany.RowId,
        companies.TryGetRow(item.GrandCompany.RowId, out var company) ? company.Name.ExtractText() : "",
        item.LevelEquip,
        (int)item.LevelItem.RowId,
        item.ClassJobCategory.ValueNullable?.Name.ExtractText() ?? "",
        item.Icon,
        item.Rarity,
        item.RowId,
        item.ClassJobCategory.RowId))
      .ToList();

    return _sanctionGear;
  }

  /// <summary>Whether any worn piece has a Sanction effect.</summary>
  private bool WearsSanctionGear()
  {
    InventoryManager* manager = InventoryManager.Instance();
    if (manager is null) return false;

    InventoryContainer* worn = manager->GetInventoryContainer(InventoryType.EquippedItems);
    if (worn is null) return false;

    var items = _dataManager.GetExcelSheet<Lumina.Excel.Sheets.Item>();

    for (int i = 0; i < worn->Size; i++)
    {
      uint itemId = worn->Items[i].ItemId;
      if (itemId == 0) continue;
      if (items.TryGetRow(itemId, out var item) && item.ItemSpecialBonus.RowId == SanctionSpecialBonus) return true;
    }

    return false;
  }

  /// <summary>
  /// The free company action's name with its rank, as the game's free company
  /// actions list shows it ("The Heat of Battle III", Haven, 6 Dec 2026).
  ///
  /// The status has one name for all three ranks. The CompanyAction sheet has
  /// one row per rank, and each description states that rank's value ("by 15%").
  /// The status Param is the value of the active rank: The Heat of Battle read
  /// 15 (rank III is 15%) and Reduced Rates read 30 (rank II is 30%, rank III
  /// is 40%). So the rank is the row with the same base name whose description
  /// contains the Param. With no match, or more than one, the plain name stays.
  /// Some actions state no number ("That Which Binds Us", "fifteen minutes").
  /// </summary>
  private string RankedName(string name, ushort param)
  {
    if (param == 0) return name;

    Regex value = new($"(?<!\\d){param}(?!\\d)");
    List<string> matches = [];

    foreach (CompanyActionRow action in _dataManager.GetExcelSheet<CompanyActionRow>())
    {
      string actionName = action.Name.ExtractText();
      if (actionName != name && !actionName.StartsWith(name + " ", StringComparison.Ordinal)) continue;
      if (value.IsMatch(action.Description.ExtractText())) matches.Add(actionName);
    }

    return matches.Count == 1 ? matches[0] : name;
  }
}
