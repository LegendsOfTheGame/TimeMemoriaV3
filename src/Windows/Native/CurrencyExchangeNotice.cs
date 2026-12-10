using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace TimeMemoria.Windows.Native;

/// <summary>
/// What the held leves still need from the Currency Exchange window
/// (ShopExchangeCurrency), when it opens. Two outputs, each with its own
/// setting: one local chat line, and an eye button on the window that opens
/// Levequests, Held leves. Haven asked for both on 8 Dec 2026, to match the
/// turn-in eye, so the cost is known without opening /tm.
///
/// This is the Prime Directive amendment of 8 Dec 2026 and nothing more: one
/// window, only when the shop sells something a held leve still needs, once
/// for each opening. The chat line is IChatGui.Print, which only the player
/// sees. It is never a chat command. The text is descriptive: counts and
/// costs, no advice.
///
/// MemoriaProbe's "shopneeds" probe proved the events and the AtkValues on
/// 8 Dec 2026. One opening fires PostRefresh twice and PostSetup once, so the
/// work is done on setup. A tab change fires PostRefresh only, and the
/// vendor data already covers the other tabs.
///
/// Owned by NativeUiService, for the same reason as <see cref="TurnInFoodEye"/>.
/// </summary>
public unsafe class CurrencyExchangeNotice(Configuration _configuration, ILeveNeedsService _leveNeeds, ILogger _logger,
  System.Action _openHeldLeves) : IDisposable
{
  // ShopExchangeCurrency AtkValues, Haven's dump of 8 Dec 2026 (Rral Wuruq):
  // the currency name at [88], unit prices from [456], item ids from [1066].
  // The id run is UInt-typed and ends at the first value of another type.
  private const int CurrencyName = 88;
  private const int Prices = 456;
  private const int ItemIds = 1066;
  private const int MaxSlots = 60;

  /// <summary>
  /// The eye goes just left of the amount held, in the title bar. At scale 1
  /// the window is 680 wide and the amount is right-aligned, ending at about
  /// 597, beside the currency icon (Haven's screenshot, 9 Dec 2026). At 580
  /// the eye covered the amount, and at 200 it was too far from it, so the
  /// position follows the length of the number. The amount can only go down
  /// while the shop is open, so the position at opening stays clear.
  /// </summary>
  private const float AmountRight = 597.0f;
  private const float CharacterWidth = 9.0f;
  private const float EyeGap = 8.0f;
  private const float EyeSize = 28.0f;
  private const float EyeY = 8.0f;

  /// <summary>The amount held, at [86], a UInt (probe, 8 Dec 2026).</summary>
  private const int CurrencyHeld = 86;

  private static Vector2 EyePosition(AtkUnitBase* addon)
  {
    // Room for seven digits when the amount cannot be read.
    uint held = 9_999_999;
    if (addon->AtkValuesCount > CurrencyHeld && addon->AtkValues[CurrencyHeld].Type is AtkValueType.UInt or AtkValueType.Int)
      held = addon->AtkValues[CurrencyHeld].UInt;

    float amountWidth = $"{held:N0}".Length * CharacterWidth;
    return new Vector2(AmountRight - amountWidth - EyeGap - EyeSize, EyeY);
  }

  private AddonController? _controller;
  private CircleButtonNode? _eye;

  /// <summary>Main thread only.</summary>
  public void Enable()
  {
    _controller ??= new AddonController
    {
      AddonName = "ShopExchangeCurrency",
      OnSetup = Attach,
      OnFinalize = Detach
    };

    _controller.Enable();
  }

  /// <summary>The settings are read each time the window opens.</summary>
  private void Attach(AtkUnitBase* addon)
  {
    Detach(addon);

    if (!_configuration.ShopLeveEye && !_configuration.ShopLeveChatLine) return;

    string? text;
    try
    {
      text = _leveNeeds.ShopText(_leveNeeds.AtShop(WindowItems(addon), WindowCurrency(addon), TargetNpc()));
    }
    catch (Exception ex)
    {
      _logger.Error(ex, "[ShopNeeds] Could not read the Currency Exchange window.");
      return;
    }

    if (text is null) return;

    if (_configuration.ShopLeveChatLine) _logger.Chat(text);

    if (!_configuration.ShopLeveEye) return;

    _eye = new CircleButtonNode
    {
      Icon = CircleButtonIcon.Eye,
      Size = new Vector2(EyeSize),
      Position = EyePosition(addon),
      OnClick = _openHeldLeves,
      TextTooltip = $"{text}\nClick to open Levequests, Held leves (/tm)."
    };

    _eye.AttachNode(addon);
  }

  private void Detach(AtkUnitBase* _)
  {
    _eye?.Dispose();
    _eye = null;
  }

  private static List<(uint ItemId, int Price)> WindowItems(AtkUnitBase* addon)
  {
    List<(uint, int)> items = [];
    Span<AtkValue> values = new(addon->AtkValues, addon->AtkValuesCount);

    for (int slot = 0; slot < MaxSlots && ItemIds + slot < values.Length; slot++)
    {
      AtkValue id = values[ItemIds + slot];
      if (id.Type != AtkValueType.UInt) break;
      if (id.UInt == 0) continue;
      AtkValue price = values[Prices + slot];
      items.Add((id.UInt, price.Type switch
      {
        AtkValueType.UInt => (int)price.UInt,
        AtkValueType.Int => price.Int,
        _ => 0
      }));
    }

    return items;
  }

  private static string WindowCurrency(AtkUnitBase* addon)
  {
    if (addon->AtkValuesCount <= CurrencyName) return "";
    AtkValue value = addon->AtkValues[CurrencyName];
    return value.String.Value == null ? "" : Dalamud.Game.Text.SeStringHandling.SeString.Parse(value.String.Value).TextValue;
  }

  /// <summary>The NPC the shop was opened from: the player's target.</summary>
  private static uint TargetNpc()
  {
    TargetSystem* targets = TargetSystem.Instance();
    return targets == null || targets->Target == null ? 0 : targets->Target->BaseId;
  }

  /// <summary>Main thread only, and before KamiToolKitLibrary.Dispose.</summary>
  public void Dispose()
  {
    GC.SuppressFinalize(this);

    _controller?.Dispose();
    _controller = null;

    _eye?.Dispose();
    _eye = null;
  }
}
