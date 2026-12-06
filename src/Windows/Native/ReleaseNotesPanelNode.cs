using FFXIVClientStructs.FFXIV.Component.GUI;

namespace TimeMemoria.Windows.Native;

/// <summary>
/// What's New: the plugin's own release notes, newest version first.
///
/// The text comes from the release-notes files that ship in data/release-notes.
/// The same files make the installer changelog, so the notes are written once.
/// A missing folder shows one line that says so. It never stops the window.
///
/// The notes show as pages, like a book: three versions on each page, the
/// newest page first (Haven, 6 Dec 2026). The buttons below the text turn the
/// pages.
/// </summary>
public class ReleaseNotesPanelNode : TextLinesPanelNode
{
  private const int VersionsPerPage = 3;
  private const float ButtonWidth = 90.0f;
  private const float ButtonHeight = 26.0f;

  public required string DataDirectory { get; init; }

  private readonly TextButtonNode _newer;
  private readonly TextButtonNode _older;
  private readonly TextNode _pageText;

  /// <summary>The release-notes files, newest first. Read once, on the first show.</summary>
  private List<(Version Version, string Path)>? _files;

  /// <summary>0 is the newest page.</summary>
  private int _page;

  public ReleaseNotesPanelNode()
  {
    _newer = new TextButtonNode
    {
      Size = new Vector2(ButtonWidth, ButtonHeight),
      String = "Newer",
      IsVisible = true,
      OnClick = () => TurnPage(-1)
    };
    _newer.AttachNode(this);

    _older = new TextButtonNode
    {
      Size = new Vector2(ButtonWidth, ButtonHeight),
      String = "Older",
      IsVisible = true,
      OnClick = () => TurnPage(1)
    };
    _older.AttachNode(this);

    _pageText = new TextNode
    {
      Size = new Vector2(200.0f, ButtonHeight),
      String = "",
      FontSize = 12,
      AlignmentType = AlignmentType.Center,
      TextColor = NativeTheme.Text,
      IsVisible = true
    };
    _pageText.AttachNode(this);
  }

  protected override float FooterHeight => ButtonHeight + 8.0f;

  private int PageCount => _files is null ? 0 : (_files.Count + VersionsPerPage - 1) / VersionsPerPage;

  private void TurnPage(int step)
  {
    int page = Math.Clamp(_page + step, 0, Math.Max(PageCount - 1, 0));
    if (page == _page) return;

    _page = page;
    Invalidate();
    OnShown();
  }

  protected override List<string> BuildLines()
  {
    _files ??= ReadFiles();
    UpdateFooter();

    if (_files.Count == 0) return ["No release notes are installed with this build."];

    List<string> lines = [];
    foreach ((Version version, string path) in _files.Skip(_page * VersionsPerPage).Take(VersionsPerPage))
    {
      lines.Add($"Version {version}");

      foreach (string raw in File.ReadAllLines(path))
      {
        string line = raw.Trim();

        // Skip the product heading (## Tales of Milestones) and blank lines. A
        // blank list row draws as a highlighted bar, not as space.
        if (line.Length == 0 || line.StartsWith('#')) continue;

        // Bold markers are Markdown for the release page. A list row draws them as "**".
        // Code marks (`/hunt`) too.
        line = line.Replace("**", "").Replace("`", "");

        if (line.StartsWith("- "))
        {
          // A bullet on its first line, and its other lines in line with the text.
          List<string> wrapped = WrapParagraph(line[2..], "      ");
          wrapped[0] = "   • " + wrapped[0].TrimStart();
          lines.AddRange(wrapped);
        }
        else
        {
          lines.AddRange(WrapParagraph(line));
        }
      }
    }

    return lines;
  }

  /// <summary>
  /// File names are v&lt;version&gt;.md. Sorted by version, not by name, so 3.9
  /// comes after 3.17 and not before it.
  /// </summary>
  private List<(Version Version, string Path)> ReadFiles()
  {
    string folder = Path.Combine(DataDirectory, "release-notes");
    if (!Directory.Exists(folder)) return [];

    List<(Version Version, string Path)> files = [];
    foreach (string path in Directory.GetFiles(folder, "v*.md"))
    {
      if (Version.TryParse(System.IO.Path.GetFileNameWithoutExtension(path)[1..], out Version? version))
        files.Add((version, path));
    }

    return [.. files.OrderByDescending((f) => f.Version)];
  }

  /// <summary>
  /// The page number, and each button only when it has a page to go to. The
  /// footer shows nothing when all the notes fit on one page.
  /// </summary>
  private void UpdateFooter()
  {
    int pages = PageCount;

    _newer.IsVisible = _page > 0;
    _older.IsVisible = _page < pages - 1;
    _pageText.String = pages > 1 ? $"Page {_page + 1} of {pages}" : "";
  }

  protected override void OnSizeChanged()
  {
    base.OnSizeChanged();

    float y = Height - ButtonHeight;
    _newer.Position = new Vector2(0.0f, y);
    _older.Position = new Vector2(Width - ButtonWidth - 8.0f, y);
    _pageText.Position = new Vector2((Width - _pageText.Width) / 2.0f, y);
  }
}
