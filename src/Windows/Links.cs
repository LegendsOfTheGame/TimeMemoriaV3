namespace TimeMemoria.Windows;

/// <summary>
/// The plugin's outbound links. They were in the classic ImGui window
/// (MainWindow), which TMv4 removes (R1, Haven, 7 Dec 2026).
/// </summary>
public static partial class Links
{
  /// <summary>
  /// Where the ledger export is meant to be pasted. It is on our own domain,
  /// so a later move of the app is a redirect on legendmemoria.org, not a
  /// plugin update: every shipped build keeps this address for ever. The
  /// github.io copy still works today, but its localStorage is separate, so
  /// new users should start here.
  /// </summary>
  internal const string LedgerUrl = "https://legendmemoria.org/lunar/";

  /// <summary>
  /// Where an empty search goes. The Main Scenario is the one article everyone
  /// wants sooner or later, and it is the wiki's own index of the story in
  /// order — a better landing place than the search box with nothing in it.
  /// </summary>
  private const string MainScenarioArticle = "https://ffxiv.consolegameswiki.com/wiki/Main_Scenario_Quests";

  /// <summary>
  /// Opens the wiki's own search rather than guessing an article URL — a quest
  /// name does not reliably map to a page title, and a search that finds
  /// nothing beats a link that 404s. With nothing typed this opens the Main
  /// Scenario index instead of doing nothing.
  /// </summary>
  internal static void OpenWikiSearch(string term)
  {
    // Quest names from the sheet can start with a game icon glyph from the
    // private-use range (U+E0BF on "For Want of a Memory"). The wiki title has
    // no such character, so leaving it in turns an exact match into a search.
    string query = Uri.EscapeDataString(PrivateUseGlyphs().Replace(term, "").Trim());

    Dalamud.Utility.Util.OpenLink(query.Length == 0
      ? MainScenarioArticle
      : $"https://ffxiv.consolegameswiki.com/mediawiki/index.php?search={query}&title=Special%3ASearch&go=Go");
  }

  [GeneratedRegex(@"[-]")]
  private static partial Regex PrivateUseGlyphs();
}
