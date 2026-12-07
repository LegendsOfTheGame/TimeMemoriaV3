namespace TimeMemoria.Features.Wiki;

/// <summary>
/// <c>/tmwiki</c>: every quest in the journal, each one linked to its wiki page.
///
/// A core command until 6 December 2026, then a feature (TMv4 P18, Haven): a
/// player who does not want it can turn it off in the setup wizard or in
/// Settings. It was always on before, so it is on by default
/// (<see cref="Feature.OnByDefault"/>): an existing player keeps it, and a new
/// player sees it switched on in the wizard.
/// </summary>
public class WikiFeature(WindowSystem _windowSystem, WikiWindow _window) : Feature
{
  public override string Key => "Wiki";
  public override string DisplayName => "Quest Wiki Links";
  public override string Description =>
    "Every quest in your journal now, each one a click away from its page on the FFXIV wiki.";
  public override string? CommandArgument => "wiki";
  public override string[] SlashCommands => ["/tmwiki"];
  public override bool OnByDefault => true;

  /// <summary>The journal reader, for the /tm v4 Quest Wiki Links panel (TMv4 R2).</summary>
  public WikiWindow Journal => _window;

  protected internal override void OnEnable()
  {
    if (!_windowSystem.Windows.Contains(_window)) _windowSystem.AddWindow(_window);
  }

  protected internal override void OnDisable()
  {
    _window.IsOpen = false;
    if (_windowSystem.Windows.Contains(_window)) _windowSystem.RemoveWindow(_window);
  }

  public override void Open() => _window.IsOpen = true;

  /// <summary>/tmwiki toggles the window, as it did when it was a core command.</summary>
  public override void OnSlashCommand() => _window.Toggle();
}
