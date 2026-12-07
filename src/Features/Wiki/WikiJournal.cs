using QuestRow = Lumina.Excel.Sheets.Quest;

namespace TimeMemoria.Features.Wiki;

/// <summary>
/// The quests and leves in the journal now, for the Quest Wiki Links panel
/// (WikiPanelNode). This was the classic /tmwiki window (WikiWindow) until
/// TMv4 removed the ImGui windows (R1, Haven, 7 Dec 2026); the reading is
/// unchanged.
/// </summary>
public unsafe class WikiJournal(IDataManager _dataManager)
{
  // PlaceName 385 is "First Dicasterial Observatorium of Aetherial and
  // Astrological Phenomena", 388 is "Camp Dragonhead" (read from the sheet,
  // 18 Nov 2026).
  private const uint ObservatoriumPlaceId = 385;
  private const uint CampDragonheadPlaceId = 388;

  public readonly record struct Accepted(uint Id, string Name, uint ExpansionId, string Expansion, string Place, string Story, string Tribe);

  public readonly record struct HeldLeve(uint Id, string Name, string Place, string Job);

  /// <summary>
  /// Read once a second while the panel shows. The journal holds at most thirty
  /// entries, so there is nothing worth caching, and a quest accepted mid-fight
  /// shows up without a click.
  ///
  /// QuestWork holds the id less 0x10000; the Quest sheet holds the full id.
  /// Quests hidden in the journal are listed too — hiding a quest there is about
  /// tidying the tracker, not about not wanting to read up on it.
  /// </summary>
  public List<Accepted> ReadJournal()
  {
    List<Accepted> quests = [];

    QuestManager* manager = QuestManager.Instance();
    if (manager is null) return quests;

    foreach (ref readonly var work in manager->NormalQuests)
    {
      if (work.QuestId == 0) continue;

      uint id = work.QuestId + 0x10000u;
      if (_dataManager.GetExcelSheet<QuestRow>().GetRowOrDefault(id) is not { } row) continue;

      string name = row.Name.ToString();
      if (name.Length == 0) continue;

      quests.Add(new Accepted(id, name,
        row.Expansion.RowId,
        row.Expansion.ValueNullable?.Name.ToString() ?? "",
        row.PlaceName.ValueNullable?.Name.ToString() ?? "",
        StoryPage(row),
        // Quest.BeastTribe is the same mark AlliedSocietyService counts by.
        row.BeastTribe.RowId == 0 ? "" : TribeName(row)));
    }

    return quests;
  }

  /// <summary>
  /// The society's name by the same rule as AlliedSocietyService.SocietyName:
  /// NameRelation ("Ixali Relations") with the " Relations" suffix taken off.
  /// </summary>
  private static string TribeName(QuestRow row)
  {
    const string suffix = " Relations";

    string name = row.BeastTribe.ValueNullable?.NameRelation.ToString() ?? "";
    if (name.Length == 0) return "Allied Society";
    return name.EndsWith(suffix, StringComparison.Ordinal) ? name[..^suffix.Length] : name;
  }

  /// <summary>
  /// The held leves: the same list as the journal's Levequests tab, which
  /// NormalQuests does not hold. LeveWork carries the Leve sheet's row id.
  /// </summary>
  public List<HeldLeve> ReadLeves()
  {
    List<HeldLeve> leves = [];

    QuestManager* manager = QuestManager.Instance();
    if (manager is null) return leves;

    foreach (ref readonly var work in manager->LeveQuests)
    {
      if (work.LeveId == 0) continue;
      if (_dataManager.GetExcelSheet<Lumina.Excel.Sheets.Leve>().GetRowOrDefault(work.LeveId) is not { } row) continue;

      string name = row.Name.ToString();
      if (name.Length == 0) continue;

      // The Observatorium is a building inside Camp Dragonhead, and players
      // know its levemete by the camp's name. Its own name is also too long
      // for the window. Both ids are PlaceName rows, so the swap keeps the
      // client's language.
      uint place = row.PlaceNameStart.RowId == ObservatoriumPlaceId ? CampDragonheadPlaceId : row.PlaceNameStart.RowId;

      leves.Add(new HeldLeve(work.LeveId, name,
        _dataManager.GetExcelSheet<Lumina.Excel.Sheets.PlaceName>().GetRowOrDefault(place)?.Name.ToString() ?? "",
        row.LeveAssignmentType.ValueNullable?.Name.ToString() ?? ""));
    }

    return leves;
  }

  /// <summary>
  /// The journal's MSQ categories are named exactly as the wiki titles its story
  /// pages — "Post-Shadowbringers Main Scenario Quests", "Post-Dawntrail Main
  /// Scenario Quests II" — and every one resolves there, some as redirects.
  /// Checked against the sheet and the wiki on 11 October 2026.
  ///
  /// Matched on the name, not a section id: the wiki is English, so a name
  /// that is not a wiki title is no use as a link however it was found, and an
  /// empty result falls back to the expansion's own page.
  /// </summary>
  private static string StoryPage(QuestRow row)
  {
    string category = row.JournalGenre.ValueNullable?.JournalCategory.ValueNullable?.Name.ToString() ?? "";
    return category.EndsWith("Main Scenario Quests", StringComparison.Ordinal) ? category : "";
  }
}
