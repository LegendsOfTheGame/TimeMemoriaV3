using FFXIVClientStructs.FFXIV.Component.GUI;
using TimeMemoria.Features.Bestiary;

namespace TimeMemoria.Windows.Native;

/// <summary>
/// The Master's Bestiary in the /tm v4 window: the native home of the classic
/// /tm bestiary window (TMv4 R2, Haven, 7 Dec 2026). It shows the Master's
/// Bestiary row of the Specialities group while the feature is on.
///
/// The same content as the classic window: the captured count, a search, and
/// one row per beast with a flag button. A click on a column header sorts the
/// rows. /bmap still opens the game's own Master's Bestiary; this panel opens
/// nothing of the game's.
/// </summary>
public class BestiaryPanelNode : TabPanelNode
{
  public BestiaryFeature? Bestiary { get; set; }

  private const float LineHeight = 20.0f;
  private const float Gap = 6.0f;

  private readonly TextNode _count;
  private readonly TextNode _status;
  private readonly TextInputNode _search;
  private readonly CheckboxNode _hideBox;
  private readonly List<TextNode> _headers = [];
  private readonly IconImageNode _capturedHeader;
  private readonly ListNode<Beast, BeastItemNode> _list;

  private string _query = "";
  private bool _hideCaptured;

  /// <summary>What the list shows now. The list is set again only when this changes, so it keeps its scroll.</summary>
  private string _shownKey = "";

  private static readonly string[] HeaderLabels = ["No.", "Name", "Tamed From", "Lvl", "Captured", "Location", "Map"];

  /// <summary>0 No. (the game's order), 1 Name, 2 Tamed From, 3 Lvl, 4 Captured, 5 Location.</summary>
  private int _sortColumn;
  private const int CapturedColumn = 4;
  private bool _sortDescending;

  public BestiaryPanelNode()
  {
    _count = Text(AlignmentType.Left);
    _status = Text(AlignmentType.Left);
    _status.TextColor = NativeTheme.Dimmed;

    // No TextTooltip on the input: a tooltip stops a TextInputNode receiving
    // clicks (kamitoolkit-node-pitfalls).
    _search = new TextInputNode
    {
      Size = new Vector2(240.0f, 28.0f),
      ShowLimitText = false,
      PlaceholderString = "Search by name, enemy or zone",
      IsVisible = true,
      OnInputReceived = (text) => { _query = text.ToString().Trim(); Rebuild(); }
    };
    _search.AttachNode(this);

    // Haven, 7 Dec 2026: "There should be a hide collected option".
    _hideBox = new CheckboxNode
    {
      Size = new Vector2(150.0f, 22.0f),
      String = "Hide captured",
      IsVisible = true,
      OnChecked = (value) => { _hideCaptured = value; Rebuild(); }
    };
    _hideBox.AttachNode(this);

    for (int i = 0; i < HeaderLabels.Length; i++)
    {
      TextNode header = Text(i is 0 ? AlignmentType.Right : i is 3 or 4 or 6 ? AlignmentType.Center : AlignmentType.Left);
      header.TextFlags = TextFlags.None;  // "Lvl ▲" is wider than its column: no ellipsis.
      header.TextColor = NativeTheme.Dimmed;
      _headers.Add(header);
    }

    // Every header but Map sorts, as in the classic window. A second click on
    // the same header turns the order round.
    for (int i = 0; i < HeaderLabels.Length - 1; i++)
    {
      int column = i;
      _headers[i].ShowClickableCursor = true;
      _headers[i].TextTooltip = $"Sort by {HeaderLabels[i]}. Click again to reverse.";
      _headers[i].AddEvent(AtkEventType.MouseClick, () => OnHeaderClick(column));
    }
    // The Captured header is the check mark, as in the rows. The text node
    // under it stays, for the click and the tooltip.
    _capturedHeader = BeastItemNode.CheckMark();
    _capturedHeader.AttachNode(this);
    ShowSortHeaders();

    _list = new ListNode<Beast, BeastItemNode>
    {
      IsVisible = true,
      ShowPlaceholderString = false,
      Options = []
    };
    _list.AttachNode(this);
  }

  private TextNode Text(AlignmentType align)
  {
    TextNode node = new()
    {
      FontSize = NativeTheme.BodyFontSize,
      AlignmentType = align,
      TextColor = NativeTheme.Text,
      TextFlags = TextFlags.Ellipsis,
      IsVisible = true
    };
    node.AttachNode(this);
    return node;
  }

  public override void OnShown()
  {
    BeastItemNode.Bestiary = Bestiary;
    _shownKey = "";
  }

  /// <summary>Once a second: the Captured column can change while the pane is open.</summary>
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

  /// <summary>Lays out the count, the search and the list, and fills the list when its rows changed.</summary>
  private void Rebuild()
  {
    if (Width <= 0) return;

    List<Beast> beasts = Bestiary?.Beasts ?? [];
    bool ready = Bestiary?.CaptureStateReady ?? false;

    // The count on the first line and the search under it. Set only when they
    // change: a new position or size on the search box while it has focus
    // hides the typed text (see HuntingLogPanelNode).
    _count.String = !ready
      ? "Capture state is not loaded yet. Open the Master's Bestiary in game once to load it."
      : $"Captured {beasts.Count(Bestiary!.IsCaptured)} of {beasts.Count}";
    _count.TextColor = ready ? NativeTheme.Text : NativeTheme.Dimmed;
    Move(_count, new Vector2(0.0f, 0.0f), new Vector2(Width, LineHeight));
    Move(_hideBox, new Vector2(0.0f, LineHeight + 5.0f), _hideBox.Size);
    Move(_search, new Vector2(_hideBox.Width + Gap, LineHeight + 2.0f),
      new Vector2(Math.Max(160.0f, Math.Min(Width - _hideBox.Width - Gap, 360.0f)), 28.0f));
    float y = LineHeight + 2.0f + 28.0f + Gap;

    List<Beast> rows = Rows(beasts);
    string? empty = EmptyText(beasts, rows, _hideCaptured && ready && _query.Length == 0);

    // In place of the headers and the list, so the list never moves (see below).
    _status.IsVisible = empty is not null;
    if (empty is not null)
    {
      _status.String = empty;
      _status.Position = new Vector2(8.0f, y);
      _status.Size = new Vector2(Width - 16.0f, LineHeight);
    }

    // Without the capture list, the rows still show: only Captured reads "?".
    bool showRows = empty is null;
    var c = BeastItemNode.Columns(Width);
    float[] lefts = [c.No, c.Name, c.Source, c.Level, c.Captured, c.Location, c.Flag - 8.0f];
    float[] widths =
    [
      BeastItemNode.NoWidth, BeastItemNode.NameWidth, BeastItemNode.SourceWidth, BeastItemNode.LevelWidth,
      BeastItemNode.CapturedWidth, c.Flag - c.Location - 8.0f, BeastItemNode.FlagWidth + 16.0f
    ];
    for (int i = 0; i < _headers.Count; i++)
    {
      _headers[i].Position = new Vector2(lefts[i], y);
      _headers[i].Size = new Vector2(widths[i], LineHeight);
      _headers[i].IsVisible = showRows;
    }

    _capturedHeader.Position = new Vector2(c.Captured + (BeastItemNode.CapturedWidth - BeastItemNode.CheckSize) / 2.0f,
      y + (LineHeight - BeastItemNode.CheckSize) / 2.0f);
    _capturedHeader.IsVisible = showRows;

    y += LineHeight + 2.0f;

    // Resized only when the panel resizes: a new size makes the ListNode build
    // all its rows again, and two of those in one click crashed the game (see
    // HuntingLogPanelNode).
    Move(_list, new Vector2(0.0f, y), new Vector2(Width, Math.Max(LineHeight, Height - y)));
    _list.IsVisible = showRows;

    string key = $"{ready};" + string.Join(";", rows.Select((b) => $"{b.No}:{(ready && Bestiary!.IsCaptured(b) ? 1 : 0)}"));
    if (key == _shownKey) return;
    _shownKey = key;
    _list.Options = rows;
  }

  /// <summary>Sets a position and a size only when they differ from the current ones.</summary>
  private static void Move(NodeBase node, Vector2 position, Vector2 size)
  {
    if (node.Position != position) node.Position = position;
    if (node.Size != size) node.Size = size;
  }

  private List<Beast> Rows(List<Beast> beasts)
  {
    // Before the capture list arrives, nothing reads as captured, so nothing is hidden.
    List<Beast> rows = [.. beasts.Where(Matches)
      .Where((b) => !_hideCaptured || Bestiary is null || !Bestiary.IsCaptured(b))];
    if (Bestiary is null) return rows;

    Comparison<Beast> compare = _sortColumn switch
    {
      1 => (a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase),
      2 => (a, b) => string.Compare(a.Source, b.Source, StringComparison.OrdinalIgnoreCase),
      3 => (a, b) => a.MinLevel.CompareTo(b.MinLevel),
      4 => (a, b) => Bestiary.IsCaptured(a).CompareTo(Bestiary.IsCaptured(b)),
      5 => (a, b) => string.Compare(a.LocationText, b.LocationText, StringComparison.OrdinalIgnoreCase),
      _ => (a, b) => a.No.CompareTo(b.No)
    };

    rows.Sort((a, b) =>
    {
      int result = _sortDescending ? -compare(a, b) : compare(a, b);
      return result != 0 ? result : a.No.CompareTo(b.No);
    });
    return rows;
  }

  private bool Matches(Beast beast)
    => _query.Length == 0
      || beast.Name.Contains(_query, StringComparison.OrdinalIgnoreCase)
      || beast.Source.Contains(_query, StringComparison.OrdinalIgnoreCase)
      || beast.LocationText.Contains(_query, StringComparison.OrdinalIgnoreCase);

  private void OnHeaderClick(int column)
  {
    if (column == _sortColumn) _sortDescending = !_sortDescending;
    else
    {
      _sortColumn = column;
      _sortDescending = false;
    }

    ShowSortHeaders();
    _shownKey = "";
    Rebuild();
  }

  /// <summary>The sorted column has an arrow and the normal text colour; the others are dimmed.</summary>
  private void ShowSortHeaders()
  {
    for (int i = 0; i < _headers.Count; i++)
    {
      bool sorted = i == _sortColumn;
      string arrow = _sortDescending ? "▼" : "▲";
      // Captured shows the check mark; the arrow goes to its right.
      _headers[i].String = i == CapturedColumn ? (sorted ? $"      {arrow}" : "")
        : sorted ? $"{HeaderLabels[i]} {arrow}" : HeaderLabels[i];
      _headers[i].TextColor = sorted ? NativeTheme.Text : NativeTheme.Dimmed;
    }
  }

  /// <summary>The text in place of the list, with the same words as the classic window. Null when there are rows.</summary>
  private static string? EmptyText(List<Beast> beasts, List<Beast> rows, bool allHidden)
  {
    if (beasts.Count == 0) return "The beast list could not be loaded. See /xllog for the reason.";
    if (rows.Count > 0) return null;
    return allHidden ? "Every beast is captured." : "No beast matches.";
  }
}
