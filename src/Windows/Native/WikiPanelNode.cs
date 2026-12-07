using FFXIVClientStructs.FFXIV.Component.GUI;
using TimeMemoria.Features.Wiki;

namespace TimeMemoria.Windows.Native;

/// <summary>
/// Quest Wiki Links in the /tm v4 window: the native home of the classic
/// /tmwiki window (TMv4 R2, Haven, 7 Dec 2026). It shows the Quest Wiki Links
/// row of the Specialities group while the feature is on.
///
/// The same content as the classic window, in the same order: each expansion
/// (a link to its story page), its places with their quests, its allied society
/// quests by society, and then the held levequests by town. A click on a quest
/// or a leve opens its page on the FFXIV wiki in the browser.
/// </summary>
public class WikiPanelNode : TabPanelNode
{
  public WikiFeature? Wiki { get; set; }

  private const float LineHeight = 20.0f;
  private const float Gap = 6.0f;

  private readonly TextNode _count;
  private readonly TextButtonNode _indexButton;
  private readonly ListNode<WikiLine, WikiLineItemNode> _list;

  /// <summary>What the list shows now. The list is set again only when this changes, so it keeps its scroll.</summary>
  private string _shownKey = "";

  public WikiPanelNode()
  {
    _count = new TextNode
    {
      FontSize = NativeTheme.BodyFontSize,
      AlignmentType = AlignmentType.Left,
      TextColor = NativeTheme.Dimmed,
      TextFlags = TextFlags.Ellipsis,
      IsVisible = true
    };
    _count.AttachNode(this);

    // An empty term opens the Main Scenario index (Links.OpenWikiSearch).
    _indexButton = new TextButtonNode
    {
      Size = new Vector2(260.0f, 28.0f),
      String = "Open the Main Scenario index",
      IsVisible = false,
      OnClick = () => Links.OpenWikiSearch("")
    };
    _indexButton.AttachNode(this);

    _list = new ListNode<WikiLine, WikiLineItemNode>
    {
      IsVisible = true,
      ShowPlaceholderString = false,
      Options = [],
      OnOptionSelected = (line) => { if (line.Search is not null) Links.OpenWikiSearch(line.Search); }
    };
    _list.AttachNode(this);
  }

  public override void OnShown() => _shownKey = "";

  /// <summary>Once a second: a quest accepted while the pane is open shows without a click.</summary>
  public override void Refresh() => Rebuild();

  private Vector2 _laidOutSize;

  protected override void OnSizeChanged()
  {
    base.OnSizeChanged();
    if (Size == _laidOutSize) return;
    _laidOutSize = Size;
    _shownKey = "";
    Rebuild();
  }

  private void Rebuild()
  {
    if (Width <= 0) return;

    List<WikiJournal.Accepted> quests = Wiki?.Journal.ReadJournal() ?? [];
    List<WikiJournal.HeldLeve> leves = Wiki?.Journal.ReadLeves() ?? [];
    bool empty = quests.Count == 0 && leves.Count == 0;

    _count.String = empty ? "Your journal has no accepted quests."
      : leves.Count == 0 ? $"Accepted quests ({quests.Count}). Click a quest to open its wiki page."
      : $"Accepted quests ({quests.Count}) and levequests ({leves.Count}). Click a quest to open its wiki page.";
    Move(_count, Vector2.Zero, new Vector2(Width, LineHeight));

    _indexButton.IsVisible = empty;
    Move(_indexButton, new Vector2(0.0f, LineHeight + Gap), _indexButton.Size);

    // Fixed under the count line: a new size makes the ListNode build all its
    // rows again (see HuntingLogPanelNode).
    float y = LineHeight + Gap;
    Move(_list, new Vector2(0.0f, y), new Vector2(Width, Math.Max(LineHeight, Height - y)));
    _list.IsVisible = !empty;

    List<WikiLine> lines = Lines(quests, leves);
    string key = string.Join("\n", lines.Select((l) => $"{l.Kind}{l.Indent}{l.Text}"));
    if (key == _shownKey) return;
    _shownKey = key;
    _list.Options = lines;
  }

  /// <summary>Sets a position and a size only when they differ from the current ones.</summary>
  private static void Move(NodeBase node, Vector2 position, Vector2 size)
  {
    if (node.Position != position) node.Position = position;
    if (node.Size != size) node.Size = size;
  }

  /// <summary>
  /// The lines in the order of the classic window (WikiWindow.Draw before TMv4 R1); the
  /// reasons for that order are there. Expansion first, oldest at the top. The
  /// heading links to the story page of the MSQ held there, else to the
  /// expansion's own page.
  /// </summary>
  private static List<WikiLine> Lines(List<WikiJournal.Accepted> quests, List<WikiJournal.HeldLeve> leves)
  {
    List<WikiLine> lines = [];

    foreach (IGrouping<uint, WikiJournal.Accepted> expansion in quests.GroupBy((q) => q.ExpansionId).OrderBy((g) => g.Key))
    {
      string name = expansion.First().Expansion;
      string page = expansion.Select((q) => q.Story).FirstOrDefault((s) => s.Length > 0)
        ?? $"{name} Main Scenario Quests";
      lines.Add(new WikiLine(WikiLineKind.Section, name, page, 0));

      foreach (IGrouping<string, WikiJournal.Accepted> place in expansion.Where((q) => q.Tribe.Length == 0).GroupBy((q) => q.Place))
        AddGroup(lines, place.Key, place, 1);

      WikiJournal.Accepted[] tribal = [.. expansion.Where((q) => q.Tribe.Length > 0)];
      if (tribal.Length == 0) continue;

      lines.Add(new WikiLine(WikiLineKind.Group, "Allied Society Quests", null, 1));
      foreach (IGrouping<string, WikiJournal.Accepted> tribe in tribal.GroupBy((q) => q.Tribe))
        AddGroup(lines, tribe.Key, tribe, 2);
    }

    if (leves.Count == 0) return lines;

    lines.Add(new WikiLine(WikiLineKind.Section, "Levequests", "Levequests", 0));
    foreach (IGrouping<string, WikiJournal.HeldLeve> place in leves.GroupBy((l) => l.Place))
    {
      if (place.Key.Length > 0) lines.Add(new WikiLine(WikiLineKind.Group, place.Key, null, 1));
      foreach (WikiJournal.HeldLeve leve in place)
        lines.Add(new WikiLine(WikiLineKind.Entry, leve.Job.Length > 0 ? $"{leve.Name}  ({leve.Job})" : leve.Name, leve.Name, 2));
    }

    return lines;
  }

  private static void AddGroup(List<WikiLine> lines, string heading, IEnumerable<WikiJournal.Accepted> quests, int indent)
  {
    if (heading.Length > 0) lines.Add(new WikiLine(WikiLineKind.Group, heading, null, indent));
    foreach (WikiJournal.Accepted quest in quests)
      lines.Add(new WikiLine(WikiLineKind.Entry, quest.Name, quest.Name, indent + 1));
  }
}
