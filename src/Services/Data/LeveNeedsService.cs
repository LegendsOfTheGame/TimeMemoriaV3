using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using Lumina.Excel.Sheets;

namespace TimeMemoria.Services;

/// <summary>Where a line of the Levequests tab is: a node, an enemy or a vendor.</summary>
public sealed record ItemPlace(string Label, uint TerritoryId, uint MapId, float X, float Y);

public enum LeveNeedGroup
{
  /// <summary>Not held, and gathered from a node.</summary>
  Gather,

  /// <summary>Not held, not crafted, not gathered: an enemy drops it or a vendor sells it.</summary>
  Other,

  /// <summary>Not held, and crafted. Its materials are lines of their own.</summary>
  Craft,

  /// <summary>Held, but some of it is in the saddlebag or with a retainer.</summary>
  Fetch
}

/// <summary>One line of the Levequests tab, or a group heading when <see cref="Heading"/> is set.</summary>
public sealed class LeveNeed
{
  public string? Heading { get; init; }

  /// <summary>Headings only: a line under the heading, such as the total cost to buy the group.</summary>
  public string? HeadingNote { get; init; }

  /// <summary>How many are still to get: needed, less what is held anywhere.</summary>
  public int StillToGet => Math.Max(0, Needed - Held);

  public uint ItemId { get; init; }
  public string Name { get; init; } = "";
  public uint IconId { get; init; }
  public LeveNeedGroup Group { get; set; }

  /// <summary>How many the held leves need, at this step of the recipes.</summary>
  public int Needed { get; set; }

  /// <summary>Of <see cref="Needed"/>, how many the bags and armoury chest hold.</summary>
  public int InBags { get; set; }

  /// <summary>Of <see cref="Needed"/>, how many the saddlebag and retainers hold.</summary>
  public int Elsewhere { get; set; }

  public int Held => InBags + Elsewhere;

  /// <summary>Where <see cref="Elsewhere"/> is: "Oreville", or "Oreville (2), the saddlebag (1)".</summary>
  public string? ElsewhereNote { get; set; }

  /// <summary>Craft lines: the job of the recipe used, "Leatherworker".</summary>
  public string? CraftJob { get; set; }

  /// <summary>Gather lines: "Botanist, Lakeland".</summary>
  public string? GatherNote { get; set; }
  public ItemPlace? GatherPlace { get; set; }

  /// <summary>Gather lines: the aetheryte, its teleport cost and a timed node's clock time.</summary>
  public string? TripNote { get; set; }

  public ItemPlace? HuntPlace { get; set; }
  public ItemPlace? BuyPlace { get; set; }

  /// <summary>Buy lines: the icon of what the vendor takes (a gemstone, gil).</summary>
  public uint BuyIconId { get; set; }

  /// <summary>"Tepli: 3 Bicolor Gemstone each, 12 for 4".</summary>
  public string? BuyNote { get; set; }

  /// <summary>Buy lines: the vendor's price for one, and the item it is paid in. Zero when the data has no parsable price.</summary>
  public int BuyPrice { get; set; }
  public uint BuyCurrencyId { get; set; }
  public string BuyCurrencyName { get; set; } = "";

  /// <summary>Every source the data knows, one per line, for the row tooltip.</summary>
  public List<string> Sources { get; } = [];
}

/// <summary>One item a held leve still needs that the open shop sells, and its price there.</summary>
public sealed record ShopNeed(uint ItemId, string Name, int Count, int Price, uint CurrencyId, string CurrencyName);

/// <param name="RetainersCached">True when any retainer's bags are known.</param>
/// <param name="StoredSource">Where the saddlebag and retainer counts came from.</param>
public sealed record LeveNeedsReading(int HeldLeves, int DeliveryLeves, int ReadyLeves, List<LeveNeed> Lines, bool RetainersCached,
  InventorySource StoredSource);

public interface ILeveNeedsService
{
  /// <summary>
  /// What the held delivery leves still need, as the Levequests tab lists it.
  /// Read fresh on every call; the caller decides how often.
  /// </summary>
  LeveNeedsReading Read();

  /// <summary>Opens the game's map with a flag on the place. Only on a click.</summary>
  void OpenOnMap(ItemPlace place);

  /// <summary>True when GatherBuddy is loaded, so a Gather line can offer it.</summary>
  bool GatherBuddyLoaded { get; }

  /// <summary>
  /// Sends "/gather &lt;item&gt;" to GatherBuddy. Only on the player's click
  /// (Prime Directive amendment of 25 October 2026). Nothing goes to the chat.
  /// </summary>
  void Gather(string itemName);

  /// <summary>
  /// What the held leves still need that an open Currency Exchange sells.
  /// <paramref name="windowItems"/> is the window's own list (the current tab
  /// only), paid in <paramref name="windowCurrency"/>, the name the window
  /// shows. <paramref name="vendorId"/> is the targeted NPC's ENpc id: its
  /// lines in data/item-sources.json cover the other tabs. Empty when the
  /// shop sells nothing the leves need.
  /// </summary>
  List<ShopNeed> AtShop(IReadOnlyList<(uint ItemId, int Price)> windowItems, string windowCurrency, uint vendorId);

  /// <summary>
  /// The text for <see cref="AtShop"/>'s result: "Held leves still need
  /// 4 Br'aax Hide (12 Bicolor Gemstone). You hold 29 Bicolor Gemstone."
  /// Null when the list is empty.
  /// </summary>
  string? ShopText(List<ShopNeed> needs);
}

/// <summary>
/// The needs list behind the Levequests tab (TMv4 plan P10).
///
/// For each held delivery leve, the items one turn-in needs are taken first
/// from what the character holds. What is still missing and has a recipe is
/// expanded into its materials, and those are taken from what is held in the
/// same way, down to materials that cannot be crafted. Shards, crystals and
/// clusters are left out: every crafter carries them, and a list of them
/// would hide the lines that matter.
///
/// Held means the bags and armoury chest (read live; the armoury counts
/// because the hand-in window offers items from it), then the saddlebag and
/// every retainer, from IInventoryService: Allagan Tools when it is
/// installed, else ItemFinderModule, the game's Search for Item cache.
/// The live saddlebag and retainer containers are not used: after login they
/// say they are loaded and hold nothing. NQ
/// and HQ both count, because a levemete takes either.
///
/// Where to go comes from two places. A gathered item's node comes from the
/// game's gathering sheets. An enemy that drops an item, and a vendor that
/// sells it, come from data/item-sources.json, which
/// tools/Build-ItemSources.py makes from the FFXIV Wiki. The wiki gives one
/// spot per spawn area, so an enemy can stand in more places than it lists.
///
/// Nothing here says a source is available to the character. A gemstone
/// trader's first-talk unlock cannot be read from the client (checked
/// 18 October 2026), so a buy line names the vendor and the price, and no more.
/// </summary>
public sealed class LeveNeedsService(IDataManager _dataManager, IDataService _dataService, IGameGui _gameGui,
  ILogger _logger, IDalamudPluginInterface _pluginInterface, IInventoryService _inventory,
  IAetheryteList _aetheryteList, IClientState _clientState, ICommandManager _commandManager, IPlayerState _playerState) : ILeveNeedsService
{
  private GatherTripService? _trips;

  /// <summary>Item ids 2 to 19 are the shards, crystals and clusters.</summary>
  private const uint LastCrystalId = 19;

  private const uint GilItemId = 1;

  /// <summary>Recipes nest a few levels deep at most; this only stops a loop in bad data.</summary>
  private const int MaxDepth = 8;

  private Dictionary<uint, List<Recipe>>? _recipes;
  private Dictionary<uint, Types.Quest>? _leves;
  private Dictionary<uint, (ItemPlace? Place, string Note)?>? _gatherPlaces;
  private Dictionary<string, (uint Territory, uint Map)>? _zones;
  private Dictionary<uint, ItemSources>? _sources;
  private Dictionary<string, uint>? _englishItemIds;
  private Dictionary<string, uint>? _clientItemIds;

  public LeveNeedsReading Read()
  {
    List<Types.Quest> held = HeldLeves();
    List<Types.Quest> delivery = [.. held.Where((q) => q.RequiredItems.Count > 0)];

    (Dictionary<uint, int> bags, Dictionary<uint, int> elsewhere, StoredItems stored) = HeldItems(delivery);

    Dictionary<uint, LeveNeed> lines = [];
    int ready = 0;

    foreach (Types.Quest leve in delivery)
    {
      if (_dataService.HasLeveItems(leve)) ready++;

      foreach (Types.LeveItem item in leve.RequiredItems)
        Demand(item.ItemId, item.Count, leve.Job, lines, bags, elsewhere, 0);
    }

    List<LeveNeed> shown = [.. lines.Values.Where(Shown)];
    foreach (LeveNeed line in shown) Describe(line);
    foreach (LeveNeed line in shown.Where((l) => l.Elsewhere > 0)) line.ElsewhereNote = WhereStored(line.ItemId, stored);

    // Gather lines sort by job and zone, so one trip's items sit together.
    // Fetch comes first: those items are already held and need only a visit
    // to a retainer or the saddlebag. Last, a long list hid them below the
    // fold (Haven, 8 Dec 2026, Lime Basil put with a retainer).
    List<LeveNeed> result = [];
    foreach (LeveNeedGroup group in new[] { LeveNeedGroup.Fetch, LeveNeedGroup.Gather, LeveNeedGroup.Other, LeveNeedGroup.Craft })
    {
      List<LeveNeed> inGroup = [.. shown
        .Where((l) => l.Group == group)
        .OrderBy((l) => group == LeveNeedGroup.Gather ? l.GatherNote : group == LeveNeedGroup.Craft ? l.CraftJob : "", StringComparer.CurrentCulture)
        .ThenBy((l) => l.Name, StringComparer.CurrentCulture)];

      if (inGroup.Count == 0) continue;

      result.Add(new LeveNeed
      {
        Heading = HeadingFor(group),
        HeadingNote = group == LeveNeedGroup.Other ? BuyTotal(inGroup) : null
      });
      result.AddRange(inGroup);
    }

    return new LeveNeedsReading(held.Count, delivery.Count, ready, result, stored.RetainersKnown, stored.Source);
  }

  /// <summary>
  /// A line shows while something is missing, or when it is all held but some
  /// of it must first come out of the saddlebag or from a retainer.
  /// </summary>
  private static bool Shown(LeveNeed line) => line.Held < line.Needed || line.Elsewhere > 0;

  /// <summary>
  /// What it costs to buy every line of the group that a vendor sells, for
  /// each currency, with the amount held: "To buy all: 99 Bicolor Gemstone,
  /// you hold 32". Haven asked for it on 8 Dec 2026: with only the price for
  /// one on each line, the total took sums by hand. Lines no vendor sells
  /// are counted, so the total does not read as the whole group.
  /// </summary>
  private string? BuyTotal(List<LeveNeed> group)
  {
    List<string> parts = [.. group
      .Where((l) => l.BuyPrice > 0 && l.BuyCurrencyId != 0)
      .GroupBy((l) => (l.BuyCurrencyId, l.BuyCurrencyName))
      .Select((g) => $"{g.Sum((l) => (long)l.BuyPrice * l.StillToGet):N0} {g.Key.BuyCurrencyName}, you hold {HeldCurrency(g.Key.BuyCurrencyId):N0}")];

    if (parts.Count == 0) return null;

    int unsold = group.Count((l) => l.BuyPrice == 0);
    string rest = unsold switch
    {
      0 => "",
      1 => "  •  1 item has no vendor",
      _ => $"  •  {unsold} items have no vendor"
    };
    return $"To buy all: {string.Join("  •  ", parts)}{rest}";
  }

  /// <summary>
  /// The places that hold an item, by retainer name (Haven, 8 Dec 2026: "Can
  /// we name the retainer"). A retainer whose name was never saved shows as
  /// "a retainer" until the player visits a summoning bell.
  /// </summary>
  private string? WhereStored(uint itemId, StoredItems stored)
  {
    if (!stored.Places.TryGetValue(itemId, out List<StoredPlace>? places) || places.Count == 0) return null;

    string Name(StoredPlace place) => place.RetainerId == 0 ? "the saddlebag" : _inventory.RetainerName(place.RetainerId) ?? "a retainer";

    return places.Count == 1 ? Name(places[0])
      : string.Join(", ", places.OrderByDescending((p) => p.Count).Select((p) => $"{Name(p)} ({p.Count})"));
  }

  private static string HeadingFor(LeveNeedGroup group) => group switch
  {
    LeveNeedGroup.Gather => "Gather",
    LeveNeedGroup.Other => "Hunt or buy",
    LeveNeedGroup.Craft => "Craft",
    _ => "Held in the saddlebag or by a retainer"
  };

  /// <summary>
  /// Asks for <paramref name="count"/> of an item: takes what the bags hold,
  /// then what the saddlebag and retainers hold, and expands the rest into the
  /// recipe's materials when the item has one.
  /// </summary>
  private void Demand(uint itemId, int count, string? leveJob, Dictionary<uint, LeveNeed> lines,
    Dictionary<uint, int> bags, Dictionary<uint, int> elsewhere, int depth)
  {
    if (count <= 0 || itemId <= LastCrystalId || depth > MaxDepth) return;

    if (!lines.TryGetValue(itemId, out LeveNeed? line))
    {
      Item item = _dataManager.GetExcelSheet<Item>().GetRow(itemId);
      lines[itemId] = line = new LeveNeed { ItemId = itemId, Name = item.Name.ToString(), IconId = item.Icon };
    }

    line.Needed += count;

    int fromBags = Take(bags, itemId, count);
    int fromElsewhere = Take(elsewhere, itemId, count - fromBags);
    line.InBags += fromBags;
    line.Elsewhere += fromElsewhere;

    int missing = count - fromBags - fromElsewhere;

    Recipe? recipe = RecipeFor(itemId, leveJob);
    if (recipe is Recipe r)
    {
      line.CraftJob ??= JobName(r);
      if (missing > 0)
      {
        int runs = (missing + Math.Max(1, (int)r.AmountResult) - 1) / Math.Max(1, (int)r.AmountResult);
        for (int i = 0; i < r.Ingredient.Count; i++)
        {
          uint ingredient = r.Ingredient[i].RowId;
          int amount = r.AmountIngredient[i];
          if (ingredient == 0 || amount == 0) continue;
          Demand(ingredient, amount * runs, leveJob, lines, bags, elsewhere, depth + 1);
        }
      }
    }

    line.Group = line.Held >= line.Needed ? LeveNeedGroup.Fetch
      : recipe is not null ? LeveNeedGroup.Craft
      : GatherPlace(itemId) is not null ? LeveNeedGroup.Gather
      : LeveNeedGroup.Other;
  }

  private static int Take(Dictionary<uint, int> pool, uint itemId, int count)
  {
    if (count <= 0 || !pool.TryGetValue(itemId, out int have) || have <= 0) return 0;
    int taken = Math.Min(have, count);
    pool[itemId] = have - taken;
    return taken;
  }

  /// <summary>The detail text and places for one line, filled only for lines that show.</summary>
  private void Describe(LeveNeed line)
  {
    line.Sources.Clear();

    if (line.Group == LeveNeedGroup.Gather && GatherPlace(line.ItemId) is { } gather)
    {
      line.GatherPlace = gather.Place;
      line.GatherNote = gather.Note;
      if (gather.Place is not null) line.Sources.Add($"Gather: {gather.Place.Label}");
      _trips ??= new GatherTripService(_dataManager, _aetheryteList, _clientState, _playerState, _pluginInterface);
      line.TripNote = _trips.TripLine(line.ItemId, gather.Place);
    }

    if (line.Group is LeveNeedGroup.Other or LeveNeedGroup.Gather && Sources().TryGetValue(line.ItemId, out ItemSources? sources))
    {
      foreach (DropSource drop in sources.Drops ?? [])
      {
        ItemPlace? place = Place($"{drop.Enemy}, {drop.Zone} ({drop.X:F1}, {drop.Y:F1}){(drop.Level.Length > 0 ? $", Lv {drop.Level}" : "")}",
          drop.Zone, drop.X, drop.Y);
        if (place is null) continue;
        line.HuntPlace ??= place;
        line.Sources.Add($"Hunt: {place.Label}");
      }

      // The vendor in a zone the item drops in comes first: the field trader
      // beside the enemies (Tepli for Urqopacha) rather than a city one.
      HashSet<string> dropZones = [.. (sources.Drops ?? []).Select((d) => d.Zone)];
      foreach (VendorSource vendor in (sources.Vendors ?? []).OrderBy((v) => dropZones.Contains(v.Zone) ? 0 : 1))
      {
        ItemPlace? place = Place($"{vendor.Npc}, {vendor.Zone} ({vendor.X:F1}, {vendor.Y:F1})", vendor.Zone, vendor.X, vendor.Y);
        if (place is null) continue;

        Price price = ParsePrice(vendor.Cost);
        string each = price.CurrencyId == 0 ? vendor.Cost : $"{price.Amount:N0} {price.CurrencyName} each";
        string requirement = vendor.Requirement is { Length: > 0 } req ? $" (needs {req})" : "";

        if (line.BuyPlace is null)
        {
          line.BuyPlace = place;
          line.BuyIconId = price.IconId;
          line.BuyPrice = price.CurrencyId == 0 ? 0 : price.Amount;
          line.BuyCurrencyId = price.CurrencyId;
          line.BuyCurrencyName = price.CurrencyName;

          // The total for what is still to get sits beside the price, so the
          // line needs no sums: "3 Bicolor Gemstone each, 12 for 4".
          int still = line.StillToGet;
          line.BuyNote = price.CurrencyId == 0 || still == 0
            ? $"{vendor.Npc}: {each}"
            : $"{vendor.Npc}: {each}, {(long)price.Amount * still:N0} for {still}";
        }

        line.Sources.Add($"Buy: {place.Label}, {each}{requirement}");
      }
    }
  }

  /// <summary>A vendor price: the amount for one and the item it is paid in. CurrencyId is 0 when the wiki text does not parse.</summary>
  private readonly record struct Price(int Amount, uint CurrencyId, string CurrencyName, uint IconId);

  /// <summary>Reads a wiki price such as "3 Bicolor Gemstone" or "1,200 gil".</summary>
  private Price ParsePrice(string cost)
  {
    Match match = Regex.Match(cost, @"^([\d,]+)\s+(.+)$");
    if (!match.Success || !int.TryParse(match.Groups[1].Value.Replace(",", ""), out int amount)) return default;

    string currency = match.Groups[2].Value.Trim();
    uint currencyId = currency.Equals("gil", StringComparison.OrdinalIgnoreCase) ? GilItemId : EnglishItemId(currency);
    if (currencyId == 0) return default;

    Item row = _dataManager.GetExcelSheet<Item>().GetRow(currencyId);
    return new Price(amount, currencyId, row.Name.ToString(), row.Icon);
  }

  private static unsafe long HeldCurrency(uint itemId)
  {
    InventoryManager* inventory = InventoryManager.Instance();
    if (inventory == null) return 0;
    return itemId == GilItemId ? inventory->GetGil() : inventory->GetInventoryItemCount(itemId);
  }

  public void OpenOnMap(ItemPlace place)
  {
    _gameGui.OpenMapWithMapLink(new MapLinkPayload(place.TerritoryId, place.MapId, place.X, place.Y));
  }

  public bool GatherBuddyLoaded
    => _pluginInterface.InstalledPlugins.Any((p) => p.InternalName == "GatherBuddy" && p.IsLoaded);

  public void Gather(string itemName)
  {
    // ProcessCommand runs a plugin's command handler. It does not type into the chat.
    if (GatherBuddyLoaded && itemName.Length > 0) _commandManager.ProcessCommand($"/gather {itemName}");
  }

  // ---- At the Currency Exchange (Prime Directive amendment, 8 Dec 2026) ---------

  /// <summary>
  /// Two sources, because neither covers every case. The window lists only
  /// its current tab. The sheets cannot name the shop: Rral Wuruq's ENpcData
  /// is a CustomTalk script with no shop row in it (MemoriaProbe "shopneeds",
  /// 8 Dec 2026). So the window gives the current tab, and the wiki vendor
  /// lines for the targeted NPC give the rest. Craft lines are left out: their
  /// materials are lines of their own, and the shop sells those.
  /// </summary>
  public List<ShopNeed> AtShop(IReadOnlyList<(uint ItemId, int Price)> windowItems, string windowCurrency, uint vendorId)
  {
    List<ShopNeed> found = [];
    uint windowCurrencyId = ClientItemId(windowCurrency);

    // The wiki names vendors in English, so the NPC is looked up in English
    // whatever the client language is.
    string vendor = vendorId == 0 ? ""
      : _dataManager.GetExcelSheet<ENpcResident>(ClientLanguage.English).GetRowOrDefault(vendorId)?.Singular.ToString() ?? "";

    foreach (LeveNeed line in Read().Lines)
    {
      if (line.Heading is not null || line.Group == LeveNeedGroup.Craft || line.StillToGet == 0) continue;

      (uint ItemId, int Price) listed = windowItems.FirstOrDefault((w) => w.ItemId == line.ItemId);
      if (listed.ItemId != 0 && listed.Price > 0 && windowCurrencyId != 0)
      {
        string currency = _dataManager.GetExcelSheet<Item>().GetRow(windowCurrencyId).Name.ToString();
        found.Add(new ShopNeed(line.ItemId, line.Name, line.StillToGet, listed.Price, windowCurrencyId, currency));
        continue;
      }

      if (vendor.Length == 0 || !Sources().TryGetValue(line.ItemId, out ItemSources? sources)) continue;

      foreach (VendorSource source in sources.Vendors ?? [])
      {
        if (!string.Equals(source.Npc, vendor, StringComparison.OrdinalIgnoreCase)) continue;
        Price price = ParsePrice(source.Cost);
        if (price.CurrencyId == 0) continue;
        found.Add(new ShopNeed(line.ItemId, line.Name, line.StillToGet, price.Amount, price.CurrencyId, price.CurrencyName));
        break;
      }
    }

    return found;
  }

  public string? ShopText(List<ShopNeed> needs)
  {
    if (needs.Count == 0) return null;

    string items = string.Join(", ", needs.Select((n) => $"{n.Count:N0} {n.Name} ({(long)n.Count * n.Price:N0} {n.CurrencyName})"));

    // With more than one item, the sum for each currency, so the line needs no sums.
    List<IGrouping<(uint CurrencyId, string CurrencyName), ShopNeed>> currencies = [.. needs.GroupBy((n) => (n.CurrencyId, n.CurrencyName))];
    string total = needs.Count < 2 ? ""
      : ": " + string.Join(" and ", currencies.Select((g) => $"{g.Sum((n) => (long)n.Count * n.Price):N0} {g.Key.CurrencyName} in all"));
    string held = string.Join(" and ", currencies.Select((g) => $"{HeldCurrency(g.Key.CurrencyId):N0} {g.Key.CurrencyName}"));

    return $"Held leves still need {items}{total}. You hold {held}.";
  }

  /// <summary>An item id from its name in the client's language, for the currency the window names.</summary>
  private uint ClientItemId(string name)
  {
    if (name.Length == 0) return 0;
    if (_clientItemIds is null)
    {
      _clientItemIds = new(StringComparer.OrdinalIgnoreCase);
      foreach (Item item in _dataManager.GetExcelSheet<Item>())
      {
        string itemName = item.Name.ToString();
        if (itemName.Length > 0) _clientItemIds.TryAdd(itemName, item.RowId);
      }
    }

    return _clientItemIds.GetValueOrDefault(name);
  }

  // ---- What the character holds ----------------------------------------------

  /// <summary>The leves in the journal right now.</summary>
  private unsafe List<Types.Quest> HeldLeves()
  {
    List<Types.Quest> held = [];
    QuestManager* manager = QuestManager.Instance();
    if (manager is null) return held;

    Dictionary<uint, Types.Quest> leves = Leves();
    foreach (var work in manager->LeveQuests)
      if (work.LeveId != 0 && leves.TryGetValue(work.LeveId, out Types.Quest? leve))
        held.Add(leve);

    return held;
  }

  /// <summary>
  /// Counts for every item the recipe trees can reach: bags and armoury in one
  /// pool, saddlebag and retainers in the other, with where the second
  /// pool came from.
  /// </summary>
  private unsafe (Dictionary<uint, int> Bags, Dictionary<uint, int> Elsewhere, StoredItems Stored) HeldItems(List<Types.Quest> leves)
  {
    HashSet<uint> wanted = [];
    foreach (Types.Quest leve in leves)
      foreach (Types.LeveItem item in leve.RequiredItems)
        Reach(item.ItemId, wanted, 0);

    Dictionary<uint, int> bags = [];
    Dictionary<uint, int> elsewhere = [];

    InventoryManager* inventory = InventoryManager.Instance();
    if (inventory != null)
      foreach (uint id in wanted)
      {
        int count = inventory->GetInventoryItemCount(id, false, false, true)
                  + inventory->GetInventoryItemCount(id, true, false, true);
        if (count > 0) bags[id] = count;
      }

    // The saddlebag and retainers: Allagan Tools when installed, else the
    // game's cache (InventoryService, 8 Dec 2026).
    StoredItems stored = _inventory.Stored();
    foreach (uint id in wanted)
      if (stored.Counts.TryGetValue(id, out int count) && count > 0) elsewhere[id] = count;

    return (bags, elsewhere, stored);
  }

  /// <summary>Every item a recipe tree can reach from <paramref name="itemId"/>, crystals left out.</summary>
  private void Reach(uint itemId, HashSet<uint> into, int depth)
  {
    if (itemId <= LastCrystalId || depth > MaxDepth || !into.Add(itemId)) return;

    if (!Recipes().TryGetValue(itemId, out List<Recipe>? recipes)) return;
    foreach (Recipe recipe in recipes)
      for (int i = 0; i < recipe.Ingredient.Count; i++)
        if (recipe.Ingredient[i].RowId != 0) Reach(recipe.Ingredient[i].RowId, into, depth + 1);
  }

  // ---- Sheets -------------------------------------------------------------------

  /// <summary>Leve id to its row in the quest tree, which already carries the required items and job.</summary>
  private Dictionary<uint, Types.Quest> Leves()
  {
    if (_leves is { Count: > 0 }) return _leves;

    Dictionary<uint, Types.Quest> leves = [];
    void Walk(QuestData node)
    {
      foreach (Types.Quest quest in node.Quests)
        if (quest.IsLeve && quest.Ids.Count > 0) leves.TryAdd(quest.Ids[0], quest);
      foreach (QuestData child in node.Categories) Walk(child);
    }

    Walk(_dataService.QuestData);
    return _leves = leves;
  }

  private Dictionary<uint, List<Recipe>> Recipes()
  {
    if (_recipes is not null) return _recipes;

    Dictionary<uint, List<Recipe>> recipes = [];
    foreach (Recipe recipe in _dataManager.GetExcelSheet<Recipe>())
    {
      uint result = recipe.ItemResult.RowId;
      if (result == 0) continue;
      if (!recipes.TryGetValue(result, out List<Recipe>? list)) recipes[result] = list = [];
      list.Add(recipe);
    }

    return _recipes = recipes;
  }

  /// <summary>
  /// The recipe for an item. When more than one job can make it (an ingot,
  /// say), the leve's own job comes first: a Blacksmith leve's ingot is made
  /// as a Blacksmith.
  /// </summary>
  private Recipe? RecipeFor(uint itemId, string? leveJob)
  {
    if (!Recipes().TryGetValue(itemId, out List<Recipe>? recipes) || recipes.Count == 0) return null;

    if (leveJob is { Length: > 0 })
      foreach (Recipe recipe in recipes)
        if (string.Equals(JobName(recipe), leveJob, StringComparison.CurrentCultureIgnoreCase)) return recipe;

    return recipes[0];
  }

  /// <summary>CraftType rows 0 to 7 are the crafters, ClassJob rows 8 to 15, in the same order.</summary>
  private string JobName(Recipe recipe)
  {
    ClassJob? job = _dataManager.GetExcelSheet<ClassJob>().GetRowOrDefault(recipe.CraftType.RowId + 8);
    string name = job?.Name.ToString() ?? "";
    return name.Length > 0 ? char.ToUpperInvariant(name[0]) + name[1..] : name;
  }

  /// <summary>
  /// The node to flag for a gathered item, and "Botanist, Lakeland". Null when
  /// the item is not gathered from a node (fish are not covered).
  ///
  /// The node is the first one in sheet order that stands in an open-world
  /// zone; GatherBuddy's plain /gather picks the first node in sheet order too
  /// (read from its source, 26 Oct 2026). A timed item's clock time comes from
  /// <see cref="GatherTripService"/>.
  /// </summary>
  private (ItemPlace? Place, string Note)? GatherPlace(uint itemId)
  {
    _gatherPlaces ??= [];
    if (_gatherPlaces.TryGetValue(itemId, out var known)) return known;

    HashSet<uint> gatherIds = [.. _dataManager.GetExcelSheet<GatheringItem>()
      .Where((g) => g.Item.RowId == itemId)
      .Select((g) => g.RowId)];

    if (gatherIds.Count == 0) return _gatherPlaces[itemId] = null;

    SortedSet<uint> bases = [.. _dataManager.GetExcelSheet<GatheringPointBase>()
      .Where((b) => b.GatheringType.RowId < 4 && b.Item.Any((i) => gatherIds.Contains(i.RowId)))
      .Select((b) => b.RowId)];

    foreach (var row in _dataManager.GetSubrowExcelSheet<GatheringItemPoint>().SelectMany((g) => g))
      if (gatherIds.Contains(row.RowId) && row.GatheringPoint.ValueNullable is { } point)
        bases.Add(point.GatheringPointBase.RowId);

    if (bases.Count == 0) return _gatherPlaces[itemId] = null;

    GatheringPoint? chosen = null;
    GatheringPoint? fallback = null;
    foreach (GatheringPoint point in _dataManager.GetExcelSheet<GatheringPoint>())
    {
      if (!bases.Contains(point.GatheringPointBase.RowId) || point.PlaceName.RowId == 0 || point.TerritoryType.RowId <= 1) continue;
      fallback ??= point;
      if (point.TerritoryType.Value.TerritoryIntendedUse.RowId == 1 && (chosen is null || point.GatheringPointBase.RowId < chosen.Value.GatheringPointBase.RowId))
        chosen = point;
    }

    if ((chosen ?? fallback) is not GatheringPoint node)
      return _gatherPlaces[itemId] = (null, "Gathered");

    uint baseId = node.GatheringPointBase.RowId;
    string job = _dataManager.GetExcelSheet<GatheringPointBase>().GetRow(baseId).GatheringType.RowId < 2 ? "Miner" : "Botanist";
    TerritoryType zone = node.TerritoryType.Value;
    string zoneName = zone.PlaceName.Value.Name.ToString();

    ItemPlace? place = null;
    if (_dataManager.GetExcelSheet<ExportedGatheringPoint>().GetRowOrDefault(baseId) is { } exported && zone.Map.ValueNullable is Map map)
    {
      Vector2 coord = MapUtil.WorldToMap(new Vector2(exported.X, exported.Y), map);
      place = new ItemPlace($"{job}, {zoneName} ({coord.X:F1}, {coord.Y:F1})", zone.RowId, map.RowId, coord.X, coord.Y);
    }

    return _gatherPlaces[itemId] = (place, $"{job}, {zoneName}");
  }

  /// <summary>A wiki zone name and map coordinates as a place the map can open, or null.</summary>
  private ItemPlace? Place(string label, string zone, float x, float y)
  {
    if (_zones is null)
    {
      _zones = new(StringComparer.OrdinalIgnoreCase);
      Dictionary<string, (uint, uint)> fallback = new(StringComparer.OrdinalIgnoreCase);

      foreach (TerritoryType territory in _dataManager.GetExcelSheet<TerritoryType>(ClientLanguage.English))
      {
        if (territory.Map.RowId == 0 || territory.PlaceName.RowId == 0) continue;
        string name = territory.PlaceName.Value.Name.ToString();
        if (name.Length == 0) continue;

        // Towns (0) and open-world zones (1) first; instanced copies of a zone share its name.
        if (territory.TerritoryIntendedUse.RowId is 0 or 1) _zones.TryAdd(name, (territory.RowId, territory.Map.RowId));
        else fallback.TryAdd(name, (territory.RowId, territory.Map.RowId));
      }

      foreach (var (name, ids) in fallback) _zones.TryAdd(name, ids);
    }

    return _zones.TryGetValue(zone, out var found) ? new ItemPlace(label, found.Territory, found.Map, x, y) : null;
  }

  private uint EnglishItemId(string name)
  {
    if (_englishItemIds is null)
    {
      _englishItemIds = new(StringComparer.OrdinalIgnoreCase);
      foreach (Item item in _dataManager.GetExcelSheet<Item>(ClientLanguage.English))
      {
        string itemName = item.Name.ToString();
        if (itemName.Length > 0) _englishItemIds.TryAdd(itemName, item.RowId);
      }
    }

    return _englishItemIds.GetValueOrDefault(name);
  }

  // ---- data/item-sources.json ---------------------------------------------------

  private sealed record DropSource(
    [property: JsonPropertyName("enemy")] string Enemy,
    [property: JsonPropertyName("zone")] string Zone,
    [property: JsonPropertyName("x")] float X,
    [property: JsonPropertyName("y")] float Y,
    [property: JsonPropertyName("level")] string Level);

  private sealed record VendorSource(
    [property: JsonPropertyName("npc")] string Npc,
    [property: JsonPropertyName("zone")] string Zone,
    [property: JsonPropertyName("x")] float X,
    [property: JsonPropertyName("y")] float Y,
    [property: JsonPropertyName("cost")] string Cost,
    [property: JsonPropertyName("req")] string? Requirement);

  private sealed record ItemSources(
    [property: JsonPropertyName("item")] string Item,
    [property: JsonPropertyName("drops")] List<DropSource>? Drops,
    [property: JsonPropertyName("vendors")] List<VendorSource>? Vendors);

  /// <summary>Wiki sources by item id. The file names items in English; the ids make it work in every client language.</summary>
  private Dictionary<uint, ItemSources> Sources()
  {
    if (_sources is not null) return _sources;

    _sources = [];
    string path = Path.Combine(_pluginInterface.AssemblyLocation.Directory!.FullName, "data", "item-sources.json");

    try
    {
      if (!File.Exists(path))
      {
        _logger.Error($"[LeveNeeds] item-sources.json not found at {path}; hunt and buy lines will have no places.");
        return _sources;
      }

      foreach (ItemSources entry in JsonSerializer.Deserialize<List<ItemSources>>(File.ReadAllText(path)) ?? [])
      {
        uint id = EnglishItemId(entry.Item);
        if (id != 0) _sources.TryAdd(id, entry);
      }

      _logger.Debug($"[LeveNeeds] Loaded sources for {_sources.Count} items.");
    }
    catch (Exception ex)
    {
      _logger.Error(ex, "[LeveNeeds] Failed to load item-sources.json; hunt and buy lines will have no places.");
    }

    return _sources;
  }
}
