using FFXIVClientStructs.FFXIV.Component.GUI;
using TimeMemoria.Features.HuntingLog;

namespace TimeMemoria.Windows.Native;

/// <summary>
/// One monster that a Hunting Log still needs, in the native Hunting Log pane
/// (TMv4 R2, Haven, 7 Dec 2026). The same columns as the classic /hunt table:
/// class, task, monster, kills, location, and a flag button that opens the map.
///
/// Rows are pooled by <see cref="ListNode{T,TU}"/>, so <see cref="SetNodeData"/>
/// sets every field on every call.
/// </summary>
public class HuntTargetItemNode : ListItemNode<HuntTarget>, IListItemNode
{
  public static float ItemHeight => 24.0f;

  /// <summary>Set by the pane before it fills the list. The flag button and the location text use it.</summary>
  public static HuntingLogFeature? Hunting { get; set; }

  /// <summary>The colour of the current class, as the classic window shows it.</summary>
  public static readonly Vector4 CurrentColour = new(0.45f, 0.9f, 0.45f, 1.0f);

  /// <summary>Column widths, shared with the header row in the pane.</summary>
  public const float ClassLeft = 8.0f;
  // Narrow enough to leave the location room (seen 7 Dec 2026: "Coerthas
  // Central Highl..." lost its coordinates). The widest values: "ACN" (the
  // class only; the summary has the jobs), "THM 40" (the task with the class
  // abbreviation), "Mamool Ja Infiltrator", "0/4". A Grand Company task
  // ("Maelstrom 12") is wider; it shows only while that log is open.
  public const float ClassWidth = 44.0f;
  public const float TaskWidth = 64.0f;
  public const float MonsterWidth = 140.0f;
  public const float KillsWidth = 38.0f;
  public const float FlagWidth = 22.0f;
  public const float ScrollBarWidth = 16.0f;

  /// <summary>The map-flag icon, as on the quest rows (QuestListItemNode).</summary>
  private const uint FlagIconId = 0xEC91;

  private TextNode ClassNode { get; }
  private TextNode TaskNode { get; }
  private TextNode MonsterNode { get; }
  private TextNode KillsNode { get; }
  private TextNode LocationNode { get; }
  private RowIconButtonNode FlagButton { get; }

  private HuntLocation? _location;

  public HuntTargetItemNode()
  {
    ClassNode = Column(AlignmentType.Left);
    TaskNode = Column(AlignmentType.Left);
    MonsterNode = Column(AlignmentType.Left);
    KillsNode = Column(AlignmentType.Center);
    LocationNode = Column(AlignmentType.Left);

    FlagButton = new RowIconButtonNode
    {
      Size = new Vector2(FlagWidth, FlagWidth),
      IconId = FlagIconId,
      IsVisible = false,
      OnClick = () => { if (_location is not null) Hunting?.OpenOnMap(_location); }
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

  protected override void SetNodeData(HuntTarget itemData)
  {
    _location = Hunting?.PreferredLocation(itemData);

    ClassNode.String = Hunting?.ClassAbbreviation(itemData.Log) ?? itemData.Log.Name;
    ClassNode.TextColor = itemData.Log.IsCurrent ? CurrentColour : NativeTheme.Text;
    TaskNode.String = Hunting?.ShortTask(itemData) ?? itemData.Task;
    TaskNode.TextColor = NativeTheme.Text;
    MonsterNode.String = itemData.Monster;
    MonsterNode.TextColor = NativeTheme.Text;
    KillsNode.String = $"{itemData.Killed}/{itemData.Needed}";
    KillsNode.TextColor = NativeTheme.Text;

    // The full place in a tooltip, because a long zone name is cut off in the
    // column. Other locations are in it too, as the classic window shows them.
    string place = _location is null || Hunting is null ? "--" : Hunting.Describe(_location);
    LocationNode.String = ShortPlace(place);
    LocationNode.TextColor = _location is null ? NativeTheme.Dimmed : NativeTheme.Text;
    LocationNode.TextTooltip = _location is null || Hunting is null ? ""
      : itemData.Locations.Count > 1
        ? place + "\nAlso found at:\n" + string.Join("\n", itemData.Locations.Where((l) => l != _location).Select(Hunting.Describe))
        : place;

    FlagButton.IsVisible = _location is not null;
    FlagButton.TextTooltip = "Open the map at this spot.";
  }

  /// <summary>
  /// Shorter zone names for the column only (Haven, 7 Dec 2026: "Central
  /// Highlands should be Cntl Highlands"). The tooltip and the search keep the
  /// game's full name.
  /// </summary>
  private static string ShortPlace(string place)
    => place.Replace("Coerthas Central Highlands", "Coerthas Cntl Highlands", StringComparison.Ordinal);

  protected override void OnSizeChanged()
  {
    base.OnSizeChanged();
    Layout();
  }

  /// <summary>The left edges of the columns for a row of this width. The pane uses it for the header row.</summary>
  public static (float Class, float Task, float Monster, float Kills, float Location, float Flag) Columns(float width)
  {
    float flag = width - ScrollBarWidth - FlagWidth - 4.0f;
    float task = ClassLeft + ClassWidth;
    float monster = task + TaskWidth;
    float kills = monster + MonsterWidth;
    float location = kills + KillsWidth + 6.0f;
    return (ClassLeft, task, monster, kills, location, flag);
  }

  private void Layout()
  {
    float h = Height;
    var c = Columns(Width);

    Place(ClassNode, c.Class, ClassWidth - 4.0f, h);
    Place(TaskNode, c.Task, TaskWidth - 4.0f, h);
    Place(MonsterNode, c.Monster, MonsterWidth - 4.0f, h);
    Place(KillsNode, c.Kills, KillsWidth, h);
    Place(LocationNode, c.Location, Math.Max(40.0f, c.Flag - c.Location - 6.0f), h);

    FlagButton.Position = new Vector2(c.Flag, (h - FlagWidth) / 2.0f);
  }

  private static void Place(TextNode node, float left, float width, float height)
  {
    node.Position = new Vector2(left, 0.0f);
    node.Size = new Vector2(width, height);
  }
}
