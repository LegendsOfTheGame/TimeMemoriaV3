using FFXIVClientStructs.FFXIV.Component.GUI;

namespace TimeMemoria.Windows.Native;

/// <summary>
/// A selectable branch of the quest tree — a category or a genre — shown as its
/// name with how much of it is done.
///
/// The left panel navigates; it does not list quests. Selecting one of these
/// fills the panel on the right, which is the same split the ImGui window uses.
/// </summary>
public class CategoryTreeItemNode : TreeListItemNode<QuestData>, IListItemNode
{
  public static float ItemHeight => 24.0f;

  /// <summary>
  /// Rows to draw in the theme's dimmed colour, such as categories left out of
  /// the totals. Static because the tree builds rows through a parameterless
  /// constructor. The row keeps its words ("not counted"), so the dimming is
  /// never the only sign.
  /// </summary>
  public static Func<QuestData, bool>? IsDimmed { get; set; }

  private TextNode NameNode { get; }
  private TextNode PercentNode { get; }

  public CategoryTreeItemNode()
  {
    NameNode = new TextNode { TextFlags = TextFlags.Ellipsis, FontSize = 12 };
    NameNode.AttachNode(this);

    PercentNode = new TextNode
    {
      TextFlags = TextFlags.Ellipsis,
      FontSize = 12,
      AlignmentType = AlignmentType.Right
    };
    PercentNode.AttachNode(this);
  }

  protected override void SetNodeData(QuestData itemData)
  {
    NameNode.String = itemData.Title;

    // A finished section used to turn green, which said it in colour alone; the
    // percentage beside it already reads 100%. Both use the theme's text colour,
    // set here so a theme change reaches pooled rows.
    NameNode.TextColor = PercentNode.TextColor =
      IsDimmed?.Invoke(itemData) == true ? NativeTheme.Dimmed : NativeTheme.Text;

    // Blank rather than an em dash where there is no percentage to show. The dash
    // was meant to read as "not applicable", but the only rows without a total are
    // the synthetic bundles — Oldest unfinished, Job Quests — where a reader is not
    // wondering about a missing figure in the first place. It just added a column of
    // marks down a panel whose other rows all carry real numbers.
    // Cut down, not rounded, the way the Overview tab does it. P0 rounded
    // 1715/2200 to 78% while the Overview and the TMv4 preview said 77%, and it
    // could show 100% with quests still left.
    // Count before percent, as the Overview tab shows them (TMv4 parity, 6 Dec 2026).
    PercentNode.String = itemData.Total > 0
      ? $"{(int)itemData.NumComplete}/{(int)itemData.Total}   {(int)(itemData.NumComplete * 100f / itemData.Total)}%"
      : "";
  }

  protected override void OnSizeChanged()
  {
    base.OnSizeChanged();

    // Wide enough for "1628/2106   77%".
    const float percentWidth = 120.0f;

    NameNode.Size = new Vector2(Width - percentWidth - 14.0f, Height);
    NameNode.Position = new Vector2(10.0f, 0.0f);

    PercentNode.Size = new Vector2(percentWidth, Height);
    PercentNode.Position = new Vector2(Width - percentWidth - 4.0f, 0.0f);
  }
}
