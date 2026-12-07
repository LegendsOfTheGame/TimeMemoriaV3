namespace TimeMemoria.Features;

/// <summary>
/// An optional part of the plugin that the player switches on or off in
/// Settings, the way VanillaPlus lists its modifications. Off by default: a
/// feature appears only for a player who asked for it.
///
/// Modelled on VanillaPlus's GameModification with two differences. The stored
/// key is a property, not the class name, so renaming a class cannot silently
/// switch a feature off for everyone. And enabling is synchronous, because
/// nothing here hooks the game. A feature that is on has a row in the
/// Specialities group of the main window, and its panel shows there (TMv4 R1:
/// the features had ImGui windows of their own until 7 Dec 2026).
/// </summary>
public abstract class Feature
{
  /// <summary>
  /// Stored in <see cref="Configuration.EnabledFeatures"/>. Never rename one:
  /// a saved config holds the old key, and the feature would turn off.
  /// </summary>
  public abstract string Key { get; }

  public abstract string DisplayName { get; }

  public abstract string Description { get; }

  /// <summary>The argument that opens this feature from chat, as in
  /// <c>/tm bestiary</c>. Null when the feature has nothing to open.</summary>
  public virtual string? CommandArgument => null;

  /// <summary>
  /// Slash commands of their own, such as <c>/bmap</c>, for a feature that
  /// replaces a separate plugin. Registered whether or not the feature is on:
  /// typing one is a clear request, so it switches the feature on and opens it.
  /// </summary>
  public virtual string[] SlashCommands => [];

  /// <summary>
  /// True for a feature that was part of the plugin before it became a
  /// feature, such as /tmwiki. The first time a config meets the feature, the
  /// feature is switched on (<see cref="Configuration.KnownFeatures"/>). After
  /// that, the player's choice stands.
  /// </summary>
  public virtual bool OnByDefault => false;

  public bool IsEnabled { get; internal set; }

  /// <summary>Called on the framework thread.</summary>
  protected internal virtual void OnEnable() { }

  /// <summary>Called on the framework thread. Must be safe to call after a
  /// failed <see cref="OnEnable"/>.</summary>
  protected internal virtual void OnDisable() { }

  /// <summary>
  /// Opens the main window at this feature's row. Set by NativeUiService when
  /// it builds the window; static because the features are built before it.
  /// </summary>
  public static Action<Feature>? ShowInMainWindow { get; set; }

  /// <summary>Opens the main window at the feature's row. Only called while enabled.</summary>
  public virtual void Open() => ShowInMainWindow?.Invoke(this);

  /// <summary>What one of <see cref="SlashCommands"/> does once the feature
  /// is on. Opens the feature's window unless a feature says otherwise.</summary>
  public virtual void OnSlashCommand() => Open();
}
