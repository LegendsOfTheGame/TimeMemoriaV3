using FFXIVClientStructs.FFXIV.Component.GUI;

namespace TimeMemoria.Windows.Native;

/// <summary>
/// The Rested EXP row of Active Bonuses: the pool now, the last 5 minutes, the
/// change while logged out, and this session. Moved from the Merged plugin's
/// Rested tab (Haven, 6 Dec 2026), without the hours to a full bar: no
/// countdowns (Prime Directive).
///
/// A fixed set of lines, each with four columns: label, detail, units and
/// percent of a full bar. Refresh sets the text once a second.
/// </summary>
public class RestedPanelNode : TabPanelNode
{
  private const float LineHeight = 20.0f;
  private const float HeadingHeight = 24.0f;
  private const float LabelWidth = 90.0f;
  private const float DetailWidth = 150.0f;
  private const float UnitsWidth = 140.0f;
  private const float PercentWidth = 90.0f;

  public required IRestedService Rested { get; init; }

  /// <summary>Each line: heading, plain text or a row of four columns.</summary>
  private readonly List<(TextNode Label, TextNode Detail, TextNode Units, TextNode Percent)> _lines = [];

  private const int Lines = 22;

  public RestedPanelNode()
  {
    for (int i = 0; i < Lines; i++)
      _lines.Add((Column(), Column(), Column(AlignmentType.Right), Column(AlignmentType.Right)));
  }

  private TextNode Column(AlignmentType align = AlignmentType.Left)
  {
    TextNode node = new()
    {
      FontType = FontType.Axis,
      FontSize = NativeTheme.BodyFontSize,
      AlignmentType = align,
      TextFlags = TextFlags.Ellipsis,
      TextColor = NativeTheme.Text,
      IsVisible = false
    };
    node.AttachNode(this);
    return node;
  }

  public override void OnShown() => Refresh();

  private int _line;
  private float _y;

  public override void Refresh()
  {
    _line = 0;
    _y = 0.0f;

    RestedReading? r = Rested.Read();
    if (r is null)
    {
      Text("Log in to see the rested EXP pool.");
      HideRest();
      return;
    }

    Heading("Now");
    Row("Pool", $"{r.Units / RestedService.UnitsPerLevel:F2} levels", $"{r.Units:N0} units", Percent(r.Units));
    Row("Sanctuary", r.Sanctuary ? "Yes, the pool grows" : "No", "", "");
    Text("A full bar is 604,800 units (3 levels). This is the cap. Percentages are of a full bar.", dimmed: true);

    Heading(r.RecentCovered >= TimeSpan.FromMinutes(5)
      ? "Last 5 minutes"
      : $"Last 5 minutes (only {(int)r.RecentCovered.TotalMinutes}m {r.RecentCovered.Seconds:00}s read since login or load)");
    Changes(r.Recent);
    Text("In a sanctuary with no EXP earned, the net is +300 units (1 unit per second).", dimmed: true);

    Heading("While logged out");
    if (r is { LogoutUnits: { } outUnits, LogoutUtc: { } outUtc, LoginUnits: { } inUnits, LoginUtc: { } inUtc })
    {
      long change = (long)inUnits - outUnits;
      TimeSpan away = inUtc - outUtc;
      Row("Logout", Local(outUtc), $"{outUnits:N0} units", Percent(outUnits));
      Row("Login", Local(inUtc), $"{inUnits:N0} units", Percent(inUnits));
      Row("Change", $"{(int)away.TotalHours}h {away.Minutes:00}m away", $"{Signed(change)} units", SignedPercent(change));
    }
    else
    {
      Text("Nothing recorded yet. The first logout and the login after it fill this in.", dimmed: true);
    }

    Heading(r.LoginUtc is { } since ? $"This session (since login at {Local(since)})" : "This session");
    Changes(r.Session);
    Text("A plugin reload continues the session. Only a logout ends it.", dimmed: true);

    HideRest();
  }

  private void Changes(RestedChange change)
  {
    Row("Gained", "", $"{Signed(change.Gained)} units", SignedPercent(change.Gained));
    Row("Lost", "", $"{Signed(-change.Lost)} units", SignedPercent(-change.Lost));
    Row("Net", "", $"{Signed(change.Net)} units", SignedPercent(change.Net));
  }

  private static string Percent(double units) => $"{units / RestedService.UnitsPerFullBar * 100:F3}%";
  private static string SignedPercent(double units) => $"{units / RestedService.UnitsPerFullBar * 100:+0.000;-0.000;0.000}%";
  private static string Signed(long units) => units.ToString("+#,0;-#,0;0");
  private static string Local(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("d MMM HH:mm");

  private void Heading(string text)
  {
    if (_line >= _lines.Count) return;
    if (_line > 0) _y += NativeTheme.HeadingGap;

    var (label, detail, units, percent) = _lines[_line++];
    Place(label, 0.0f, Width, HeadingHeight, text);
    label.FontType = NativeTheme.HeadingFont;
    label.FontSize = NativeTheme.HeadingFontSize;
    label.TextColor = NativeTheme.Text;
    detail.IsVisible = units.IsVisible = percent.IsVisible = false;
    _y += HeadingHeight;
  }

  private void Text(string text, bool dimmed = false)
  {
    if (_line >= _lines.Count) return;

    var (label, detail, units, percent) = _lines[_line++];
    Place(label, 12.0f, Width - 12.0f, LineHeight, text);
    label.TextColor = dimmed ? NativeTheme.Dimmed : NativeTheme.Text;
    detail.IsVisible = units.IsVisible = percent.IsVisible = false;
    _y += LineHeight;
  }

  private void Row(string labelText, string detailText, string unitsText, string percentText)
  {
    if (_line >= _lines.Count) return;

    var (label, detail, units, percent) = _lines[_line++];
    float x = 12.0f;
    Place(label, x, LabelWidth, LineHeight, labelText);
    label.TextColor = NativeTheme.Text;
    x += LabelWidth;
    Place(detail, x, DetailWidth, LineHeight, detailText);
    x += DetailWidth;
    Place(units, x, UnitsWidth, LineHeight, unitsText);
    x += UnitsWidth;
    Place(percent, x, PercentWidth, LineHeight, percentText);
    _y += LineHeight;
  }

  private void Place(TextNode node, float x, float width, float height, string text)
  {
    node.FontType = FontType.Axis;
    node.FontSize = NativeTheme.BodyFontSize;
    node.Position = new Vector2(x, _y);
    node.Size = new Vector2(Math.Max(1.0f, width), height);
    node.String = text;
    node.IsVisible = true;
  }

  private void HideRest()
  {
    for (int i = _line; i < _lines.Count; i++)
    {
      var (label, detail, units, percent) = _lines[i];
      label.IsVisible = detail.IsVisible = units.IsVisible = percent.IsVisible = false;
    }
  }
}
