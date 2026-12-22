using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Text.ReadOnly;
using KamiToolKit.UI.ContextMenu;
using TimeMemoria.Features.HuntingLog;

namespace TimeMemoria.Windows.Native;

/// <summary>
/// The Hunting Log in the /tm v4 window: the native home of the classic /hunt
/// window (TMv4 R2, Haven, 7 Dec 2026). It shows the Hunting Log row of the
/// Specialities group while the feature is on.
///
/// The same content as the classic window: one summary entry per log, the
/// "Current class only" and "Current zone only" filters, a search, and one row
/// per monster with a flag button, and the gear set click on a class name in
/// the summary. A click on a column header sorts the rows.
/// </summary>
public class HuntingLogPanelNode : TabPanelNode
{
  public HuntingLogFeature? Hunting { get; set; }

  private const float LineHeight = 20.0f;
  private const float Gap = 6.0f;
  private const int SummaryNodeCount = 24;
  private const string Separator = "  ·  ";

  private readonly List<TextNode> _summary = [];
  private readonly TextNode _status;
  private readonly CheckboxNode _currentBox;
  private readonly CheckboxNode _zoneBox;
  private readonly TextInputNode _search;
  private readonly List<TextNode> _headers = [];
  private readonly ListNode<HuntTarget, HuntTargetItemNode> _list;

  private bool _currentOnly;
  private bool _zoneOnly;
  private string _query = "";

  /// <summary>Read once a second, as the classic window reads it: a read walks up to 120 sheet rows.</summary>
  private long _readSecond = -1;
  private List<HuntLogState> _logs = [];

  /// <summary>What the list shows now. The list is set again only when this changes, so it keeps its scroll.</summary>
  private string _shownKey = "";

  public HuntingLogPanelNode()
  {
    for (int i = 0; i < SummaryNodeCount; i++)
    {
      TextNode node = Text(AlignmentType.Left);
      node.TextFlags = TextFlags.None;  // Sized to its text: no ellipsis.
      node.IsVisible = false;
      int index = i;
      node.AddEvent(AtkEventType.MouseClick, () => OnSummaryClick(index));
      _summary.Add(node);
    }

    _status = Text(AlignmentType.Left);
    _status.TextColor = NativeTheme.Text;

    _currentBox = new CheckboxNode
    {
      Size = new Vector2(170.0f, 22.0f),
      String = "Current class only",
      IsVisible = true,
      OnChecked = (value) => { _currentOnly = value; Rebuild(); }
    };
    _currentBox.AttachNode(this);

    _zoneBox = new CheckboxNode
    {
      Size = new Vector2(170.0f, 22.0f),
      String = "Current zone only",
      IsVisible = true,
      OnChecked = (value) => { _zoneOnly = value; Rebuild(); }
    };
    _zoneBox.AttachNode(this);

    // No TextTooltip on the input: a tooltip stops a TextInputNode receiving
    // clicks (kamitoolkit-node-pitfalls).
    _search = new TextInputNode
    {
      Size = new Vector2(240.0f, 28.0f),
      ShowLimitText = false,
      PlaceholderString = "Search by class, monster or zone",
      IsVisible = true,
      OnInputReceived = (text) => { _query = text.ToString().Trim(); Rebuild(); }
    };
    _search.AttachNode(this);

    foreach ((string label, AlignmentType align) in new[]
             {
               ("Class", AlignmentType.Left), ("Task", AlignmentType.Left), ("Monster", AlignmentType.Left),
               ("Kills", AlignmentType.Center), ("Location", AlignmentType.Left), ("Map", AlignmentType.Center)
             })
    {
      TextNode header = Text(align);
      header.TextFlags = TextFlags.None;  // "Kills ▲" is wider than its column: no ellipsis.
      header.String = label;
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
    ShowSortHeaders();

    _list = new ListNode<HuntTarget, HuntTargetItemNode>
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
    HuntTargetItemNode.Hunting = Hunting;
    _readSecond = -1;
    _shownKey = "";
  }

  public override void Refresh()
  {
    long second = Environment.TickCount64 / 1000;
    if (second == _readSecond) return;
    _readSecond = second;

    _logs = Hunting is { IsLoggedIn: true } ? Hunting.ReadLogs() : [];
    Rebuild();
  }

  private Vector2 _laidOutSize;

  protected override void OnSizeChanged()
  {
    base.OnSizeChanged();
    if (Size == _laidOutSize) return;
    _laidOutSize = Size;
    _shownKey = "";
    Rebuild();
  }

  /// <summary>Lays out the summary, the filters and the list, and fills the list when its rows changed.</summary>
  private void Rebuild()
  {
    if (Width <= 0) return;

    float y = PlaceSummary();

    // The filters and the search on one row, as in the classic window. Set
    // only when they change: Rebuild runs on each typed letter, and a new
    // position or size on the search box while it had focus hid the typed
    // text (seen in game, 7 Dec 2026: the filter worked, the box stayed empty).
    Move(_currentBox, new Vector2(0.0f, y), _currentBox.Size);
    Move(_zoneBox, new Vector2(_currentBox.Width + Gap, y), _zoneBox.Size);
    float searchLeft = _currentBox.Width + Gap + _zoneBox.Width + Gap;
    Move(_search, new Vector2(searchLeft, y - 3.0f), new Vector2(Math.Max(160.0f, Width - searchLeft), 28.0f));
    y += 30.0f;

    List<HuntTarget> rows = Rows();
    string? empty = EmptyText(rows);

    _status.IsVisible = empty is not null;
    if (empty is not null)
    {
      _status.String = empty;
      _status.Position = new Vector2(8.0f, y);
      _status.Size = new Vector2(Width - 16.0f, LineHeight);
    }

    var c = HuntTargetItemNode.Columns(Width);
    float[] lefts = [c.Class, c.Task, c.Monster, c.Kills, c.Location, c.Flag - 8.0f];
    float[] widths =
    [
      HuntTargetItemNode.ClassWidth, HuntTargetItemNode.TaskWidth, HuntTargetItemNode.MonsterWidth,
      HuntTargetItemNode.KillsWidth, c.Flag - c.Location - 8.0f, HuntTargetItemNode.FlagWidth + 16.0f
    ];
    for (int i = 0; i < _headers.Count; i++)
    {
      _headers[i].Position = new Vector2(lefts[i], y);
      _headers[i].Size = new Vector2(widths[i], LineHeight);
      _headers[i].IsVisible = empty is null;
    }

    y += LineHeight + 2.0f;

    // A new size makes the ListNode dispose and build all its rows. Two of
    // those in one click crashed the game (crash 6 Dec 2026 21:53 local:
    // CountCollisionNodes on a freed row). So the list is placed under a
    // summary area of fixed height, and resized only when the panel resizes.
    Move(_list, new Vector2(0.0f, y), new Vector2(Width, Math.Max(LineHeight, Height - y)));
    _list.IsVisible = empty is null;

    string key = string.Join(";", rows.Select((t) => $"{t.Log.ClassId}:{t.TaskOrder}:{t.Monster}:{t.Killed}:{t.Log.IsCurrent}"));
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

  /// <summary>
  /// One entry per log, "Gladiator: rank 2 of 5, 8/10", wrapped onto as many
  /// lines as the width needs. The current class is green. Returns the y under it.
  /// </summary>
  private float PlaceSummary()
  {
    float x = 0.0f;
    float y = 0.0f;
    int used = 0;

    for (int i = 0; i < _logs.Count && used < _summary.Count; i++)
    {
      HuntLogState log = _logs[i];
      string name = Hunting?.ShortName(log) ?? log.Name;
      if (log.IsCurrent) name = $"▶{name}"; // the current class, marked without colour
      string text = log.IsComplete
        ? $"{name}: complete"
        : $"{name}: rank {log.Rank + 1} of {log.RankCount}, {log.TasksDone}/{log.TasksInRank}";
      if (i < _logs.Count - 1) text += Separator;

      _summaryLog[used] = log;
      TextNode node = _summary[used++];
      node.String = text;
      node.TextColor = NativeTheme.Text;

      // The gear set click: only a class with a gear set, and not the class worn now.
      List<HuntGearset> sets = log.IsCurrent || Hunting is null ? [] : Hunting.GearsetsFor(log.ClassId);
      node.ShowClickableCursor = sets.Count > 0;
      node.TextTooltip = sets.Count switch
      {
        0 => "",
        1 => $"Click to change to gear set {sets[0].Label}.",
        _ => $"Click to choose one of {sets.Count} gear sets for {log.Name}."
      };
      // Padding: the measured width was a little short, and the end was cut (seen 7 Dec 2026).
      float width = node.GetTextDrawSize(new ReadOnlySeString(text)).X + 12.0f;

      if (x > 0.0f && x + width > Width)
      {
        x = 0.0f;
        y += LineHeight;
      }

      node.Position = new Vector2(x, y);
      node.Size = new Vector2(width, LineHeight);
      node.IsVisible = true;
      x += width;
    }

    for (int i = used; i < _summary.Count; i++) _summary[i].IsVisible = false;

    // Fixed, so the list under it does not move when the logs are read (see Rebuild).
    return SummaryLines * LineHeight + Gap;
  }

  /// <summary>The summary area: four lines hold every class with the short names.</summary>
  private const int SummaryLines = 4;

  /// <summary>The log that each summary node shows now, for the click.</summary>
  private readonly HuntLogState?[] _summaryLog = new HuntLogState?[SummaryNodeCount];

  /// <summary>The game's own context menu, for a class with more than one gear set.</summary>
  private ContextMenu? _gearsetMenu;

  /// <summary>
  /// Prime Directive amendment of 22 Nov 2026, as in the classic window: only
  /// these summary names change class, nothing else in the pane. One set: the
  /// click equips it. Several (a Pugilist and a Monk set): the game's context
  /// menu lists them and the player picks; the plugin never chooses. No set, or
  /// the class worn now: the name is plain text. Equip is the game's own
  /// function; when the game refuses (combat, duty), it shows its own message.
  /// </summary>
  private void OnSummaryClick(int index)
  {
    if (Hunting is null || _summaryLog[index] is not { IsCurrent: false } log) return;

    List<HuntGearset> sets = Hunting.GearsetsFor(log.ClassId);
    if (sets.Count == 0) return;

    if (sets.Count == 1)
    {
      Hunting.Equip(sets[0]);
      return;
    }

    _gearsetMenu ??= new ContextMenu();
    _gearsetMenu.Clear();
    foreach (HuntGearset set in sets)
    {
      HuntGearset chosen = set;
      _gearsetMenu.AddItem(set.Label, () => Hunting.Equip(chosen));
    }
    _gearsetMenu.Open();
  }

  protected override void Dispose(bool isNativeDestructor)
  {
    // The game keeps a pointer to an open menu's handler, so close it before
    // the handler is freed. A click on it would otherwise call freed memory.
    _gearsetMenu?.Close();
    _gearsetMenu?.Dispose();
    _gearsetMenu = null;
    base.Dispose(isNativeDestructor);
  }

  private List<HuntTarget> Rows()
  {
    if (Hunting is null) return [];

    List<HuntTarget> rows = [.. _logs
      .Where((l) => !_currentOnly || l.IsCurrent)
      .SelectMany((l) => l.Needed)
      .Where((t) => !_zoneOnly || Hunting.IsInCurrentZone(t))
      .Where(Matches)];

    Comparison<HuntTarget> byLog = (a, b) => a.Log.Order != b.Log.Order
      ? a.Log.Order.CompareTo(b.Log.Order)
      : a.TaskOrder.CompareTo(b.TaskOrder);

    // The same keys as the classic window. Kills sorts by kills still needed.
    Comparison<HuntTarget> compare = _sortColumn switch
    {
      1 => (a, b) => string.Compare(Hunting.ShortTask(a), Hunting.ShortTask(b), StringComparison.OrdinalIgnoreCase),
      2 => (a, b) => string.Compare(a.Monster, b.Monster, StringComparison.OrdinalIgnoreCase),
      3 => (a, b) => (a.Needed - a.Killed).CompareTo(b.Needed - b.Killed),
      4 => (a, b) => string.Compare(LocationText(a), LocationText(b), StringComparison.OrdinalIgnoreCase),
      _ => byLog
    };

    rows.Sort((a, b) =>
    {
      int result = _sortDescending ? -compare(a, b) : compare(a, b);
      return result != 0 ? result : byLog(a, b);
    });
    return rows;
  }

  private static readonly string[] HeaderLabels = ["Class", "Task", "Monster", "Kills", "Location", "Map"];

  /// <summary>0 Class (the game's order), 1 Task, 2 Monster, 3 Kills, 4 Location.</summary>
  private int _sortColumn;
  private bool _sortDescending;

  private void OnHeaderClick(int column)
  {
    if (column == _sortColumn) _sortDescending = !_sortDescending;
    else
    {
      _sortColumn = column;
      _sortDescending = false;
    }

    ShowSortHeaders();
    Rebuild();
  }

  /// <summary>The sorted column has an arrow and the normal text colour; the others are dimmed.</summary>
  private void ShowSortHeaders()
  {
    for (int i = 0; i < _headers.Count; i++)
    {
      bool sorted = i == _sortColumn;
      _headers[i].String = sorted ? $"{HeaderLabels[i]} {(_sortDescending ? "▼" : "▲")}" : HeaderLabels[i];
      _headers[i].TextColor = sorted ? NativeTheme.Text : NativeTheme.Dimmed;
    }
  }

  private string LocationText(HuntTarget target)
    => Hunting?.PreferredLocation(target) is { } location ? Hunting.Describe(location) : "";

  private bool Matches(HuntTarget target)
  {
    if (_query.Length == 0 || Hunting is null) return true;
    // The full names and the short names ("Conjurer", "CNJ/WHM", "CNJ 32") all match.
    return target.Log.Name.Contains(_query, StringComparison.OrdinalIgnoreCase)
      || Hunting.ShortName(target.Log).Contains(_query, StringComparison.OrdinalIgnoreCase)
      || target.Task.Contains(_query, StringComparison.OrdinalIgnoreCase)
      || Hunting.ShortTask(target).Contains(_query, StringComparison.OrdinalIgnoreCase)
      || target.Monster.Contains(_query, StringComparison.OrdinalIgnoreCase)
      || target.Locations.Any((l) => Hunting.Describe(l).Contains(_query, StringComparison.OrdinalIgnoreCase));
  }

  /// <summary>The text in place of the list, with the same words as the classic window. Null when there are rows.</summary>
  private string? EmptyText(List<HuntTarget> rows)
  {
    if (Hunting is not { IsLoggedIn: true }) return "Log in to a character to see its Hunting Log.";
    if (_logs.Count == 0) return "The Hunting Log is not loaded yet.";
    if (rows.Count > 0) return null;
    if (_logs.All((l) => l.IsComplete)) return "Every Hunting Log on this character is complete.";
    return _zoneOnly && _query.Length == 0 ? "No monster you still need is in this zone." : "No monster matches.";
  }
}
