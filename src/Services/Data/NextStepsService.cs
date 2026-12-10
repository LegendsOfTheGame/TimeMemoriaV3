namespace TimeMemoria.Services;

public enum NextStepGoal { MainScenario, MentorTank, MentorHealer, Duty, Relic, JobQuest }

/// <summary>
/// One thing the character could do next. A suggestion: it carries facts only
/// (what it is, where, which level), never a rank or a judgement.
/// </summary>
/// <param name="QuestId">Quest row, or 0.</param>
/// <param name="DutyId">ContentFinderCondition row, or 0.</param>
public sealed record NextStep(NextStepGoal Goal, string Kind, string Title, string Expansion, string Meta, string Why, uint QuestId, uint DutyId, uint? ExpansionId);

public interface INextStepsService
{
  /// <summary>The steps now, at most 10. Main thread only: it reads game memory.</summary>
  IReadOnlyList<NextStep> GetSteps();
}

/// <summary>
/// The "Next Steps" list, shared with Pandora's Lunar Ledger. The rules come from
/// the ledger's planner-vue.js: one step for each goal, worked out from the quest
/// prerequisites in the game's sheets. The export carries the result, so both
/// show the same list. Read only.
/// </summary>

public sealed class NextStepsService(Configuration _configuration, IDataManager _dataManager, IClassJobProgressService _progress, IPluginLog _pluginLog) : INextStepsService
{
  private sealed record QuestInfo(
    uint RowId, string EnglishName, string DisplayName, uint ExpansionId, string ExpansionName,
    string EnglishSection, string EnglishCategory, string EnglishGenre, string GenreName, string PlaceName,
    uint Level, ushort SortKey, List<uint> Previous, List<uint> Locks, byte PreviousJoin,
    bool IsRepeatable, bool HasBeastTribe, bool HasFestival, uint GenreId);
  private sealed record DutyInfo(
    uint RowId, uint ContentRowId, string DisplayName, string EnglishName, string EnglishContentType, string DisplayContentType,
    ushort SortKey, uint ExpansionId, string ExpansionName, byte Level, bool HighEndDuty, uint UnlockCriteriaRowId);
  private sealed record QuestIndex(
    Dictionary<uint, QuestInfo> Quests, Dictionary<string, QuestInfo> ByEnglishName,
    Dictionary<uint, uint> DutyUnlock, List<uint> Openers, List<DutyInfo> Duties,
    Dictionary<string, string> JobByName);

  private static readonly string[] GrandCompanies = ["Maelstrom", "Twin Adder", "Immortal Flames"];
  private static readonly Dictionary<string, string> ClassJobMap = new()
  {
    ["Gladiator"] = "Paladin", ["Marauder"] = "Warrior", ["Conjurer"] = "White Mage",
    ["Arcanist"] = "Summoner", ["Pugilist"] = "Monk", ["Lancer"] = "Dragoon",
    ["Archer"] = "Bard", ["Rogue"] = "Ninja", ["Thaumaturge"] = "Black Mage"
  };
  private static readonly Dictionary<string, (string Name, string[] Stages)> RelicLines = new()
  {
    ["ZD"] = ("Zodiac Weapons", new[] { "Base Zodiac Weapons", "Zenith Zodiac Weapons", "Atma Zodiac Weapons", "Animus Zodiac Weapons", "Novus Zodiac Weapons", "Nexus Zodiac Weapons", "Zodiac Braves Weapons", "Zodiac Zeta Weapons" }),
    ["AN"] = ("Anima Weapons", new[] { "Animated Weapons", "Awoken Weapons", "Base Anima Weapons", "Hyperconductive Anima Weapons", "Reconditioned Anima Weapons", "Sharpened Anima Weapons", "Complete Anima Weapons", "Lux Anima Weapons" }),
    ["EU"] = ("Eurekan Weapons", new[] { "Antiquated Artifact Weapons (Stormblood)", "Eureka Artifact Weapons", "Eureka Artifact Weapons +1", "Eureka Artifact Weapons +2", "Anemos Weapons", "Pagos Weapons", "Pagos Weapons +1", "Elemental Weapons", "Elemental Weapons +1", "Elemental Weapons +2", "Pyros Weapons", "Hydatos Weapons", "Hydatos Weapons +1", "Base Eureka Weapons", "Eureka Weapons", "Physeos Weapons" }),
    ["RS"] = ("Resistance Weapons", new[] { "Base Resistance Weapons", "Augmented Resistance Weapons", "Recollection Weapons", "Law's Order Weapons", "Augmented Law's Order Weapons", "Blade's Weapons" }),
    ["MV"] = ("Manderville Weapons", new[] { "Base Manderville Weapons", "Amazing Manderville Weapons", "Majestic Manderville Weapons", "Mandervillous Weapons" }),
    ["PH"] = ("Phantom Weapons", new[] { "Phantom Weapons Penumbrae", "Phantom Weapons Umbrae", "Phantom Weapons Obscurum", "Phantom Weapons Eclipticum", "Phantom Weapons Occultum" })
  };
  private static readonly string[] RelicOrder = ["ZD", "AN", "EU", "RS", "MV", "PH"];

  private QuestIndex? _index;
  private IReadOnlyList<NextStep> _cached = [];
  private long _lastBuild;

  public IReadOnlyList<NextStep> GetSteps()
  {
    long now = Environment.TickCount64;
    if (now - _lastBuild < 5000) return _cached;
    _lastBuild = now;
    try
    {
      _index ??= BuildIndex();
      _cached = BuildSteps(_index);
    }
    catch (Exception ex)
    {
      _pluginLog.Error(ex, "[NextSteps] Failed to build next steps");
    }
    return _cached;
  }

  private QuestIndex BuildIndex()
  {
    var englishGenres = _dataManager.GetExcelSheet<Lumina.Excel.Sheets.JournalGenre>(Dalamud.Game.ClientLanguage.English);
    var englishCategories = _dataManager.GetExcelSheet<Lumina.Excel.Sheets.JournalCategory>(Dalamud.Game.ClientLanguage.English);
    var englishSections = _dataManager.GetExcelSheet<Lumina.Excel.Sheets.JournalSection>(Dalamud.Game.ClientLanguage.English);

    Dictionary<uint, string> englishGenre = [], englishCategory = [], englishSection = [];
    foreach (var g in englishGenres) englishGenre[g.RowId] = g.Name.ToString();
    foreach (var c in englishCategories) englishCategory[c.RowId] = c.Name.ToString();
    foreach (var s in englishSections) englishSection[s.RowId] = s.Name.ToString();
    Dictionary<uint, uint> categoryOfGenre = [], sectionOfCategory = [];
    foreach (var g in englishGenres) categoryOfGenre[g.RowId] = g.JournalCategory.RowId;
    foreach (var c in englishCategories) sectionOfCategory[c.RowId] = c.JournalSection.RowId;

    Dictionary<uint, string> localGenre = [], localPlace = [], localExpansion = [], localQuestName = [], englishQuestName = [];
    foreach (var g in _dataManager.GetExcelSheet<Lumina.Excel.Sheets.JournalGenre>()) localGenre[g.RowId] = g.Name.ToString();
    foreach (var p in _dataManager.GetExcelSheet<Lumina.Excel.Sheets.PlaceName>()) localPlace[p.RowId] = p.Name.ToString();
    foreach (var e in _dataManager.GetExcelSheet<Lumina.Excel.Sheets.ExVersion>()) localExpansion[e.RowId] = e.Name.ToString();
    foreach (var q in _dataManager.GetExcelSheet<Lumina.Excel.Sheets.Quest>()) localQuestName[q.RowId] = q.Name.ToString();

    string ExpansionName(uint id) => localExpansion.GetValueOrDefault(id, "") is { Length: > 0 } n ? n : id == 0 ? "A Realm Reborn" : "";

    Dictionary<uint, QuestInfo> quests = [];
    Dictionary<string, QuestInfo> byName = [];
    Dictionary<uint, uint> dutyUnlock = [];
    List<uint> openers = [];

    foreach (var q in _dataManager.GetExcelSheet<Lumina.Excel.Sheets.Quest>(Dalamud.Game.ClientLanguage.English))
    {
      if (q.RowId == 0) continue;
      string en = q.Name.ToString();
      englishQuestName[q.RowId] = en;
      List<uint> prev = [], locks = [];
      foreach (var p in q.PreviousQuest) if (p.RowId != 0) prev.Add(p.RowId);
      foreach (var l in q.QuestLock) if (l.RowId != 0) locks.Add(l.RowId);
      uint genreId = q.JournalGenre.RowId;
      uint categoryId = categoryOfGenre.GetValueOrDefault(genreId, 0u);
      uint sectionId = sectionOfCategory.GetValueOrDefault(categoryId, 0u);
      QuestInfo info = new(
        q.RowId, en, localQuestName.GetValueOrDefault(q.RowId, en), q.Expansion.RowId, ExpansionName(q.Expansion.RowId),
        englishSection.GetValueOrDefault(sectionId, ""), englishCategory.GetValueOrDefault(categoryId, ""),
        englishGenre.GetValueOrDefault(genreId, ""), localGenre.GetValueOrDefault(genreId, ""),
        localPlace.GetValueOrDefault(q.PlaceName.RowId, ""), q.ClassJobLevel.Count > 0 ? q.ClassJobLevel[0] : 0u,
        q.SortKey, prev, locks, q.PreviousQuestJoin, q.IsRepeatable, q.BeastTribe.RowId != 0, q.Festival.RowId != 0, genreId);
      quests[q.RowId] = info;
      byName.TryAdd(en, info);
      if (q.InstanceContentUnlock.RowId != 0) dutyUnlock[q.InstanceContentUnlock.RowId] = q.RowId;
      if (prev.Count == 0 && q.Expansion.RowId == 0 && info.Level == 1 && en.StartsWith("Coming to ", StringComparison.Ordinal))
        openers.Add(q.RowId);
    }

    Dictionary<uint, string> englishContentType = [], localContentType = [], localDutyName = [];
    foreach (var c in _dataManager.GetExcelSheet<Lumina.Excel.Sheets.ContentType>(Dalamud.Game.ClientLanguage.English)) englishContentType[c.RowId] = c.Name.ToString();
    foreach (var c in _dataManager.GetExcelSheet<Lumina.Excel.Sheets.ContentType>()) localContentType[c.RowId] = c.Name.ToString();
    foreach (var d in _dataManager.GetExcelSheet<Lumina.Excel.Sheets.ContentFinderCondition>()) localDutyName[d.RowId] = d.Name.ToString();

    List<DutyInfo> duties = [];
    foreach (var d in _dataManager.GetExcelSheet<Lumina.Excel.Sheets.ContentFinderCondition>(Dalamud.Game.ClientLanguage.English))
    {
      if (d.RowId == 0 || d.ContentLinkType != 1 || d.Content.RowId == 0 || d.Name.IsEmpty) continue;
      duties.Add(new DutyInfo(d.RowId, d.Content.RowId, localDutyName.GetValueOrDefault(d.RowId, d.Name.ToString()), d.Name.ToString(),
        englishContentType.GetValueOrDefault(d.ContentType.RowId, ""), localContentType.GetValueOrDefault(d.ContentType.RowId, englishContentType.GetValueOrDefault(d.ContentType.RowId, "")),
        d.SortKey, d.RequiredExVersion.RowId, ExpansionName(d.RequiredExVersion.RowId), d.ClassJobLevelRequired, d.HighEndDuty, d.UnlockCriteria.RowId));
    }

    Dictionary<string, string> jobByName = new(StringComparer.OrdinalIgnoreCase);
    foreach (var j in _dataManager.GetExcelSheet<Lumina.Excel.Sheets.ClassJob>(Dalamud.Game.ClientLanguage.English))
      if (!j.Name.IsEmpty) jobByName.TryAdd(j.Name.ToString(), j.Abbreviation.ToString());

    return new QuestIndex(quests, byName, dutyUnlock, openers, duties, jobByName);
  }

  /// <summary>GrandCompany sheet row (the order of GrandCompanies, from 1), or 0.</summary>
  private static unsafe int CurrentCompany()
  {
    var state = FFXIVClientStructs.FFXIV.Client.Game.UI.PlayerState.Instance();
    return state is null ? 0 : state->GrandCompany;
  }

  private static int CompareOrder(QuestInfo a, QuestInfo b)
  {
    int c = a.ExpansionId.CompareTo(b.ExpansionId);
    if (c != 0) return c;
    c = a.SortKey.CompareTo(b.SortKey);
    return c != 0 ? c : a.RowId.CompareTo(b.RowId);
  }

  /// <summary>Drops the game's private-use icon that some quest names start with.</summary>
  private static string Clean(string s) => s.TrimStart().TrimStart([.. s.Where((c) => char.GetUnicodeCategory(c) == UnicodeCategory.PrivateUse).Distinct()]).Trim();

  private List<NextStep> BuildSteps(QuestIndex index)
  {
    HashSet<uint> done = [];
    foreach (uint id in index.Quests.Keys)
      if (FFXIVClientStructs.FFXIV.Client.Game.QuestManager.IsQuestComplete(id)) done.Add(id);
    if (done.Count == 0) return [];

    HashSet<string> doneNames = [.. done.Where(index.Quests.ContainsKey).Select(id => index.Quests[id].EnglishName)];
    bool IsDone(uint id) => done.Contains(id) || (index.Quests.TryGetValue(id, out QuestInfo? q) && doneNames.Contains(q.EnglishName));
    HashSet<uint> openerSet = [.. index.Openers];
    bool startDone = index.Openers.Any(done.Contains);

    // The current company, not the first one joined: a player can transfer.
    string myGC = CurrentCompany() is >= 1 and <= 3 and var company ? GrandCompanies[company - 1] : "";

    bool OtherGC(QuestInfo r) => myGC.Length > 0
      && GrandCompanies.Any((gc) => gc != myGC && r.EnglishName.EndsWith($"({gc})", StringComparison.Ordinal));

    bool Available(QuestInfo r)
    {
      if (IsDone(r.RowId) || r.IsRepeatable || r.HasBeastTribe || r.HasFestival) return false;
      if (r.EnglishCategory is "Seasonal Events" or "Special Quests" || r.EnglishGenre == "Sephiroth Missions") return false;
      if (r.Locks.Any(done.Contains)) return false;
      if (startDone && openerSet.Contains(r.RowId)) return false;
      if (OtherGC(r)) return false;
      List<uint> p = [.. r.Previous.Where(index.Quests.ContainsKey)];
      if (p.Count == 0) return r.EnglishSection != "Class & Job Quests";
      return r.PreviousJoin == 2 ? p.Any(done.Contains) : p.All(done.Contains);
    }

    QuestInfo? NextStepTo(uint id)
    {
      HashSet<uint> seen = [];
      List<uint> stack = [id];
      QuestInfo? best = null;
      while (stack.Count > 0)
      {
        uint cur = stack[^1];
        stack.RemoveAt(stack.Count - 1);
        if (!index.Quests.TryGetValue(cur, out QuestInfo? q) || seen.Contains(cur) || done.Contains(cur)) continue;
        seen.Add(cur);
        List<uint> p = [.. q.Previous.Where(x => index.Quests.ContainsKey(x) && !done.Contains(x))];
        if (p.Count == 0)
        {
          if (best == null || CompareOrder(q, best) < 0) best = q;
        }
        else stack.AddRange(p);
      }
      return best;
    }

    List<ClassJobProgress> progress = _progress.GetProgress();
    int RoleLevel(string role) => progress.Where(p => p.Role == role && p.IsUnlocked).Select(p => p.Level).DefaultIfEmpty(0).Max();
    int combatLevel = progress.Where(p => p.Role is "Tank" or "Healer" or "DPS" && p.IsUnlocked && !p.IsLimitedJob).Select(p => p.Level).DefaultIfEmpty(0).Max();
    int tankLevel = RoleLevel("Tank");
    int healerLevel = RoleLevel("Healer");

    NextStep QuestStep(NextStepGoal goal, string kind, QuestInfo r, int level, string label)
    {
      string why = level < r.Level ? $"Needs Lv {r.Level}. {label} is {level}." : $"Level {r.Level} reached.";
      string meta = string.Join(" · ", new[] { r.GenreName, r.PlaceName, $"Lv {r.Level}" }.Where(s => !String.IsNullOrEmpty(s)));
      return new NextStep(goal, kind, Clean(r.DisplayName), r.ExpansionName, meta, why, r.RowId, 0, r.ExpansionId);
    }

    ClassJobProgress? JobForGenre(string genre)
    {
      string name = genre.EndsWith(" Quests", StringComparison.Ordinal) ? genre[..^" Quests".Length] : genre;
      return index.JobByName.TryGetValue(ClassJobMap.GetValueOrDefault(name, name), out string? abbreviation)
        ? progress.FirstOrDefault((p) => p.EnglishAbbreviation == abbreviation)
        : null;
    }

    List<QuestInfo> available = [.. index.Quests.Values.Where(Available).OrderBy(q => q.ExpansionId).ThenBy(q => q.SortKey).ThenBy(q => q.RowId)];
    List<NextStep> steps = [];
    bool Hidden(NextStepGoal g) => _configuration.HiddenNextSteps.Contains(g);
    void Add(NextStep s) { if (steps.Count < 10) steps.Add(s); }

    if (!Hidden(NextStepGoal.MainScenario))
    {
      QuestInfo? msq = available.Where(r => r.EnglishSection.StartsWith("Main Scenario", StringComparison.Ordinal)).FirstOrDefault();
      if (msq != null) Add(QuestStep(NextStepGoal.MainScenario, "Main Scenario", msq, combatLevel, "Combat job"));
    }

    if (!Hidden(NextStepGoal.MentorTank))
    {
      if (index.ByEnglishName.TryGetValue("Dreams of a New Day", out QuestInfo? target) && !IsDone(target.RowId))
      {
        QuestInfo? s = NextStepTo(target.RowId);
        if (s != null) Add(QuestStep(NextStepGoal.MentorTank, "Battle Mentor: tank role quests", s, tankLevel, "Tank"));
      }
    }
    if (!Hidden(NextStepGoal.MentorHealer))
    {
      if (index.ByEnglishName.TryGetValue("An Antidote for Anarchy", out QuestInfo? target) && !IsDone(target.RowId))
      {
        QuestInfo? s = NextStepTo(target.RowId);
        if (s != null) Add(QuestStep(NextStepGoal.MentorHealer, "Battle Mentor: healer role quests", s, healerLevel, "Healer"));
      }
    }

    List<DutyInfo> readyDuties = [];
    if (!Hidden(NextStepGoal.Duty))
    {
      foreach (DutyInfo d in index.Duties)
      {
        if (d.HighEndDuty) continue;
        if (d.EnglishContentType is not ("Dungeons" or "Trials" or "Raids" or "Guildhests")) continue;
        // The Hall of the Novice block does not hold its clears reliably (see dutiesDone in the export).
        if (d.ContentRowId / 1000 == 15) continue;
        if (Regex.IsMatch(d.EnglishName, @"\((Extreme|Savage|Unreal|Ultimate)\)|Minstrel's Ballad")) continue;
        if (FFXIVClientStructs.FFXIV.Client.Game.UI.UIState.IsInstanceContentCompleted(d.ContentRowId)) continue;
        uint unlockQuest;
        if (d.UnlockCriteriaRowId >= 65536 && d.UnlockCriteriaRowId < 131072) unlockQuest = d.UnlockCriteriaRowId;
        else if (!index.DutyUnlock.TryGetValue(d.ContentRowId, out unlockQuest)) continue;
        if (!done.Contains(unlockQuest)) continue;
        readyDuties.Add(d);
      }
      readyDuties.Sort((a, b) =>
      {
        int c = a.ExpansionId.CompareTo(b.ExpansionId);
        if (c != 0) return c;
        c = a.SortKey.CompareTo(b.SortKey);
        return c != 0 ? c : a.RowId.CompareTo(b.RowId);
      });
    }

    NextStep DutyStep(DutyInfo d) => new(
      NextStepGoal.Duty, "Duties", Clean(d.DisplayName), d.ExpansionName,
      string.Join(" · ", new[] { d.DisplayContentType, $"Lv {d.Level}" }.Where(s => !String.IsNullOrEmpty(s))),
      "Unlock quest done. Not cleared yet.", 0, d.RowId, d.ExpansionId);
    if (readyDuties.Count > 0) Add(DutyStep(readyDuties[0]));

    if (!Hidden(NextStepGoal.Relic))
    {
      Dictionary<(string Line, string Job), int> held = LedgerExportService.HeldRelics();
      foreach (string code in RelicOrder)
      {
        if (!RelicLines.TryGetValue(code, out var line)) continue;
        var candidates = held.Where(kv => kv.Key.Line == code && kv.Value + 1 < line.Stages.Length)
          .OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key.Job, StringComparer.Ordinal).ToList();
        if (candidates.Count == 0) continue;
        var best = candidates[0];
        string job = best.Key.Job;
        int stage = best.Value;
        Add(new NextStep(NextStepGoal.Relic, $"Relic: {line.Name}", line.Stages[stage + 1], "",
          $"{job} - now {line.Stages[stage]}", "The next stage after the one you hold.", 0, 0, null));
      }
    }

    List<QuestInfo> jobLines = [];
    if (!Hidden(NextStepGoal.JobQuest))
    {
      Dictionary<string, QuestInfo> perJob = [];
      foreach (QuestInfo r in available.Where(r => r.EnglishSection == "Class & Job Quests"))
        perJob.TryAdd(r.EnglishGenre, r);

      foreach (string genre in perJob.Keys)
      {
        if (JobForGenre(genre) is not { IsUnlocked: true } found) continue;
        int lv = found.Level;
        QuestInfo? want = index.Quests.Values
          .Where(r => r.EnglishGenre == genre && !IsDone(r.RowId) && !r.IsRepeatable && r.Level <= lv)
          .OrderBy(r => r.ExpansionId).ThenBy(r => r.SortKey).ThenBy(r => r.RowId).FirstOrDefault();
        if (want != null) jobLines.Add(NextStepTo(want.RowId) ?? want);
      }
      jobLines = [.. jobLines.DistinctBy((q) => q.RowId)];
      jobLines.Sort(CompareOrder);
    }

    NextStep JobStep(QuestInfo r)
    {
      ClassJobProgress? found = JobForGenre(r.EnglishGenre);
      string label = found?.Name ?? r.GenreName;
      return QuestStep(NextStepGoal.JobQuest, $"Job quests: {label}", r, found?.Level ?? 0, label);
    }

    if (jobLines.Count > 0) Add(JobStep(jobLines[0]));

    for (int i = 1; i < readyDuties.Count && i < 3; i++) Add(DutyStep(readyDuties[i]));
    for (int i = 1; i < jobLines.Count; i++)
    {
      if (steps.Count >= 10) break;
      Add(JobStep(jobLines[i]));
    }

    return steps.Take(10).ToList();
  }
}
