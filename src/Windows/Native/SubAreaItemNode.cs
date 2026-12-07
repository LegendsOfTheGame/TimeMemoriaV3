using FFXIVClientStructs.FFXIV.Component.GUI;

namespace TimeMemoria.Windows.Native;

/// <summary>
/// One sub-area of the selected row in the /tm v4 Progress tab, for example
/// "Lominsan Sidequests" under A Realm Reborn › Sidequests (Haven, 7 Dec 2026:
/// "can't access any of the sub areas"). A click opens the sub-area in the
/// same pane. The columns are the name, the count and the percentage, as in the
/// left tree.
///
/// Rows are pooled by <see cref="ListNode{T,TU}"/>, so <see cref="SetNodeData"/>
/// sets every field on every call.
/// </summary>
public class SubAreaItemNode : ListItemNode<QuestData>, IListItemNode
{
  public static float ItemHeight => 26.0f;

  /// <summary>
  /// The name to show for a row. Set by the pane: under a Categories row, each
  /// sub-area has the same name ("Sidequests"), so the pane names the expansion.
  /// </summary>
  public static Func<QuestData, string>? LabelOf { get; set; }

  private const float CountWidth = 90.0f;
  private const float PercentWidth = 56.0f;
  private const float ArrowWidth = 20.0f;
  private const float Left = 10.0f;
  private const float ScrollBarWidth = 16.0f;

  private TextNode NameNode { get; }
  private TextNode CountNode { get; }
  private TextNode PercentNode { get; }
  private TextNode ArrowNode { get; }

  public SubAreaItemNode()
  {
    NameNode = Column(AlignmentType.Left);
    CountNode = Column(AlignmentType.Right);
    PercentNode = Column(AlignmentType.Right);
    ArrowNode = Column(AlignmentType.Center);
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

  protected override void SetNodeData(QuestData itemData)
  {
    NameNode.String = LabelOf?.Invoke(itemData) ?? itemData.Title;
    NameNode.TextColor = NativeTheme.Text;
    CountNode.String = $"{itemData.NumComplete}/{itemData.Total}";
    CountNode.TextColor = NativeTheme.Text;
    PercentNode.String = itemData.Total > 0 ? $"{(int)(itemData.NumComplete * 100f / itemData.Total)}%" : "";
    PercentNode.TextColor = NativeTheme.Text;

    // An arrow on a row that has sub-areas of its own: a click goes one level
    // further down, not to a quest list.
    ArrowNode.String = itemData.Categories.Any((c) => !c.Hide) ? ">" : "";
    ArrowNode.TextColor = NativeTheme.Dimmed;
  }

  protected override void OnSizeChanged()
  {
    base.OnSizeChanged();

    float h = Height;
    float arrow = Width - ScrollBarWidth - ArrowWidth - 4.0f;
    float percent = arrow - PercentWidth - 4.0f;
    float count = percent - CountWidth - 8.0f;

    Place(NameNode, Left, Math.Max(40.0f, count - Left - 8.0f), h);
    Place(CountNode, count, CountWidth, h);
    Place(PercentNode, percent, PercentWidth, h);
    Place(ArrowNode, arrow, ArrowWidth, h);
  }

  private static void Place(TextNode node, float left, float width, float height)
  {
    node.Position = new Vector2(left, 0.0f);
    node.Size = new Vector2(width, height);
  }
}
