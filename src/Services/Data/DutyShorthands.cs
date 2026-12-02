using System.Text.Json;
using System.Text.Json.Serialization;

namespace TimeMemoria.Services;

/// <summary>One duty, with the names players type for it.</summary>
public sealed record DutyShorthand(
  [property: JsonPropertyName("name")] string Name,
  [property: JsonPropertyName("type")] string Type,
  [property: JsonPropertyName("level")] int Level,
  [property: JsonPropertyName("aliases")] string[] Aliases);

/// <summary>
/// The shorthands players type for duties — TEA, A8S, DRS, M5S — from
/// data/duty-shorthands.json. tools/Build-DutyShorthands.py makes that file
/// from the wiki's redirects, with the game's duty names choosing each real name.
///
/// Names only. Nothing here reads whether a duty is cleared: that is a duty
/// result, which the Prime Directive keeps out of the plugin.
/// </summary>
public sealed class DutyShorthands
{
  private readonly List<DutyShorthand> _duties;
  private readonly Dictionary<string, DutyShorthand> _byAlias = new(StringComparer.OrdinalIgnoreCase);

  private DutyShorthands(List<DutyShorthand> duties)
  {
    _duties = duties;

    foreach (DutyShorthand duty in duties)
      foreach (string alias in duty.Aliases)
        _byAlias.TryAdd(alias, duty);
  }

  public int Count => _duties.Count;

  /// <summary>
  /// A shorthand that names a duty exactly comes first. Then duties whose real
  /// name contains the text, from three letters, so "tea" alone does not list
  /// every duty with "tea" inside a word.
  /// </summary>
  public List<DutyShorthand> Find(string query, int max)
  {
    List<DutyShorthand> found = [];
    query = query.Trim();
    if (query.Length == 0) return found;

    if (_byAlias.TryGetValue(query, out DutyShorthand? exact)) found.Add(exact);

    if (query.Length >= 3)
      foreach (DutyShorthand duty in _duties)
      {
        if (found.Count >= max) break;
        if (!found.Contains(duty) && duty.Name.Contains(query, StringComparison.OrdinalIgnoreCase)) found.Add(duty);
      }

    return found.Count > max ? found[..max] : found;
  }

  public static DutyShorthands Load(ILogger logger, string dataDirectory)
  {
    string path = Path.Combine(dataDirectory, "duty-shorthands.json");

    try
    {
      if (!File.Exists(path))
      {
        logger.Error($"[Duties] duty-shorthands.json not found at {path}; shorthands will not match.");
        return new DutyShorthands([]);
      }

      List<DutyShorthand> duties = JsonSerializer.Deserialize<List<DutyShorthand>>(File.ReadAllText(path)) ?? [];
      logger.Debug($"[Duties] Loaded {duties.Count} duties with shorthands.");
      return new DutyShorthands(duties);
    }
    catch (Exception ex)
    {
      logger.Error(ex, "[Duties] Failed to load duty-shorthands.json; shorthands will not match.");
      return new DutyShorthands([]);
    }
  }
}
