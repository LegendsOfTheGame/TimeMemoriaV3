namespace TimeMemoria.Services;

public interface IDataService : IHostedService
{
  QuestData QuestData { get; }

  /// <summary>The tree before per-character filtering. Same for every character.</summary>
  QuestData RawQuestData { get; }
  string LevequestsTitle { get; }
  string OtherQuestsTitle { get; }
  event System.Action? OnReset;
  void Reset();
  bool IsQuestComplete(Types.Quest quest);
  /// <summary>Leves only: the player holds this leve right now.</summary>
  bool IsLeveAccepted(Types.Quest quest);
  /// <summary>Delivery leves only: the bags and armoury chest hold what one turn-in needs.</summary>
  bool HasLeveItems(Types.Quest quest);
  /// <summary>
  /// Recounts the tree's totals, at most once every few seconds. Pass
  /// <paramref name="force"/> when someone is about to read the result.
  /// </summary>
  void UpdateQuestData(bool force = false);
  IReadOnlyList<ExpansionProgress> ExpansionProgress { get; }
  IReadOnlyList<CategoryProgress> CategoryProgress { get; }
  IReadOnlyList<ExpansionProgress> MsqProgress { get; }
  List<(Types.Quest Quest, string Path)> Search(string query, int limit = 200);
  Types.Quest? FindOldestIncomplete(out string expansion, out string category);

  /// <summary>
  /// The oldest quests still outstanding, earliest patch first and lowest level
  /// breaking ties — at most ten of them. Index 0 is exactly what
  /// <see cref="FindOldestIncomplete"/> returns.
  ///
  /// A property rather than a method taking a count, because a count parameter
  /// would promise an answer for any N. This is a cache filled by the same walk
  /// that recounts the tree, and it holds ten; anything larger would need a
  /// second walk on demand. Naming what is actually cached is the honest shape.
  /// </summary>
  IReadOnlyList<OldestQuest> OldestIncomplete { get; }

  /// <summary>
  /// Every incomplete quest under one expansion (0 = A Realm Reborn, matching
  /// <see cref="Types.Quest.ExpansionId"/>), unfiltered — no job-quest or
  /// levequest exclusion, since "all of it" is the point of asking. Walks the
  /// same <see cref="QuestData"/> tree the panels already read, so it can
  /// never disagree with what the category breakdown shows.
  /// </summary>
  List<Types.Quest> IncompleteByExpansion(uint expansionId);
}

public class DataService(ILogger _logger, Configuration _configuration, IDataManager _dataManager, IClientState _clientState, IQuestPatchService _questPatch, IFestivalService _festivals) : IDataService
{
  public event System.Action? OnReset;
  public QuestData RawQuestData { get; private set; } = new();
  public QuestData QuestData { get; private set; } = new();

  /// <summary>
  /// Completion per expansion, refreshed by the same tree walk that updates the
  /// categories so it costs no additional traversal.
  /// </summary>
  public IReadOnlyList<ExpansionProgress> ExpansionProgress => _expansionProgress;

  /// <summary>The same quests grouped by journal section rather than expansion.</summary>
  public IReadOnlyList<CategoryProgress> CategoryProgress => _categoryProgress;

  /// <summary>
  /// Main Scenario completion per expansion. Read off the tree rather than
  /// tallied separately -- the tree is already nested under expansion, so each
  /// one carries its own Main Scenario section with counts on it.
  /// </summary>
  public IReadOnlyList<ExpansionProgress> MsqProgress
  {
    get
    {
      List<ExpansionProgress> result = [];

      foreach (QuestData expansion in QuestData.Categories)
      {
        QuestData? msq = expansion.Categories.FirstOrDefault((c) => c.EnglishTitle == "Main Scenario");
        if (msq is null) continue;

        result.Add(new ExpansionProgress
        {
          Id = expansion.SortKey,
          Name = expansion.Title,
          NumComplete = (int)msq.NumComplete,
          Total = (int)msq.Total
        });
      }

      return result;
    }
  }

  private readonly List<ExpansionProgress> _expansionProgress = [];
  private readonly Dictionary<uint, int[]> _expansionTally = [];

  private readonly List<CategoryProgress> _categoryProgress = [];
  private readonly Dictionary<string, int[]> _categoryTally = [];
  private readonly Dictionary<string, string> _categoryNames = [];

  /// <summary>
  /// Sections the player can choose to leave out of the totals. Kept as English
  /// names so the setting survives a language change.
  /// </summary>
  private const string LevequestsSection = "Levequests";
  private const string OtherQuestsSection = "Other Quests";

  private bool IsExcluded(string englishSection)
    => (englishSection == LevequestsSection && _configuration.ExcludeLevequests)
    || (englishSection == OtherQuestsSection && _configuration.ExcludeOtherQuests);
  private string _startArea = "";
  private string _grandCompany = "";
  private List<uint> _startClass = [];

  private readonly List<uint> _gridaniaStartQuests = [
    65621, 65659, 65660, 65564, 65737, 65981, 65664, 69390, 65711, 65661, 69391,
    65665, 65712, 65912, 65913, 65915, 65916, 65917, 65920, 65923, 65697, 65982,
    65983, 65984, 65985, 66043, 65575, 65537, 65568, 65570, 65573, 65756, 65708,
    65663, 65666, 65596, 65914
  ];

  private readonly List<uint> _gridaniaStartLeves = [
    546
  ];

  private readonly List<uint> _limsaStartQuests = [
    65644, 65645, 65998, 65999, 66079, 66001, 66002, 66003, 66004, 66005, 65933,
    65938, 65939, 65942, 65948, 65951, 65949, 65950, 66225, 66080, 66226, 66081,
    66082, 65643, 65647, 65648, 65658, 66199, 66229, 66008, 66006, 66009, 66010,
    65936, 65937, 66011, 66012, 66013, 66022, 66014, 66015, 65595, 65941
  ];

  private readonly List<uint> _limsaStartLeves = [
    556
  ];

  private readonly List<uint> _uldahStartQuests = [
    66104, 66105, 66106, 66131, 66207, 66086, 65839, 65842, 69388, 65843, 65856,
    66159, 65864, 66039, 65865, 65866, 65867, 69389, 65868, 65869, 65870, 65872,
    66164, 66087, 66177, 66088, 66064, 66209, 66130, 65925, 65926, 66223, 65594,
    65877, 66040, 66042, 65878, 66041, 65857, 65840, 65858, 65924, 65844, 65862,
    66067, 66066, 66109
  ];

  private readonly List<uint> _uldahStartLeves = [
    566
  ];

  private readonly List<uint> _twinAdderQuests = [66216, 66219, 66236, 66641, 67063, 67099, 67925];
  private readonly List<uint> _maelstromQuests = [66217, 66220, 66237, 66640, 67064, 67100, 67926];
  private readonly List<uint> _immortalFlamesQuests = [66218, 66221, 66238, 66642, 67065, 67101, 67927];

  /// <summary>
  /// "Shadows Uncast" and "Gilding the Bilious", by GrandCompany sheet row
  /// (1 Maelstrom, 2 Twin Adder, 3 Immortal Flames). Not in the lists above,
  /// because a player who transfers can do them in each company, so they stay
  /// in the totals. Only the suggestions leave out the other companies' copies.
  /// </summary>
  private static readonly Dictionary<uint, byte> CompanyRankQuests = new()
  {
    [66664] = 1, [66665] = 2, [66666] = 3,
    [66667] = 1, [66668] = 2, [66669] = 3,
  };

  private readonly List<uint> _arrShenanigansAdded = [];
  private readonly List<List<uint>> _arrShenanigans = [
    [65621, 65659, 65660], [65644, 65645], [66104, 66105, 66106], [65664, 69390], [65842, 69388],
    [65661, 69391], [65867, 69389], [65781, 66211], [66244, 69392], [66253, 69393], [66254, 69394],
    [66262, 69395], [66269, 69396], [66270, 69397], [66276, 69398], [66320, 69399], [66321, 69400],
    [66355, 69401], [66375, 69402], [66408, 69403], [66453, 69404], [66473, 69405], [66504, 69406],
    [66539, 69407], [66572, 70057], [66579, 69408], [66672, 69409], [66060, 70058], [66712, 69410],
    [66714, 69411], [66716, 69412], [66724, 69413], [66729, 69414], [66881, 69415], [66884, 69416],
    [66886, 69417], [66889, 69418], [66980, 69419], [66981, 69420], [66988, 69421], [65615, 69422],
    [65617, 69423], [65903, 69424], [65955, 70127], [66735, 67245], [67823, 66097], [66552, 67089],
    [65821, 65789], [65797, 65824], [66069, 66068], [66091, 66234], [65847, 65846], [65850, 65851],
    [65668, 65559], [65571, 65679], [65667, 65557], [65669, 65558], [65683, 65627], [65881, 65880],
    [65884, 65885], [65988, 65989], [65993, 65992], [68753, 69569]
  ];

  private readonly List<List<uint>> _furtherArrShenanigans = [
    [66700, 66704, 66708], [66701, 66705, 66709],
    [66702, 66706, 66710], [66699, 66703, 66707]
  ];

  private readonly List<List<uint>> _exlusiveQuests = [
    [67001, 67002, 67003], // ARR "Call of the Wild" Tribal Alliance Quests
    [69256, 69257], // YorHa "Heads or Tails"
    [69336, 69337], // Qitari "The First Stela"
    [69338, 69339], // Qitari "The Second Stela"
    [69340, 69341], // Qitari "The Third Stela"
    [66968, 66969, 66970], // An Ill-conceived Venture
    [66957, 68553], // A Self-Improving Man | If I Had a Glamour
    [66958, 68554], // Submission Impossible | Absolutely Glamourous
    [65603, 65670], // School of Hard Nocks (Retired) | Training with Leih
  ];

  // 71000, 71001, 71003, 71004 (Starlight and All Saints' Wake 2026) used to be
  // hand-hidden here as future content -- dropped now that SeasonalAvailability
  // derives that from Quest.Festival for every seasonal quest, not just the
  // ones someone remembered to list. That also fixes 71002 (Keyward Bound),
  // which nobody had added and which showed as an outstanding quest for
  // content that does not exist yet. See festival-gate-design.md.
  private readonly HashSet<uint> _retiredQuests = [
    65603, 65616, 65692, 65695, 65732, 65734, 65841, 65860, 65863, 65871, 65910,
    65918, 65934, 65940, 66000, 66023, 66033, 66034, 66288, 66351, 66352, 66356,
    66383, 66390, 66407, 66413, 66417, 66432, 66461, 66462, 66490, 66507, 66510,
    66575, 66578, 66582, 66713, 66715, 66717, 66718, 66719, 66720, 66721, 66722,
    66723, 66885, 66887, 66890, 66891, 66893, 66964, 66965, 66985, 66986, 66987,
    66990, 66991, 67097, 67098, 67635, 67653, 67752, 67819, 67870, 68629, 68727,
    69296, 69377, 69508, 69578
  ];

  private readonly List<uint> _retiredLeves = [
    // Actually retired Leves
    502, 519, 542, 544,
    // Leves that have no english translation in the sheets and are probably unused
    508, 514, 525, 531, 552, 554, 562, 564, 582, 597, 822, 827, 832,
  ];

  public string LevequestsTitle { get; private set; } = "";
  public string OtherQuestsTitle { get; private set; } = "";

  public Task StartAsync(CancellationToken cancellationToken)
  {
    Stopwatch phaseTimer = Stopwatch.StartNew();

    _clientState.Login += Reset;

    ClientLanguage lang = _clientState.ClientLanguage;
    _logger.Debug($"[DataService] Entered StartAsync, client state ready at +{phaseTimer.ElapsedMilliseconds}ms");

    // First Excel access of the plugin's life. Lumina opens and parses the game's
    // data files here, so this measures that rather than the loop itself.
    Lumina.Excel.ExcelSheet<JournalCategory> firstSheet = _dataManager.GetExcelSheet<JournalCategory>(ClientLanguage.English);
    _logger.Debug($"[DataService] First Excel sheet available at +{phaseTimer.ElapsedMilliseconds}ms");

    List<uint> sidequestCategories = [];
    foreach (JournalCategory journalCategory in firstSheet)
    {
      if (journalCategory.Name.ToString().Contains("Sidequests"))
      {
        sidequestCategories.Add(journalCategory.RowId);
      }
    }

    _logger.Debug($"[DataService] Sidequest categories scanned at +{phaseTimer.ElapsedMilliseconds}ms");

    Stopwatch buildTimer = Stopwatch.StartNew();

    // Each of the loops below filters a whole sheet by a single key. Doing that
    // inside the loop is O(categories x rows); grouping once up front is O(rows).
    Lumina.Excel.ExcelSheet<JournalCategory> englishCategories = _dataManager.GetExcelSheet<JournalCategory>(ClientLanguage.English);
    Lumina.Excel.ExcelSheet<JournalGenre> englishGenres = _dataManager.GetExcelSheet<JournalGenre>(ClientLanguage.English);

    Dictionary<uint, List<JournalGenre>> genresByCategory = [];
    foreach (JournalGenre genre in _dataManager.GetExcelSheet<JournalGenre>(lang))
    {
      if (!genresByCategory.TryGetValue(genre.JournalCategory.RowId, out List<JournalGenre>? genreList))
        genresByCategory[genre.JournalCategory.RowId] = genreList = [];
      genreList.Add(genre);
    }

    Dictionary<uint, List<Lumina.Excel.Sheets.Quest>> questsByGenre = [];
    foreach (Lumina.Excel.Sheets.Quest q in _dataManager.GetExcelSheet<Lumina.Excel.Sheets.Quest>(lang))
    {
      if (q.Name.IsEmpty) continue;
      if (!questsByGenre.TryGetValue(q.JournalGenre.RowId, out List<Lumina.Excel.Sheets.Quest>? questList))
        questsByGenre[q.JournalGenre.RowId] = questList = [];
      questList.Add(q);
    }

    Dictionary<uint, List<Leve>> levesByGenre = [];
    foreach (Leve l in _dataManager.GetExcelSheet<Leve>(lang))
    {
      if (l.Name.IsEmpty) continue;
      if (!levesByGenre.TryGetValue(l.JournalGenre.RowId, out List<Leve>? leveList))
        levesByGenre[l.JournalGenre.RowId] = leveList = [];
      leveList.Add(l);
    }

    _logger.Debug($"[DataService] Sheets grouped in {buildTimer.ElapsedMilliseconds}ms");

    JournalSection otherQuests = _dataManager.GetExcelSheet<JournalSection>(ClientLanguage.English).FirstOrNull(r => r.Name == "Other Quests") ?? throw new Exception("Missing 'Other Quests'.");
    string defaultMainCategory = _dataManager.GetExcelSheet<JournalSection>(lang).First(r => r.RowId == otherQuests.RowId).Name.ToString();
    string defaultMainCategoryEnglish = otherQuests.Name.ToString();

    foreach (JournalCategory journalCategory in _dataManager.GetExcelSheet<JournalCategory>(lang))
    {
      bool isSidequestCategory = sidequestCategories.Contains(journalCategory.RowId);
      string mainCategory = TrimJournalSection(journalCategory.JournalSection.ValueNullable?.Name.ToString() ?? defaultMainCategory);
      string englishMainCategory = TrimJournalSection(englishCategories.GetRow(journalCategory.RowId).JournalSection.ValueNullable?.Name.ToString() ?? defaultMainCategoryEnglish);
      string subCategory = journalCategory.Name.ToString();
      string englishSubCategory = englishCategories.GetRow(journalCategory.RowId).Name.ToString();

      if (englishMainCategory == "Levequests") LevequestsTitle = mainCategory;
      if (englishMainCategory == "Other Quests") OtherQuestsTitle = mainCategory;

      foreach (JournalGenre journalGenre in genresByCategory.GetValueOrDefault(journalCategory.RowId, []))
      {
        if (journalGenre.RowId == 0) subCategory = "Quasi-Quests";
        string section = journalGenre.Name.ToString();

        foreach (Lumina.Excel.Sheets.Quest quest in questsByGenre.GetValueOrDefault(journalGenre.RowId, []))
        {
          if (isSidequestCategory) section = quest.PlaceName.Value.Name.ToString();

          string? start = null;
          if (_gridaniaStartQuests.Contains(quest.RowId)) start = "Gridania";
          if (_limsaStartQuests.Contains(quest.RowId)) start = "Limsa Lominsa";
          if (_uldahStartQuests.Contains(quest.RowId)) start = "Ul'dah";

          // Call of the Sea. Gridania and Limsa Lominsa starts share this quest, Ul'dah has its own.
          if (quest.RowId == 66210) start = "Gridania & Limsa Lominsa";

          string? gc = null;
          if (_twinAdderQuests.Contains(quest.RowId)) gc = "Order of the Twin Adder";
          if (_maelstromQuests.Contains(quest.RowId)) gc = "Maelstrom";
          if (_immortalFlamesQuests.Contains(quest.RowId)) gc = "Immortal Flames";

          List<uint> ids = [quest.RowId];
          if (quest.Expansion.RowId == 0)
          {
            foreach (List<uint> _ids in _arrShenanigans)
            {
              if (_ids.Contains(quest.RowId))
              {
                if (_arrShenanigansAdded.Contains(quest.RowId) || quest.JournalGenre.RowId == 0) goto SkipQuest;
                ids = _ids;
                _ids.ForEach(_arrShenanigansAdded.Add);
              }
            }
            foreach (List<uint> _ids in _furtherArrShenanigans)
            {
              if (_ids.Contains(quest.RowId)) ids = _ids;
            }
          }

          AddQuest(ExpansionOf(quest.Expansion.RowId, lang), (mainCategory, englishMainCategory), (subCategory, englishSubCategory), section, new()
          {
            Title = quest.Name.ToString(),
            Ids = ids,
            Area = quest.PlaceName.Value.Name.ToString(),
            // ClassJobLevel[0] alone reads 1 for Allied Society dailies and
            // similar quests that gate on something other than job level —
            // the game adds QuestLevelOffset on top to get the level it
            // actually displays (confirmed against "In Case of Emergency"
            // [67103]: raw 1 + offset 15 = the Lv. 16 shown in its accept
            // dialog). Offset is 0 for ordinary quests, so this is additive.
            Level = quest.ClassJobLevel[0] + quest.QuestLevelOffset,
            SortKey = quest.SortKey,
            Gc = gc,
            Start = start,
            ExpansionId = quest.Expansion.RowId,
            FestivalId = quest.Festival.RowId,
          }, sortKey: isSidequestCategory ? quest.PlaceName.RowId : 0);

        SkipQuest:
          continue;
        }

        // Leve folders take the game's genre name — "Weaver Levequests" — not
        // the category's, which names some crafts by trade instead of job
        // ("Clothcrafting Leves"). Every leve category holds one genre except
        // Company Leves, which holds one per Grand Company; that one keeps the
        // category name, so renaming never splits a folder.
        (string, string) leveFolder =
          genresByCategory[journalCategory.RowId].Count((g) => levesByGenre.ContainsKey(g.RowId)) == 1
            ? (journalGenre.Name.ToString(), englishGenres.GetRow(journalGenre.RowId).Name.ToString())
            : (subCategory, englishSubCategory);

        foreach (Leve leve in levesByGenre.GetValueOrDefault(journalGenre.RowId, []))
        {
          section = leve.PlaceNameStart.Value.Name.ToString();

          string? start = null;
          if (_gridaniaStartLeves.Contains(leve.RowId)) start = "Gridania";
          if (_limsaStartLeves.Contains(leve.RowId)) start = "Limsa Lominsa";
          if (_uldahStartLeves.Contains(leve.RowId)) start = "Ul'dah";

          if (_retiredLeves.Contains(leve.RowId)) continue;

          // Delivery leves (tradecraft and fisher) point at a CraftLeve row.
          // Its Repeats column is how many extra hand-ins the leve allows:
          // 2 on every Charity and Sincerity leve, 5 on their Heavensward
          // "(L)" versions, 0 on everything else — checked against the wiki's
          // plate category for every leve on 14 Oct 2026, no exceptions.
          bool isDelivery = leve.DataId.TryGetValue<CraftLeve>(out CraftLeve craftLeve);
          int turnIns = isDelivery ? craftLeve.Repeats + 1 : 1;

          // The sheet has fixed item slots; unused ones read item 0.
          List<Types.LeveItem> requiredItems = [];
          if (isDelivery)
          {
            for (int i = 0; i < craftLeve.Item.Count; i++)
            {
              if (craftLeve.Item[i].RowId == 0 || craftLeve.ItemCount[i] == 0) continue;
              requiredItems.Add(new(craftLeve.Item[i].RowId, craftLeve.ItemCount[i], craftLeve.Item[i].Value.Name.ToString()));
            }
          }

          // Crafting and gathering leves belong to one job, which
          // LeveAssignmentType names in full. Battlecraft and Grand Company
          // leves name a guild or company there instead, so the class/job
          // category ("Disciples of War or Magic") is the honest answer.
          string job = isDelivery || leve.DataId.Is<GatheringLeve>()
            ? leve.LeveAssignmentType.Value.Name.ToString()
            : leve.ClassJobCategory.Value.Name.ToString();

          AddQuest(ExpansionOf(ExpansionFromLevel(leve.ClassJobLevel), lang), (mainCategory, englishMainCategory), leveFolder, section, new()
          {
            Title = leve.Name.ToString(),
            Ids = [leve.RowId],
            Area = leve.PlaceNameStart.Value.Name.ToString(),
            Level = leve.ClassJobLevel,
            SortKey = leve.RowId,
            Start = start,
            ExpansionId = ExpansionFromLevel(leve.ClassJobLevel),
            IsLeve = true,
            Job = job,
            TurnIns = turnIns,
            RequiredItems = requiredItems
          }, leve.PlaceNameStart.RowId);
        }
      }
    }

    // Expansions sit at the top of the tree now, ordered by release.
    RawQuestData.Categories.Sort((a, b) => a.SortKey.CompareTo(b.SortKey));

    List<string> mainCategoryOrder = ["Main Scenario", "Chronicles of a New Era", "Sidequests", "Allied Society Quests", "Class & Job Quests", "Other Quests", "Levequests"];
    List<string> tribeOrder = [.. _dataManager.GetExcelSheet<BeastTribe>(ClientLanguage.English).Select((r) => r.NameRelation.ToString()).ToList(), "Intersocietal"];

    foreach (QuestData expansion in RawQuestData.Categories)
    {
      expansion.Categories.Sort((a, b) =>
      {
        int ia = mainCategoryOrder.IndexOf(a.EnglishTitle);
        int ib = mainCategoryOrder.IndexOf(b.EnglishTitle);
        if (ia < 0) ia = int.MaxValue;
        if (ib < 0) ib = int.MaxValue;
        if (ia != ib) return ia.CompareTo(ib);
        return string.Compare(a.EnglishTitle, b.EnglishTitle, StringComparison.OrdinalIgnoreCase);
      });

      foreach (QuestData questData in expansion.Categories)
      {
        if (questData.EnglishTitle == "Allied Society Quests")
        {
          questData.Categories.Sort((a, b) =>
          {
            string fa = a.EnglishTitle.Split(' ')[0];
            string fb = b.EnglishTitle.Split(' ')[0];
            int ia = tribeOrder.FindIndex(t => t.Contains(fa, StringComparison.OrdinalIgnoreCase));
            int ib = tribeOrder.FindIndex(t => t.Contains(fb, StringComparison.OrdinalIgnoreCase));
            if (ia < 0) ia = int.MaxValue;
            if (ib < 0) ib = int.MaxValue;
            if (ia != ib) return ia.CompareTo(ib);
            return string.Compare(a.EnglishTitle, b.EnglishTitle, StringComparison.OrdinalIgnoreCase);
          });
        }

        foreach (QuestData c1 in questData.Categories)
        {
          c1.Categories.Sort((a, b) => a.SortKey.CompareTo(b.SortKey));
          foreach (QuestData c2 in c1.Categories)
          {
            c2.Quests.Sort((a, b) => a.SortKey.CompareTo(b.SortKey));
          }
        }
      }
    }

    QuestData = (QuestData)RawQuestData.Clone();

    buildTimer.Stop();
    _logger.Debug($"[DataService] Quest tree built in {buildTimer.ElapsedMilliseconds}ms, StartAsync total {phaseTimer.ElapsedMilliseconds}ms");

    LogSeasonalAvailabilitySummary();

    return _logger.ServiceLifecycle();
  }

  public Task StopAsync(CancellationToken cancellationToken)
  {
    _clientState.Login -= Reset;

    return _logger.ServiceLifecycle();
  }

  public void Reset()
  {
    _startArea = "";
    _grandCompany = "";
    _startClass = [];
    QuestData = (QuestData)RawQuestData.Clone();
    OnReset?.Invoke();
  }

  private string TrimJournalSection(string journalSection)
  {
    return Regex.Replace(Regex.Replace(journalSection, @"\s*\([^)]*\)", ""), @"[12]\uFF08.*?\uFF09", "").Trim();
  }

  private void AddQuest((uint id, string name) expansion, (string localizedCategory, string englishCategory) category, (string localizedSubCategory, string englishSubCategory) subCategory, string section, Types.Quest quest, uint sortKey = 0)
  {
    QuestData FindOrCreateCategory(List<QuestData> list, (string localizedTitle, string englishTitle) title)
    {
      QuestData? node = list.FirstOrDefault(c => string.Equals(c.Title, title.localizedTitle, StringComparison.Ordinal));
      if (node == null)
      {
        node = new QuestData { Title = title.localizedTitle, EnglishTitle = title.englishTitle };
        list.Add(node);
      }
      return node;
    }

    // Stamp the section onto the quest so the category tally can be taken during
    // the leaf walk, where the ancestors are no longer in scope.
    quest.Section = category.localizedCategory;
    quest.EnglishSection = category.englishCategory;

    QuestData expansionNode = FindOrCreateCategory(RawQuestData.Categories, (expansion.name, expansion.name));
    expansionNode.SortKey = expansion.id;

    QuestData categoryNode = FindOrCreateCategory(expansionNode.Categories, category);
    QuestData subCategoryNode = FindOrCreateCategory(categoryNode.Categories, subCategory);
    QuestData sectionNode = FindOrCreateCategory(subCategoryNode.Categories, (section, ""));
    sectionNode.SortKey = sortKey;
    sectionNode.Quests.Add(quest);
  }

  public unsafe bool IsQuestComplete(Types.Quest quest)
  {
    if (quest.IsLeve)
      return QuestManager.Instance()->IsLevequestComplete((ushort)quest.Ids[0]);

    foreach (uint id in quest.Ids)
      if (QuestManager.IsQuestComplete(id)) return true;

    return false;
  }

  /// <summary>
  /// Plain loops in place of <c>set.Any(ids.Contains)</c>. That form makes a
  /// delegate on each call, and the recount walk calls it for every quest.
  /// </summary>
  private static bool SharesAnyId(List<uint> ids, ICollection<uint> set)
  {
    foreach (uint id in ids)
      if (set.Contains(id)) return true;

    return false;
  }

  /// <summary>
  /// The quest belongs to a group of which only one can be done, and the
  /// player completed a different one of the group.
  /// </summary>
  private bool IsLockedOutByExclusive(Types.Quest quest)
  {
    foreach (List<uint> exclusive in _exlusiveQuests)
    {
      if (!SharesAnyId(quest.Ids, exclusive)) continue;

      foreach (uint id in exclusive)
        if (!quest.Ids.Contains(id) && QuestManager.IsQuestComplete(id)) return true;
    }

    return false;
  }

  /// <summary>
  /// The leve is in the player's held leves right now — the same list the
  /// journal's Levequests tab shows.
  /// </summary>
  public unsafe bool IsLeveAccepted(Types.Quest quest)
  {
    if (!quest.IsLeve) return false;
    QuestManager* manager = QuestManager.Instance();
    return manager is not null && manager->GetLeveQuestById((ushort)quest.Ids[0]) is not null;
  }

  /// <summary>
  /// The bags and armoury chest hold enough of every item one turn-in needs.
  /// NQ and HQ both count, because a levemete takes either. The armoury chest
  /// counts because the hand-over window offers items straight from it —
  /// checked in game 15 Oct 2026 with a Bone Harpoon for "In with the New".
  /// Equipped gear is left out: an item being worn cannot be handed in.
  /// </summary>
  public unsafe bool HasLeveItems(Types.Quest quest)
  {
    if (quest.RequiredItems.Count == 0) return false;
    InventoryManager* manager = InventoryManager.Instance();
    if (manager is null) return false;

    foreach (Types.LeveItem item in quest.RequiredItems)
    {
      int held = manager->GetInventoryItemCount(item.ItemId, false, false, true)
               + manager->GetInventoryItemCount(item.ItemId, true, false, true);
      if (held < item.Count) return false;
    }

    return true;
  }

  /// <summary>
  /// Recounts the tree. Individual completion is read live from the game, but
  /// these aggregates are not — so nothing calling this leaves every total
  /// frozen at whatever it was when the tree was last walked.
  ///
  /// Throttled because the walk is not cheap: the classic window called it every
  /// frame, which is what produced the long UiBuilder hitches. Five seconds is
  /// slow enough to stay clear of that and fast enough that a quest handed in
  /// shows up before anyone goes looking.
  ///
  /// <paramref name="force"/> skips the throttle for the moments where being a
  /// few seconds stale would actually be noticed — opening a window, or
  /// exporting, where the whole point is a figure someone is about to read.
  /// </summary>
  public void UpdateQuestData(bool force = false)
  {
    if (!force && DateTime.UtcNow - _lastQuestUpdate < QuestUpdateInterval) return;

    _lastQuestUpdate = DateTime.UtcNow;

#if DEBUG
    // Phase timing for the recount spikes (5 Dec 2026). GC counts are included
    // because a collection during the walk is charged to whichever phase it hits.
    long phase = Stopwatch.GetTimestamp();
    int gc0 = GC.CollectionCount(0), gc1 = GC.CollectionCount(1), gc2 = GC.CollectionCount(2);
    long allocated = GC.GetAllocatedBytesForCurrentThread();
    StringBuilder timings = new("[Recount]");
    void Mark(string name)
    {
      long now = Stopwatch.GetTimestamp();
      timings.Append(CultureInfo.InvariantCulture, $" {name} {(now - phase) * 1000.0 / Stopwatch.Frequency:F2} ms |");
      phase = now;
    }
#else
    static void Mark(string name) { }
#endif

    _expansionTally.Clear();
    _categoryTally.Clear();
    _categoryNames.Clear();

    // Fetched once per refresh rather than per quest -- GetActive() walks a
    // native array and the sheet, and the tree can hold thousands of quests.
    HashSet<uint> activeFestivalIds = [.. _festivals.GetActive().Select((f) => f.Id)];
    Mark("festivals");

    // Once per refresh, not per category: empty means "none" as well as "not
    // yet known", so inside the recursion these re-ran and logged on every
    // node for most characters. Still retried while empty, because quest
    // completion can read false for a moment after login.
    if (_clientState.IsLoggedIn)
    {
      if (_startArea == "") DetermineStartArea();
      if (_grandCompany == "") DetermineGrandCompany();
      if (_startClass.Count == 0) DetermineStartClass();
    }

    Mark("start");
    UpdateQuestData(QuestData, activeFestivalIds);
    Mark("walk");
    RebuildExpansionProgress();
    Mark("expansions");
    RebuildCategoryProgress();
    Mark("categories");
    RebuildOldestIncomplete();
    Mark("oldest");

#if DEBUG
    timings.Append(CultureInfo.InvariantCulture,
      $" alloc {(GC.GetAllocatedBytesForCurrentThread() - allocated) / 1024} KB" +
      $" | GC {GC.CollectionCount(0) - gc0}/{GC.CollectionCount(1) - gc1}/{GC.CollectionCount(2) - gc2}");
    _logger.Debug(timings.ToString());
#endif
  }

  private static readonly TimeSpan QuestUpdateInterval = TimeSpan.FromSeconds(5.0);

  private DateTime _lastQuestUpdate = DateTime.MinValue;

  /// <summary>
  /// Turns the per-expansion tally into an ordered, named list. Names come from
  /// the ExVersion sheet, so they follow the client language.
  /// </summary>
  private void RebuildExpansionProgress()
  {
    _expansionProgress.Clear();

    Lumina.Excel.ExcelSheet<ExVersion> sheet = _dataManager.GetExcelSheet<ExVersion>();

    foreach (KeyValuePair<uint, int[]> entry in _expansionTally.OrderBy((e) => e.Key))
    {
      string name = sheet.GetRowOrDefault(entry.Key)?.Name.ToString() ?? "";
      if (name.Length == 0) name = entry.Key == 0 ? "A Realm Reborn" : $"Expansion {entry.Key}";

      _expansionProgress.Add(new ExpansionProgress
      {
        Id = entry.Key,
        Name = name,
        NumComplete = entry.Value[0],
        Total = entry.Value[1]
      });
    }
  }

  private void RebuildCategoryProgress()
  {
    _categoryProgress.Clear();

    foreach (KeyValuePair<string, int[]> entry in _categoryTally)
    {
      _categoryProgress.Add(new CategoryProgress
      {
        Name = _categoryNames.GetValueOrDefault(entry.Key, entry.Key),
        EnglishName = entry.Key,
        NumComplete = entry.Value[0],
        Total = entry.Value[1],
        Excluded = IsExcluded(entry.Key)
      });
    }
  }

  /// <summary>
  /// Leves have no Expansion column, so their band is taken from the level the
  /// levemete offers them at. Each expansion covers the ten levels above its cap.
  /// </summary>
  /// <summary>Expansion id paired with its display name from the ExVersion sheet.</summary>
  private (uint id, string name) ExpansionOf(uint id, ClientLanguage lang)
  {
    string name = _dataManager.GetExcelSheet<ExVersion>(lang).GetRowOrDefault(id)?.Name.ToString() ?? "";
    if (name.Length == 0) name = id == 0 ? "A Realm Reborn" : $"Expansion {id}";
    return (id, name);
  }

  private static uint ExpansionFromLevel(uint level) => level switch
  {
    <= 50 => 0,
    <= 60 => 1,
    <= 70 => 2,
    <= 80 => 3,
    <= 90 => 4,
    <= 100 => 5,
    _ => 6
  };

  /// <summary>
  /// Matches quest titles anywhere in the tree, returning each with the path it
  /// sits under so a flat result still says where it belongs. Capped, because a
  /// two-letter query would otherwise match thousands.
  /// </summary>
  public List<(Types.Quest Quest, string Path)> Search(string query, int limit = 200)
  {
    List<(Types.Quest, string)> results = [];
    if (query.Trim().Length < 2) return results;

    SearchNode(QuestData, "", query.Trim(), results, limit);
    return results;
  }

  private void SearchNode(QuestData node, string path, string query,
                          List<(Types.Quest, string)> results, int limit)
  {
    if (results.Count >= limit) return;

    foreach (Types.Quest quest in node.Quests)
    {
      if (results.Count >= limit) return;
      if (quest.Title.Contains(query, StringComparison.OrdinalIgnoreCase))
        results.Add((quest, path));
    }

    foreach (QuestData child in node.Categories)
    {
      string childPath = path.Length == 0 ? child.Title : $"{path} › {child.Title}";
      SearchNode(child, childPath, query, results, limit);
    }
  }

  /// <summary>
  /// The oldest thing still outstanding: earliest patch first, then lowest level.
  ///
  /// This used to return the first incomplete quest in tree order, on the belief
  /// that the tree was in release order. It is not — the tree is the game's own
  /// journal order, which groups by section before anything else, and sections
  /// are not chronological within themselves. The Chronicles entries sit at the
  /// very top of Sidequests, so a patch 3.3 quest was being offered ahead of a
  /// level 2 one from 2.0. Being wrong by a whole expansion is what makes this
  /// worth a sort rather than a tweak to the traversal.
  ///
  /// Patch leads because it is what "oldest" means; level breaks ties within a
  /// patch, so the earliest patch's easiest quest comes first.
  ///
  /// The answer is computed by <see cref="UpdateQuestData(bool)"/> and cached,
  /// since the callers ask for it once a frame and this walks every quest.
  ///
  /// What is cached is now a list of ten rather than a single quest, because the
  /// Native window offers a shortlist where Classic offers one suggestion. This
  /// method survives as a projection of its head rather than being deleted with
  /// its call site rewritten: Classic shows one quest deliberately, and one
  /// caller wanting ten is no reason to make the other caller reach for an index.
  /// </summary>
  public Types.Quest? FindOldestIncomplete(out string expansion, out string category)
  {
    OldestQuest? first = _oldest.Count > 0 ? _oldest[0] : null;

    expansion = first?.Expansion ?? "";
    category = first?.Category ?? "";

    return first?.Quest;
  }

  /// <summary>
  /// How many to keep. Fixed rather than configurable: the count exists to fill a
  /// list pane that has room for it, which is a property of the window and not a
  /// preference anyone holds.
  /// </summary>
  private const int OldestCount = 10;

  private readonly List<OldestQuest> _oldest = [];

  public IReadOnlyList<OldestQuest> OldestIncomplete => _oldest;

  public List<Types.Quest> IncompleteByExpansion(uint expansionId)
  {
    List<Types.Quest> result = [];

    QuestData? expansion = QuestData.Categories.FirstOrDefault((e) => e.SortKey == expansionId);
    if (expansion is not null) Collect(expansion);

    // Oldest first, the same tiebreak "Oldest unfinished" uses — patch order is
    // what "oldest" means here, and level only decides ties within a patch.
    result.Sort((a, b) =>
    {
      int byPatch = PatchOf(a).CompareTo(PatchOf(b));
      return byPatch != 0 ? byPatch : a.Level.CompareTo(b.Level);
    });

    return result;

    void Collect(QuestData node)
    {
      foreach (Types.Quest quest in node.Quests)
        if (!IsQuestComplete(quest)) result.Add(quest);

      foreach (QuestData category in node.Categories)
        Collect(category);
    }
  }

  private unsafe void RebuildOldestIncomplete()
  {
    var playerState = FFXIVClientStructs.FFXIV.Client.Game.UI.PlayerState.Instance();
    byte company = playerState is null ? (byte)0 : playerState->GrandCompany;

    // Patch, level and path are carried through the scan and only turned into
    // OldestQuest records at the end, so ExpansionName -- a sheet lookup -- runs
    // ten times per rebuild instead of once per incomplete quest.
    List<(decimal Patch, int Level, Types.Quest Quest, string Path)> best = [];

    Scan(QuestData, "", false);

    _oldest.Clear();
    foreach ((decimal _, int _, Types.Quest quest, string path) in best)
      _oldest.Add(new OldestQuest(quest, ExpansionName(quest.ExpansionId), path));

    // Carried down the tree rather than tested per quest, because a quest object
    // says nothing about which journal section it hangs from -- the section is
    // the branch it was reached through. Matched on EnglishTitle, which is the
    // same device the export and the totals use: Title is localised, so a client
    // in any other language would silently match nothing and the setting would
    // appear to do nothing at all.
    void Scan(QuestData node, string path, bool inJobQuests)
    {
      if (inJobQuests && !_configuration.ShowJobQuestsInOldest) return;

      foreach (Types.Quest quest in node.Quests)
      {
        if (IsQuestComplete(quest)) continue;
        if (!_configuration.ShowLevequestsInOldest && quest.EnglishSection == LevequestsSection) continue;
        if (company != 0 && CompanyRankQuests.TryGetValue(quest.Ids[0], out byte owner) && owner != company) continue;

        decimal patch = PatchOf(quest);
        int level = quest.Level;

        // Bounded insertion rather than collecting everything and sorting. This
        // runs on every recount, and on a fresh character almost none of five
        // thousand quests are complete -- sorting all of them to keep ten would
        // turn one pass into an O(n log n) one for an answer that discards
        // 99.8% of its own work. Once the list is full the common case is a
        // single comparison against the tenth entry.
        if (best.Count == OldestCount)
        {
          (decimal tailPatch, int tailLevel, _, _) = best[^1];
          if (patch > tailPatch || (patch == tailPatch && level >= tailLevel)) continue;
        }

        // Insert *after* equals. The single-answer version this replaces tested
        // `patch == bestPatch && quest.Level >= bestLevel` and skipped, so on an
        // exact tie the first quest reached in tree order won. Preserving that
        // is what guarantees index 0 is the same quest Classic has always shown:
        // its Suggested Quest reads the head of this list, and it must not move
        // because the Native window wanted nine more behind it.
        int at = 0;
        while (at < best.Count &&
               (best[at].Patch < patch || (best[at].Patch == patch && best[at].Level <= level)))
          at++;

        best.Insert(at, (patch, level, quest, path));
        if (best.Count > OldestCount) best.RemoveAt(best.Count - 1);
      }

      foreach (QuestData child in node.Categories)
        Scan(child,
          path.Length == 0 ? child.Title : $"{path} — {child.Title}",
          inJobQuests || child.EnglishTitle == "Class & Job Quests");
    }
  }

  /// <summary>
  /// A quest's patch, falling back to its expansion's own launch number when the
  /// patch table has no entry for it.
  ///
  /// The fallback keeps an unlisted quest roughly where it belongs. Sorting it
  /// first would let one gap in the data hijack the recommendation for everyone;
  /// sorting it last would bury a genuinely old quest for ever. ExVersion row
  /// ids run from 0 for A Realm Reborn, which launched at 2.0.
  /// </summary>
  private decimal PatchOf(Types.Quest quest)
    => _questPatch.GetPatchValue(quest.Ids) ?? quest.ExpansionId + 2.0m;

  private string ExpansionName(uint id)
  {
    string name = _dataManager.GetExcelSheet<ExVersion>().GetRowOrDefault(id)?.Name.ToString() ?? "";
    if (name.Length == 0) name = id == 0 ? "A Realm Reborn" : $"Expansion {id}";
    return name;
  }

  /// <summary>
  /// Pure so the sweep that will eventually hide/mark quests by this (a later
  /// commit) can call it per-quest without each call re-deriving the active set
  /// from the client — that set is fetched once by the caller instead.
  /// </summary>
  public static SeasonalAvailability ClassifySeasonalAvailability(uint festivalId, bool isActiveNow, bool wasEverActive)
  {
    if (festivalId == 0) return SeasonalAvailability.NotSeasonal;
    if (isActiveNow) return SeasonalAvailability.Available;
    return wasEverActive ? SeasonalAvailability.Missed : SeasonalAvailability.NotYetAvailable;
  }

  /// <summary>
  /// Ids the 29 Aug probe session already knows the answer for, so a specific
  /// classification can be checked by name rather than only as a tally — the
  /// tree hiding a quest is otherwise a claim about an absence, which is much
  /// harder to eyeball than a log line naming exactly what got hidden and why.
  /// </summary>
  private static readonly uint[] KnownSeasonalTestIds = [71000, 71001, 71002, 71003, 71004];

  /// <summary>
  /// Checks the classification against the wiki's numbers (310 festival-tagged
  /// quests) and names the specific quests this gate replaced a hand-maintained
  /// list for, including the one — 71002, Keyward Bound — nobody had added to
  /// that list and which the old code showed as outstanding for content that
  /// does not exist yet.
  /// </summary>
  private void LogSeasonalAvailabilitySummary()
  {
    HashSet<uint> activeNow = [.. _festivals.GetActive().Select((f) => f.Id)];
    int total = 0, available = 0, missed = 0, notYet = 0;

    foreach (Lumina.Excel.Sheets.Quest quest in _dataManager.GetExcelSheet<Lumina.Excel.Sheets.Quest>())
    {
      uint festivalId = quest.Festival.RowId;
      if (festivalId == 0) continue;

      total++;

      SeasonalAvailability availability =
        ClassifySeasonalAvailability(festivalId, activeNow.Contains(festivalId), _festivals.WasEverActive(festivalId));

      switch (availability)
      {
        case SeasonalAvailability.Available: available++; break;
        case SeasonalAvailability.Missed: missed++; break;
        case SeasonalAvailability.NotYetAvailable: notYet++; break;
      }

      if (KnownSeasonalTestIds.Contains(quest.RowId))
        _logger.Debug($"[DataService]   {quest.RowId} '{quest.Name}' (festival {festivalId}): {availability}");
    }

    _logger.Debug($"[DataService] Seasonal quests: {total} festival-tagged, " +
                  $"{available} available, {missed} missed, {notYet} not yet available.");
  }

  private void UpdateQuestData(QuestData questData, HashSet<uint> activeFestivalIds)
  {
    questData.NumComplete = questData.Total = 0;

    if (questData.Categories.Count > 0)
    {
      questData.Hide = true;
      foreach (QuestData category in questData.Categories)
      {
        UpdateQuestData(category, activeFestivalIds);
        questData.NumComplete += category.NumComplete;
        questData.Total += category.Total;
        if (!category.Hide) questData.Hide = false;
      }
    }
    else
    {
      questData.Hide = true;

      // Backwards, so a quest can be removed without copying the list. The
      // walk runs every five seconds over about 5,300 quests. The old version
      // copied every list and made LINQ delegates for each quest, about 5 MB a
      // walk, and that often started a garbage collection in the same frame.
      for (int i = questData.Quests.Count - 1; i >= 0; i--)
      {
        Types.Quest quest = questData.Quests[i];

        if (!_startArea.IsNullOrEmpty() && !quest.Start.IsNullOrEmpty() && !quest.Start.Contains(_startArea))
        {
          if (IsQuestComplete(quest))
          {
            _logger.Error($"Quest {quest.Title} {string.Join(" ", quest.Ids)} is restricted but completed");
          }

          questData.Quests.RemoveAt(i);
          continue;
        }

        if (!_grandCompany.IsNullOrEmpty() && !quest.Gc.IsNullOrEmpty() && _grandCompany != quest.Gc)
        {
          if (IsQuestComplete(quest))
          {
            _logger.Error($"Quest {quest.Title} {string.Join(" ", quest.Ids)} is restricted but completed");
          }

          questData.Quests.RemoveAt(i);
          continue;
        }

        if (SharesAnyId(quest.Ids, _startClass))
        {
          questData.Quests.RemoveAt(i);
          continue;
        }

        // A removed quest must not reach the counts below. The old code left
        // the exclusive loop with break and then counted the quest anyway.
        if (IsLockedOutByExclusive(quest))
        {
          questData.Quests.RemoveAt(i);
          continue;
        }

        if (SharesAnyId(quest.Ids, _retiredQuests) && !IsQuestComplete(quest))
        {
          questData.Quests.RemoveAt(i);
          continue;
        }

        // Seasonal content nobody has ever seen switched on. Missed is not
        // filtered here -- it happened, it is certain, and hiding it would
        // make it indistinguishable from content that was never released at
        // all. Only NotYetAvailable hides, and completion is not checked the
        // way retirement does above: a quest that has never once been active
        // cannot be complete, so there is nothing to preserve by excluding it.
        SeasonalAvailability availability = ClassifySeasonalAvailability(
          quest.FestivalId, activeFestivalIds.Contains(quest.FestivalId), _festivals.WasEverActive(quest.FestivalId));

        // continue, not break: break stopped the count for the rest of this
        // category, so its totals read low until every such quest was gone.
        if (availability == SeasonalAvailability.NotYetAvailable)
        {
          questData.Quests.RemoveAt(i);
          continue;
        }

        bool complete = IsQuestComplete(quest);
        if (complete) questData.NumComplete++;

        // Section counts always include everything, so an excluded section can
        // still show its real numbers while greyed out.
        if (!_categoryTally.TryGetValue(quest.EnglishSection, out int[]? sectionTally))
        {
          _categoryTally[quest.EnglishSection] = sectionTally = [0, 0];
          _categoryNames[quest.EnglishSection] = quest.Section;
        }
        sectionTally[1]++;
        if (complete) sectionTally[0]++;

        // Expansion counts honour the exclusions, so the expansion rows always
        // sum to the overall figure.
        if (!IsExcluded(quest.EnglishSection))
        {
          if (!_expansionTally.TryGetValue(quest.ExpansionId, out int[]? tally))
            _expansionTally[quest.ExpansionId] = tally = [0, 0];
          tally[1]++;
          if (complete) tally[0]++;
        }

        quest.Hide = (_configuration.DisplayOption == 1 && !IsQuestComplete(quest)) ||
                     (_configuration.DisplayOption == 2 && IsQuestComplete(quest));
        if (!quest.Hide) questData.Hide = false;
      }

      questData.Total += questData.Quests.Count;
    }
  }

  private void DetermineStartArea()
  {
    _startArea = QuestManager.IsQuestComplete(65575) ? "Gridania" :
                               QuestManager.IsQuestComplete(65643) ? "Limsa Lominsa" :
                               QuestManager.IsQuestComplete(66130) ? "Ul'dah" : "";
    if (_startArea != "") _logger.Debug($"Start Area {_startArea}");
  }

  private void DetermineGrandCompany()
  {
    _grandCompany = QuestManager.IsQuestComplete(66216) ? "Order of the Twin Adder" :
                                  QuestManager.IsQuestComplete(66217) ? "Maelstrom" :
                                  QuestManager.IsQuestComplete(66218) ? "Immortal Flames" : "";
    if (_grandCompany != "") _logger.Debug($"Grand Company {_grandCompany}");
  }

  private void DetermineStartClass()
  {
    _startClass = (
      // Gladiator
      QuestManager.IsQuestComplete(65792) && !QuestManager.IsQuestComplete(65822) ? [65822, 65713] :
      // Pugilist
      QuestManager.IsQuestComplete(66090) && !QuestManager.IsQuestComplete(66089) ? [66089, 65714] :
      // Marauder
      QuestManager.IsQuestComplete(65849) && !QuestManager.IsQuestComplete(65848) ? [65848, 65715] :
      // Lancer
      QuestManager.IsQuestComplete(65583) && !QuestManager.IsQuestComplete(65754) ? [65754, 65716] :
      // Archer
      QuestManager.IsQuestComplete(65582) && !QuestManager.IsQuestComplete(65755) ? [65755, 65717] :
      // Rogue
      QuestManager.IsQuestComplete(65640) && !QuestManager.IsQuestComplete(65638) ? [65638, 65637] :
      // Conjurer
      QuestManager.IsQuestComplete(65584) && !QuestManager.IsQuestComplete(65747) ? [65747, 65718] :
      // Thaumaturge
      QuestManager.IsQuestComplete(65883) && !QuestManager.IsQuestComplete(65882) ? [65882, 65719] :
      // Arcanist
      QuestManager.IsQuestComplete(65991) && !QuestManager.IsQuestComplete(65990) ? [65990, 65987] : []);
    if (_startClass.Count > 0) _logger.Debug($"Start Class [{string.Join(", ", _startClass)}]");
  }
}
