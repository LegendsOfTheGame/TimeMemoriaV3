using FFXIVClientStructs.FFXIV.Component.GUI;

namespace TimeMemoria.Windows.Native;

/// <summary>
/// The same answers the ImGui Help tab gives — behaviour that looks like a bug
/// and is not, plus what the plugin will never do.
/// </summary>
public class HelpPanelNode : TextLinesPanelNode
{
  /// <summary>
  /// (Question, answer paragraphs) pairs. Kept as full sentences rather than
  /// pre-broken lines — <see cref="WrapParagraph"/> measures each one against
  /// the panel's actual width when the panel is shown.
  /// </summary>
  private static readonly (string Question, string[] Paragraphs)[] Entries =
  [
    ("Why is a whole expansion greyed out?",
    [
      "You have not reached this expansion yet. The plugin hides its name and quest count. Go to Settings > Spoiler Mode to show them.",
      "Free Trial Mode is different. You cannot turn off this limit. A Free Trial account has no hidden data to show."
    ]),
    ("Why does a quest say \"Pre-Plugin\" instead of a date?",
    [
      "You completed this quest before you installed the plugin. The plugin has no record of the date. The plugin records the date for every quest you complete after that."
    ]),
    ("Why is my playtime blank or out of date?",
    [
      "The game shows your total playtime only in the reply to the /playtime command. The plugin does not run this command for you. Type /playtime yourself. The plugin then reads the reply and stores the figure. The time beside the figure shows when the plugin last read it."
    ]),
    ("Why is session pacing empty?",
    [
      "Session pacing counts quests you complete after you log in. Complete one quest this session. Then the plugin can calculate an average."
    ]),
    ("Where do the percentages come from?",
    [
      "The plugin removes quests your character cannot take from the total. Examples: quests for a starting city you did not pick, quests for a class route you did not pick, and quests for a Grand Company you did not join. Because of this, two characters can correctly show different totals."
    ]),
    ("Why do collectables say \"see I Collected That\"?",
    [
      "The game does not keep a running count. The count exists only inside an achievement record. The game client downloads an achievement record only when you view that achievement. You can view that achievement in the Achievements window. You can also press \"Read achievement counts\" or \"Read counts, copy everything\" on the Progression tab. The plugin then asks the game server for 19 counts: gathered collectables, crafted collectables, duties, and the 16 A and S rank hunt groups. These two buttons send the only requests that the plugin sends to the game server, and only when you press one. The other copy buttons and the chat commands do not send requests.",
      "A number with a plus sign is a minimum value, not your exact count. This happens on a tier you already completed: the plugin shows that tier's requirement instead of your real total. To see your exact count, press \"Read achievement counts\", or open a later tier that you have not completed."
    ]),
    ("The Wiki button beside the quest search",
    [
      "This button sends your search text to the FFXIV wiki's search function. If the text matches a page title exactly, the wiki opens that page directly.",
      "This also works for shorthand terms such as A8S, TEA, and DRS. These terms are not quest names, so the quest search cannot find them. The wiki redirects each term to its correct page.",
      "If the search box is empty, the button opens the wiki's Main Scenario index. This index lists the main story in order."
    ]),
    ("Why does Overview show a smaller total than the Quests tree?",
    [
      "The Overview tab applies your exclusion settings. The Overview tab shows an excluded category in grey and removes it from the total. The Quests tree does not apply exclusion settings. You use the Quests tree to open a quest. An excluded category stays visible in the tree, so you can still reach its quests."
    ]),
    ("An event is running in game but not listed. Or the reverse.",
    [
      "The Active Events list reads data from the game client. An event appears in the list as soon as the game turns it on, even before a news article announces it. The plugin gets event end dates from a public news file on GitHub, which a script builds from the Lodestone news that lodestonenews.com collects. If the file does not report an event, the event stays in the list without an end date."
    ]),
    ("Where does my exported data go?",
    [
      "Exported data goes to your clipboard only. The plugin sends it nowhere else. The plugin makes one network request: it downloads that public news file from GitHub. The request sends no character or account data."
    ]),
    ("Commands",
    [
      "/timememoria    open or close this window  (/tm for short)\n/tmmini         playtime, pacing and jobs, in a small window\n/tmwiki         your accepted quests, linked to the wiki\n/tm food        the best meal you hold for each role\n/tm leve        what your held leves still need\n/tm eat tank    eat your one tank meal, or open the Food row\n/hunt           the Hunting Log\n/bmap           the Bestiary list, and the game's own window\n/tm reset       rebuild the quest tree",
      "Each word after /tm also works as one command: /tm leve and /tmleve are the same. Type /tm help for the full list.",
      "The plugin registers these commands. It sends one command of another plugin, and only on your click: right-click a Gather line in Levequests, Held leves, and select Gather (GatherBuddy). The plugin then sends /gather and the item name to GatherBuddy."
    ]),
    ("What this plugin will never do",
    [
      "No damage meters, combat logs or duty results.\nNo automation, and no commands without your click.\nNo toasts or overlays interrupting your play.\nNo reading of other characters' data.",
      "This plugin only tracks quest progress. This plugin does not rank your performance. The maintainer declines any feature request that needs an action listed above.",
      "Some features act in the game, but only when you click or type a command. A click on a location opens the game map. The /bmap command opens the game's Master's Bestiary. An \"Eat\" button or the /tm eat command uses one meal from your inventory. The plugin never eats again by itself. In the Hunting Log, a click on a class name in the summary changes to your gear set for that class. If there is more than one meal or gear set, you select it.",
      "Two game windows can show an eye button. When a quest reward is food, or when a reward option is gear, the quest turn-in window shows an eye beside \"Reward\". Click the eye to open /tm food. For gear, that window shows how each option changes the bonuses that your current class uses. The option with the largest total gain is marked \"Most improved\". The eye opens nothing by itself, and it changes nothing in the game window. You can turn it off in Settings.",
      "When a Currency Exchange window sells an item that your held leves still need, that window shows an eye. Its tooltip gives the count and the cost. Click the eye to open Levequests, Held leves. If you turn on the chat line in Settings, the same text prints once in your own chat log each time the shop opens. Nobody else sees it. The plugin never types in chat. You can turn each one off or on in Settings, or with /tm setup."
    ])
    // "Something wrong, or missing?" is the footer beside the issue button,
    // not an entry here.
  ];

  private const string IssuesUrl = "https://github.com/LegendsOfTheGame/TimeMemoriaV3/issues";

  private const float ButtonHeight = 26.0f;
  private const float ButtonWidth = 180.0f;
  private const float ButtonGap = 6.0f;

  /// <summary>Two lines of 12-point text beside the button.</summary>
  private const float FooterRowHeight = 30.0f;
  private const float LineHeight = 15.0f;
  private const float TextGap = 10.0f;

  /// <summary>
  /// Below the list rather than inside it: the list's rows are text only, and a
  /// fixed footer stays in reach however far the answers are scrolled. Opens
  /// the default browser only when clicked, like Settings' Ko-fi button.
  /// </summary>
  private readonly TextButtonNode _openIssues;

  /// <summary>
  /// What the button is for, in the empty space to its right. Ellipsis rather
  /// than wrapping: a narrow window cuts the line short instead of pushing it
  /// over the list.
  /// </summary>
  private readonly TextNode _reportLine;
  private readonly TextNode _accountLine;

  public HelpPanelNode()
  {
    _openIssues = new TextButtonNode
    {
      String = "Open the issue tracker",
      IsVisible = true,
      OnClick = () => Dalamud.Utility.Util.OpenLink(IssuesUrl)
    };
    _openIssues.AttachNode(this);

    _reportLine = FooterText("Something wrong, or missing? Report miscounts and missing quests. Quest data changes with every game patch.");
    _accountLine = FooterText("You must have a GitHub account to open an issue.");
  }

  private TextNode FooterText(string text)
  {
    TextNode node = new()
    {
      FontSize = 12,
      TextColor = NativeTheme.Text,
      TextFlags = TextFlags.Ellipsis,
      String = text,
      IsVisible = true
    };
    node.AttachNode(this);

    return node;
  }

  protected override float FooterHeight => FooterRowHeight + ButtonGap;

  protected override void OnSizeChanged()
  {
    base.OnSizeChanged();

    float rowY = Height - FooterRowHeight;

    _openIssues.Size = new Vector2(ButtonWidth, ButtonHeight);
    _openIssues.Position = new Vector2(0.0f, rowY + (FooterRowHeight - ButtonHeight) / 2.0f);

    float textX = ButtonWidth + TextGap;
    float textWidth = Math.Max(0.0f, Width - textX);

    _reportLine.Size = new Vector2(textWidth, LineHeight);
    _reportLine.Position = new Vector2(textX, rowY);

    _accountLine.Size = new Vector2(textWidth, LineHeight);
    _accountLine.Position = new Vector2(textX, rowY + LineHeight);
  }

  protected override List<string> BuildLines()
  {
    List<string> lines = [];

    foreach ((string question, string[] paragraphs) in Entries)
    {
      lines.Add(question);

      foreach (string paragraph in paragraphs)
      {
        // A command list or bullet list is already one item per line and
        // must not be re-flowed into prose — only prose paragraphs go
        // through the wrapper.
        if (paragraph.Contains('\n'))
          lines.AddRange(paragraph.Split('\n').Select((line) => $"   {line}"));
        else
          lines.AddRange(WrapParagraph(paragraph));
      }
    }

    return lines;
  }

}
