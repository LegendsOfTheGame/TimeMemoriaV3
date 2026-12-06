namespace TimeMemoria.Windows.Native;

/// <summary>
/// A vertical list that skips only the rows that this plugin hid.
///
/// KamiToolKit's VerticalListNode skips every row whose game Visible flag is
/// off at layout time. Inside the Settings scroll area that flag changed
/// without any action by the plugin, so each layout skipped different rows:
/// rows drew over each other and the scroll position jumped (layout log and
/// screen recording from the TMv4 preview, 6 Dec 2026). This list reads
/// <see cref="Hidden"/> in place of the flag, so the same rows always give the
/// same layout.
/// </summary>
public class StableVerticalListNode : VerticalListNode
{
  /// <summary>Rows to leave out of the layout. Change it with <see cref="SetHidden"/>.</summary>
  private readonly HashSet<NodeBase> _hidden = [];

  /// <summary>
  /// Hides or shows a row, and records it for the layout. Returns true when
  /// the row changed, so the caller lays out the list again.
  /// </summary>
  public bool SetHidden(NodeBase node, bool hidden)
  {
    node.IsVisible = !hidden;
    return hidden ? _hidden.Add(node) : _hidden.Remove(node);
  }

  private bool Shown(NodeBase node) => !_hidden.Contains(node);

  protected override void OnUpdateSizes()
  {
    if (StretchWidth)
      foreach (NodeBase node in NodeList)
        node.Width = Width;

    if (FitContents)
      Height = Math.Max(0.0f, NodeList.Sum((node) => Shown(node) ? node.Height + ItemSpacing : 0.0f) + FirstItemSpacing - ItemSpacing);
  }

  /// <summary>Top anchor and left alignment only: the Settings list uses nothing else.</summary>
  protected override void OnUpdateLayout()
  {
    float y = FirstItemSpacing;

    foreach (NodeBase node in NodeList)
    {
      if (!Shown(node)) continue;

      node.Y = y;
      if (!StretchWidth) node.X = 0.0f;
      y += node.Height + ItemSpacing;
    }
  }
}
