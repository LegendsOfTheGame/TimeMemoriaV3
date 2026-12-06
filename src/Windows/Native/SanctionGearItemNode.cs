using FFXIVClientStructs.FFXIV.Component.GUI;

namespace TimeMemoria.Windows.Native;

/// <summary>
/// One piece of Sanction gear in the Sanction pane. The row is built like the
/// game's Grand Company Delivery Missions list (Haven, 6 Dec 2026): the item
/// icon, the item name in its rarity colour, then columns.
///
/// Rows are pooled by <see cref="ListNode{T,TU}"/>, so <see cref="SetNodeData"/>
/// sets every field on every call.
/// </summary>
public class SanctionGearItemNode : ListItemNode<SanctionGear>, IListItemNode
{
  public static float ItemHeight => 24.0f;

  /// <summary>Column widths, shared with the header row in the Sanction pane.</summary>
  public const float IconWidth = 22.0f;
  public const float LevelWidth = 50.0f;
  public const float ItemLevelWidth = 86.0f;
  public const float JobsWidth = 170.0f;

  /// <summary>Left edge of the name column, also used by the header row.</summary>
  public const float NameLeft = 8.0f + IconWidth + 6.0f;

  private IconImageNode IconNode { get; }
  private TextNode NameNode { get; }
  private TextNode LevelNode { get; }
  private TextNode ItemLevelNode { get; }
  private TextNode JobsNode { get; }

  public SanctionGearItemNode()
  {
    IconNode = new IconImageNode { TextureSize = new Vector2(32.0f, 32.0f), FitTexture = true };
    IconNode.AttachNode(this);

    NameNode = Column(AlignmentType.Left);
    LevelNode = Column(AlignmentType.Center);
    ItemLevelNode = Column(AlignmentType.Center);
    JobsNode = Column(AlignmentType.Left);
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

  /// <summary>
  /// The game's item name colour for a rarity. The game colours an item link
  /// with UIColor row 0x223 + rarity × 2 (as Dalamud's SeStringBuilder does).
  /// </summary>
  private static Vector4 RarityColor(byte rarity)
    => rarity <= 1 ? NativeTheme.Text : ColorHelper.GetColor(0x223u + rarity * 2u);

  protected override void SetNodeData(SanctionGear itemData)
  {
    IconNode.IconId = itemData.Icon;
    NameNode.String = itemData.Name;
    NameNode.TextColor = RarityColor(itemData.Rarity);
    LevelNode.String = itemData.Level.ToString();
    LevelNode.TextColor = NativeTheme.Text;
    ItemLevelNode.String = itemData.ItemLevel.ToString();
    ItemLevelNode.TextColor = NativeTheme.Text;
    JobsNode.String = itemData.Jobs;
    JobsNode.TextColor = NativeTheme.Text;
  }

  protected override void OnSizeChanged()
  {
    base.OnSizeChanged();
    Layout();
  }

  /// <summary>
  /// Name, level, item level and classes, left to right. The list's scroll bar
  /// takes the last 16 pixels of the row width.
  /// </summary>
  private void Layout()
  {
    float h = Height;
    IconNode.Size = new Vector2(IconWidth, IconWidth);
    IconNode.Position = new Vector2(8.0f, (h - IconWidth) / 2.0f);

    float jobsLeft = Width - 16.0f - JobsWidth;
    float itemLevelLeft = jobsLeft - ItemLevelWidth;
    float levelLeft = itemLevelLeft - LevelWidth;

    NameNode.Position = new Vector2(NameLeft, 0.0f);
    NameNode.Size = new Vector2(Math.Max(40.0f, levelLeft - NameLeft - 4.0f), h);

    LevelNode.Position = new Vector2(levelLeft, 0.0f);
    LevelNode.Size = new Vector2(LevelWidth, h);

    ItemLevelNode.Position = new Vector2(itemLevelLeft, 0.0f);
    ItemLevelNode.Size = new Vector2(ItemLevelWidth, h);

    JobsNode.Position = new Vector2(jobsLeft, 0.0f);
    JobsNode.Size = new Vector2(JobsWidth, h);
  }
}
