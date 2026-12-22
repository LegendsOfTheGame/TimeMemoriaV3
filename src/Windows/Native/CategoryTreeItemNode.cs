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

  /// <summary>
  /// A count and a percentage for a row that has no quest total, such as the
  /// collectables tallies ("366", no percentage) or Rested EXP (no count,
  /// "23.4%"). Either part can be empty. Read again on each tree update, so
  /// the figures follow the game. Static for the same reason as <see cref="IsDimmed"/>.
  /// </summary>
  public static Func<QuestData, (string Count, string Percent)?>? FiguresOf { get; set; }

  private TextNode NameNode { get; }

  /// <summary>
  /// The count and the percentage are two right-aligned columns, so counts
  /// line up on their last digit down the whole tree: "366" under the "16" of
  /// "13/16" (Haven, 6 Dec 2026).
  /// </summary>
  private TextNode CountNode { get; }
  private TextNode PercentNode { get; }

  public CategoryTreeItemNode()
  {
    NameNode = new TextNode { TextFlags = TextFlags.Ellipsis, FontSize = 12 };
    NameNode.AttachNode(this);

    CountNode = new TextNode { TextFlags = TextFlags.Ellipsis, FontSize = 12, AlignmentType = AlignmentType.Right };
    CountNode.AttachNode(this);

    PercentNode = new TextNode
    {
      TextFlags = TextFlags.Ellipsis,
      FontSize = 12,
      AlignmentType = AlignmentType.Right
    };
    PercentNode.AttachNode(this);
  }

  /// <summary>Called by the tree once a second: figures such as Rested EXP change while the row is on screen.</summary>
  public override void Update()
  {
    if (ItemData is not { } row) return;

    // Quest totals follow a recount too, not only the rows that have FiguresOf.
    (string count, string percent) = FiguresOf?.Invoke(row) ?? QuestFigures(row);
    bool renamed = NameNode.String.ToString() != row.Title;
    if (!renamed && CountNode.String.ToString() == count && PercentNode.String.ToString() == percent) return;

    NameNode.String = row.Title;
    CountNode.String = count;
    PercentNode.String = percent;
    SizeName();
  }

  /// <summary>
  /// "13/16" and "81%", or blank for a row with no total. Cut down, not rounded,
  /// the way the Overview tab does it: P0 rounded 1715/2200 to 78% while the
  /// Overview said 77%, and it could show 100% with quests still left.
  /// </summary>
  private static (string Count, string Percent) QuestFigures(QuestData row)
    => row.Total > 0
      ? ($"{(int)row.NumComplete}/{(int)row.Total}", $"{(int)(row.NumComplete * 100f / row.Total)}%")
      : ("", "");

  protected override void SetNodeData(QuestData itemData)
  {
    NameNode.String = itemData.Title;

    // A finished section used to turn green, which said it in colour alone; the
    // percentage beside it already reads 100%. Both use the theme's text colour,
    // set here so a theme change reaches pooled rows.
    NameNode.TextColor = CountNode.TextColor = PercentNode.TextColor =
      IsDimmed?.Invoke(itemData) == true ? NativeTheme.Dimmed : NativeTheme.Text;

    if (FiguresOf?.Invoke(itemData) is { } figures)
    {
      CountNode.String = figures.Count;
      PercentNode.String = figures.Percent;
      SizeName();
      return;
    }

    // Blank rather than an em dash where there is no percentage to show: a dash
    // only adds a column of marks. Count before percent, as the Overview tab
    // shows them (TMv4 parity, 6 Dec 2026).
    (CountNode.String, PercentNode.String) = QuestFigures(itemData);
    SizeName();
  }

  private const float CountWidth = 76.0f;
  private const float PercentWidth = 52.0f;
  private const float ColumnGap = 8.0f;

  /// <summary>
  /// The name ends where the first figure starts. A row with no count gives its
  /// name the count column too: "The Heat of Battle III" was cut off when the
  /// columns were split (seen in game, 6 Dec 2026).
  /// </summary>
  private void SizeName()
  {
    float percentLeft = Width - PercentWidth - 4.0f;
    float countLeft = percentLeft - ColumnGap - CountWidth;

    float end = !CountNode.String.IsEmpty ? countLeft
      : !PercentNode.String.IsEmpty ? percentLeft - ColumnGap
      : Width - 4.0f;

    NameNode.Size = new Vector2(Math.Max(1.0f, end - 14.0f), Height);
  }

  protected override void OnSizeChanged()
  {
    base.OnSizeChanged();

    // Wide enough for "1628/2106" and for "100%" or "23.4%".
    float percentLeft = Width - PercentWidth - 4.0f;
    float countLeft = percentLeft - ColumnGap - CountWidth;

    SizeName();
    NameNode.Position = new Vector2(10.0f, 0.0f);

    CountNode.Size = new Vector2(CountWidth, Height);
    CountNode.Position = new Vector2(countLeft, 0.0f);

    PercentNode.Size = new Vector2(PercentWidth, Height);
    PercentNode.Position = new Vector2(percentLeft, 0.0f);
  }
}
