using FFXIVClientStructs.FFXIV.Component.GUI;

namespace TimeMemoria.Windows.Native;

/// <summary>One line of the Quest Wiki Links pane. A null <see cref="Search"/> is a heading that opens nothing.</summary>
public sealed record WikiLine(WikiLineKind Kind, string Text, string? Search, int Indent);

public enum WikiLineKind
{
  /// <summary>An expansion, or "Levequests". A click opens its wiki page.</summary>
  Section,

  /// <summary>A place, a society or a levemete town. Not a link.</summary>
  Group,

  /// <summary>A quest or a leve. A click opens its wiki page.</summary>
  Entry
}

/// <summary>
/// One line in the native Quest Wiki Links pane (TMv4 R2, Haven, 7 Dec 2026),
/// in the colours of the classic /tmwiki window: an expansion in blue, a place
/// dimmed, a quest in the normal text colour.
///
/// No tooltip on the text: the pane opens the page on a click of the row, and a
/// tooltip node on top of the row can take that click.
/// </summary>
public class WikiLineItemNode : ListItemNode<WikiLine>, IListItemNode
{
  public static float ItemHeight => 22.0f;

  /// <summary>The heading colour of the classic window.</summary>
  public static readonly Vector4 SectionColour = new(0.5f, 0.8f, 1.0f, 1.0f);

  private const float Left = 8.0f;
  private const float IndentWidth = 16.0f;
  private const float ScrollBarWidth = 16.0f;

  private TextNode TextNode { get; }
  private int _indent;

  public WikiLineItemNode()
  {
    TextNode = new TextNode
    {
      TextFlags = TextFlags.Ellipsis,
      FontSize = NativeTheme.BodyFontSize,
      AlignmentType = AlignmentType.Left,
      TextColor = NativeTheme.Text
    };
    TextNode.AttachNode(this);
  }

  protected override void SetNodeData(WikiLine itemData)
  {
    TextNode.String = itemData.Text;
    TextNode.TextColor = itemData.Kind switch
    {
      WikiLineKind.Section => SectionColour,
      WikiLineKind.Group => NativeTheme.Dimmed,
      _ => NativeTheme.Text
    };

    _indent = itemData.Indent;
    Layout();
  }

  protected override void OnSizeChanged()
  {
    base.OnSizeChanged();
    Layout();
  }

  private void Layout()
  {
    float left = Left + _indent * IndentWidth;
    TextNode.Position = new Vector2(left, 0.0f);
    TextNode.Size = new Vector2(Math.Max(40.0f, Width - left - ScrollBarWidth - 4.0f), Height);
  }
}
