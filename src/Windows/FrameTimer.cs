#if DEBUG
namespace TimeMemoria.Windows;

/// <summary>
/// Debug builds only. Measures the CPU time that a main window spends on each
/// frame, so the classic (ImGui) window and the native (KamiToolKit) window can
/// be compared on the same tab.
///
/// It measures only the plugin's own work: the quest recount and the build of
/// the visible tab. It does not measure the render after that work. ImGui draw
/// lists are rendered by Dalamud, and native nodes are rendered by the game.
///
/// Every <see cref="ReportSeconds"/> seconds, and on each tab change, it writes
/// one line per segment to the Dalamud log:
/// <c>[FrameTimer] classic/Overview 600 frames | update avg 0.012 ms max 0.050 ms (600 runs)</c>.
/// "avg" is the total divided by all frames, so a segment that runs only once
/// per second (the native refresh) shows its true cost per frame.
/// </summary>
public sealed class FrameTimer(string window, ILogger logger)
{
  private const double ReportSeconds = 10.0;

  private sealed class Segment
  {
    public long Total;
    public long Max;
    public int Runs;
  }

  private readonly Dictionary<string, Segment> _segments = [];
  private string _tab = "";
  private int _frames;
  private long _periodStart = Stopwatch.GetTimestamp();

  /// <summary>
  /// This frame's measurements. They are held until <see cref="EndFrame"/>,
  /// because the classic window knows its tab only after it has drawn it. A
  /// frame that changes the tab must go to the new tab, not the old one.
  /// </summary>
  private readonly List<(string Segment, long Elapsed)> _pending = [];

  /// <summary>Records the time since <paramref name="start"/> for a segment.</summary>
  public void Add(string segment, long start) => _pending.Add((segment, Stopwatch.GetTimestamp() - start));

  /// <summary>Call once at the end of each frame, with the tab that frame drew.</summary>
  public void EndFrame(string tab)
  {
    if (tab != _tab)
    {
      Report();
      _tab = tab;
    }

    foreach ((string segment, long elapsed) in _pending)
    {
      if (!_segments.TryGetValue(segment, out Segment? s))
        _segments[segment] = s = new Segment();

      s.Total += elapsed;
      s.Runs++;
      if (elapsed > s.Max) s.Max = elapsed;
    }

    _pending.Clear();
    _frames++;

    if (Stopwatch.GetElapsedTime(_periodStart).TotalSeconds >= ReportSeconds)
      Report();
  }

  /// <summary>
  /// Call when the window closes. Without it, a window open for less than
  /// <see cref="ReportSeconds"/> seconds writes nothing.
  /// </summary>
  public void Flush()
  {
    Report();
    _tab = "";
  }

  private void Report()
  {
    if (_frames > 0 && _tab.Length > 0)
    {
      StringBuilder line = new($"[FrameTimer] {window}/{_tab} {_frames} frames");

      foreach ((string name, Segment s) in _segments)
      {
        double avg = Milliseconds(s.Total) / _frames;
        line.Append(CultureInfo.InvariantCulture,
          $" | {name} avg {avg:F3} ms max {Milliseconds(s.Max):F3} ms ({s.Runs} runs)");
      }

      logger.Debug(line.ToString());
    }

    _segments.Clear();
    _frames = 0;
    _periodStart = Stopwatch.GetTimestamp();
  }

  private static double Milliseconds(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;
}
#endif
