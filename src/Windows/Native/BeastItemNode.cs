using FFXIVClientStructs.FFXIV.Component.GUI;
using TimeMemoria.Features.Bestiary;

namespace TimeMemoria.Windows.Native;

/// <summary>
/// One beast in the native Master's Bestiary pane (TMv4 R2, Haven, 7 Dec 2026).
/// The same columns as the classic /tm bestiary table: number, name, the enemy
/// it is tamed from, level, captured, location, and a flag button that opens
/// the map. Captured is the game's completed-quest mark. The Kornago Gourd has no column: it shows in the location column
/// when the beast has no location, and in the location tooltip.
///
/// Rows are pooled by <see cref="ListNode{T,TU}"/>, so <see cref="SetNodeData"/>
/// sets every field on every call.
/// </summary>
public class BeastItemNode : ListItemNode<Beast>, IListItemNode
{
  public static float ItemHeight => 24.0f;

  /// <summary>Set by the pane before it fills the list. The flag button and the Captured column use it.</summary>
  public static BestiaryFeature? Bestiary { get; set; }

  /// <summary>
  /// The game's completed-quest mark, icon 071005: a green check in a gold
  /// ring (Haven, 7 Dec 2026, from the quest list). Read from the game files on
  /// 7 Dec 2026. Shared with the header in the pane.
  /// </summary>
  public static IconImageNode CheckMark() => new()
  {
    IconId = 71005,
    TextureSize = new Vector2(32.0f, 32.0f),
    FitTexture = true,
    Size = new Vector2(CheckSize, CheckSize),
    IsVisible = false
  };

  /// <summary>Column widths, shared with the header row in the pane.</summary>
  public const float NoLeft = 8.0f;
  public const float NoWidth = 34.0f;
  public const float NameWidth = 110.0f;
  public const float SourceWidth = 140.0f;
  public const float LevelWidth = 34.0f;
  // A check mark, not the word (Haven, 7 Dec 2026: "we need space").
  public const float CapturedWidth = 26.0f;
  public const float CheckSize = 20.0f;
  public const float FlagWidth = 22.0f;
  public const float ScrollBarWidth = 16.0f;

  /// <summary>The map-flag icon, as on the quest rows (QuestListItemNode).</summary>
  private const uint FlagIconId = 0xEC91;

  private TextNode NoNode { get; }
  private TextNode NameNode { get; }
  private TextNode SourceNode { get; }
  private TextNode LevelNode { get; }
  private TextNode CapturedNode { get; }
  private IconImageNode CheckNode { get; }
  private TextNode LocationNode { get; }
  private RowIconButtonNode FlagButton { get; }

  private Beast? _beast;

  public BeastItemNode()
  {
    NoNode = Column(AlignmentType.Right);
    NameNode = Column(AlignmentType.Left);
    SourceNode = Column(AlignmentType.Left);
    LevelNode = Column(AlignmentType.Center);
    CapturedNode = Column(AlignmentType.Center);
    LocationNode = Column(AlignmentType.Left);

    CheckNode = CheckMark();
    CheckNode.AttachNode(this);

    FlagButton = new RowIconButtonNode
    {
      Size = new Vector2(FlagWidth, FlagWidth),
      IconId = FlagIconId,
      IsVisible = false,
      OnClick = () => { if (_beast is not null) Bestiary?.OpenOnMap(_beast); }
    };
    FlagButton.AttachNode(this);
  }

  private TextNode Column(AlignmentType align)
  {
    TextNode node = new()
    {
      TextFlags = TextFlags.Ellipsis,
      FontSize = NativeTheme.BodyFontSize,
      AlignmentType = align,
      TextColor = NativeTheme.Text
    };
    node.AttachNode(this);
    return node;
  }

  protected override void SetNodeData(Beast itemData)
  {
    _beast = itemData;

    NoNode.String = itemData.No.ToString();
    NoNode.TextColor = NativeTheme.Text;
    NameNode.String = itemData.Name;
    NameNode.TextColor = NativeTheme.Text;
    SourceNode.String = itemData.Source.Length > 0 ? itemData.Source : "--";
    SourceNode.TextColor = itemData.Source.Length > 0 ? NativeTheme.Text : NativeTheme.Dimmed;
    LevelNode.String = itemData.MinLevel.ToString();
    LevelNode.TextColor = NativeTheme.Text;

    // "?" until the game has sent the capture list, as in the classic window.
    bool ready = Bestiary?.CaptureStateReady ?? false;
    bool captured = ready && Bestiary!.IsCaptured(itemData);
    // Not captured: empty, so the marks stand out down the column.
    CapturedNode.String = ready ? "" : "?";
    CapturedNode.TextColor = NativeTheme.Dimmed;
    CheckNode.IsVisible = captured;

    // A gourd-only beast has no location: the column shows the gourd. The
    // tooltip has the full text, because a long location is cut off.
    string location = itemData.LocationText;
    string gourd = itemData.Gourd is { Length: > 0 } g ? $"Kornago Gourd: {g}" : "";
    LocationNode.String = location.Length > 0 ? location : gourd.Length > 0 ? gourd : "--";
    LocationNode.TextColor = location.Length > 0 ? NativeTheme.Text : NativeTheme.Dimmed;
    LocationNode.TextTooltip = string.Join("\n", new[] { location, gourd }.Where((t) => t.Length > 0));

    FlagButton.IsVisible = itemData.HasMapLocation;
    FlagButton.TextTooltip = "Open the map at this spot.";
  }

  protected override void OnSizeChanged()
  {
    base.OnSizeChanged();
    Layout();
  }

  /// <summary>The left edges of the columns for a row of this width. The pane uses it for the header row.</summary>
  public static (float No, float Name, float Source, float Level, float Captured, float Location, float Flag) Columns(float width)
  {
    float flag = width - ScrollBarWidth - FlagWidth - 4.0f;
    float name = NoLeft + NoWidth + 8.0f;
    float source = name + NameWidth;
    float level = source + SourceWidth;
    float captured = level + LevelWidth;
    float location = captured + CapturedWidth + 8.0f;
    return (NoLeft, name, source, level, captured, location, flag);
  }

  private void Layout()
  {
    float h = Height;
    var c = Columns(Width);

    Place(NoNode, c.No, NoWidth, h);
    Place(NameNode, c.Name, NameWidth - 4.0f, h);
    Place(SourceNode, c.Source, SourceWidth - 4.0f, h);
    Place(LevelNode, c.Level, LevelWidth, h);
    Place(CapturedNode, c.Captured, CapturedWidth, h);
    CheckNode.Position = new Vector2(c.Captured + (CapturedWidth - CheckSize) / 2.0f, (h - CheckSize) / 2.0f);
    Place(LocationNode, c.Location, Math.Max(40.0f, c.Flag - c.Location - 6.0f), h);

    FlagButton.Position = new Vector2(c.Flag, (h - FlagWidth) / 2.0f);
  }

  private static void Place(TextNode node, float left, float width, float height)
  {
    node.Position = new Vector2(left, 0.0f);
    node.Size = new Vector2(width, height);
  }
}
