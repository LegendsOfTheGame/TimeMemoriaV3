using FFXIVClientStructs.FFXIV.Component.GUI;

namespace TimeMemoria.Windows.Native;

/// <summary>
/// Next Steps: one thing the character could do next for each goal, then the
/// oldest unfinished quests. Suggestions only. The row is never opened by the
/// plugin, and nothing here is ranked or coloured as good or bad.
/// </summary>
public sealed class NextStepsPanelNode : TabPanelNode
{
  public required INextStepsService Steps { get; init; }
  public required IDataService DataService { get; init; }

  private const float LineHeight = 18.0f;

  /// <summary>Taller than a line: the text sits at the bottom, so the rest is the gap above it.</summary>
  private const float HeadingHeight = 34.0f;

  private readonly ScrollingNode<StableVerticalListNode> _scroll;
  private readonly List<TextNode> _nodes = [];
  private List<(string Text, bool Heading)> _lines = [];

  public NextStepsPanelNode()
  {
    _scroll = new ScrollingNode<StableVerticalListNode> { IsVisible = true, AutoHideScrollBar = true };
    _scroll.ContentNode.FitContents = true;
    _scroll.AttachNode(this);
  }

  public override void OnShown() => Refresh();

  public override void Refresh()
  {
    List<(string Text, bool Heading)> lines = BuildLines();
    bool changed = !lines.SequenceEqual(_lines);
    _lines = lines;

    while (_nodes.Count < lines.Count)
    {
      TextNode node = new() { FontSize = NativeTheme.BodyFontSize, TextFlags = TextFlags.Ellipsis, IsVisible = true };
      _scroll.ContentNode.AddNode(node);
      _nodes.Add(node);
    }

    for (int i = 0; i < _nodes.Count; i++)
    {
      TextNode node = _nodes[i];
      // The theme can change while the window is open, so the colour is set each time.
      node.TextColor = NativeTheme.Text;
      if (!changed) continue;

      _scroll.ContentNode.SetHidden(node, i >= lines.Count);
      if (i >= lines.Count) continue;

      node.String = lines[i].Text;
      node.AlignmentType = lines[i].Heading ? AlignmentType.BottomLeft : AlignmentType.Left;
      NativeTheme.SetHeadingSize(node, lines[i].Heading);
    }

    if (changed) Layout();
  }

  protected override void OnSizeChanged()
  {
    base.OnSizeChanged();
    _scroll.Size = Size;
    Layout();
  }

  private void Layout()
  {
    for (int i = 0; i < _lines.Count && i < _nodes.Count; i++)
      _nodes[i].Size = new Vector2(Math.Max(Width - 24.0f, 0.0f), _lines[i].Heading ? HeadingHeight : LineHeight);

    // The list first, then the scroll range, as in Settings.
    _scroll.ContentNode.UpdateLayout();
    _scroll.UpdateLayout();
  }

  private List<(string Text, bool Heading)> BuildLines()
  {
    IReadOnlyList<NextStep> steps = Steps.GetSteps();
    IReadOnlyList<OldestQuest> oldest = DataService.OldestIncomplete;

    if (steps.Count == 0 && oldest.Count == 0) return [("Nothing to suggest right now.", false)];

    List<(string Text, bool Heading)> lines =
      [("Some things you could do next. These are suggestions, in no order of importance.", false)];

    foreach (NextStep step in steps)
    {
      lines.Add((step.Kind, true));
      lines.Add((step.Title, false));
      lines.Add((Join(step.Expansion, step.Meta), false));
      lines.Add((step.Why, false));
    }

    if (oldest.Count > 0)
    {
      lines.Add(("Oldest unfinished", true));
      foreach (OldestQuest entry in oldest)
        lines.Add((Join(entry.Quest.Title, $"Lv {entry.Quest.Level}", entry.Quest.Area), false));
    }

    return lines;
  }

  private static string Join(params string[] parts) => string.Join(" · ", parts.Where((p) => p.Length > 0));
}
