using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.UI.ContextMenu;

namespace TimeMemoria.Windows.Native;

/// <summary>
/// One line of the Levequests tab: an item the held leves still need, or a
/// group heading ("Gather", "Hunt or buy", "Craft").
///
/// The title reads "2/8 Gomphotherium Skin": held, then needed. The line
/// under it says where the item comes from. The flag button opens the game's
/// map on the node or the enemy; the second button, which shows the icon of
/// what the vendor takes, opens it on the vendor. Both act only on a click.
/// The row's tooltip lists every source the data knows. A right-click on a
/// Gather line opens a menu with "Gather (GatherBuddy)" when GatherBuddy is
/// loaded (TMv4 plan P12).
///
/// Rows are pooled by <see cref="ListNode{T,TU}"/>, so <see cref="SetNodeData"/>
/// sets every field each time.
/// </summary>
public class LeveNeedItemNode : ListItemNode<LeveNeed>, IListItemNode
{
  /// <summary>Title and two lines: Hunt and Buy each have a line.</summary>
  public static float ItemHeight => 56.0f;

  /// <summary>Static for the same reason as <see cref="QuestListItemNode.MapService"/>: the list makes rows itself.</summary>
  public static ILeveNeedsService? LeveNeeds { get; set; }

  /// <summary>The map-flag icon, as on quest rows.</summary>
  private const uint FlagIconId = 0xEC91;

  private IconImageNode ItemIcon { get; }
  private TextNode TitleNode { get; }
  private TextNode DetailNode { get; }
  private TextNode SecondNode { get; }
  private RowIconButtonNode FlagButton { get; }
  private RowIconButtonNode BuyButton { get; }

  private ContextMenu? _menu;

  /// <summary>The row whose menu was opened last.</summary>
  private static LeveNeedItemNode? _menuOwner;
  private LeveNeed? _current;
  private string _tooltip = "";

  public LeveNeedItemNode()
  {
    ItemIcon = new IconImageNode { TextureSize = new Vector2(32.0f, 32.0f), FitTexture = true, Size = new Vector2(28.0f, 28.0f) };
    ItemIcon.AttachNode(this);

    TitleNode = new TextNode { TextFlags = TextFlags.Ellipsis | TextFlags.Emboss, FontSize = 12 };
    TitleNode.AttachNode(this);

    DetailNode = new TextNode { TextFlags = TextFlags.Ellipsis, FontSize = 11 };
    DetailNode.AttachNode(this);

    SecondNode = new TextNode { TextFlags = TextFlags.Ellipsis, FontSize = 11 };
    SecondNode.AttachNode(this);

    FlagButton = new RowIconButtonNode
    {
      Size = new Vector2(22.0f, 22.0f),
      IconId = FlagIconId,
      IsVisible = false,
      OnClick = () =>
      {
        if ((_current?.GatherPlace ?? _current?.HuntPlace) is { } place) LeveNeeds?.OpenOnMap(place);
      }
    };
    FlagButton.AttachNode(this);

    BuyButton = new RowIconButtonNode
    {
      Size = new Vector2(22.0f, 22.0f),
      IsVisible = false,
      OnClick = () =>
      {
        if (_current?.BuyPlace is { } place) LeveNeeds?.OpenOnMap(place);
      }
    };
    BuyButton.AttachNode(this);

    // The title has a tooltip, so it takes the mouse from the row: both listen.
    unsafe
    {
      AddEvent(AtkEventType.MouseClick, OnRowClick);
      TitleNode.AddEvent(AtkEventType.MouseClick, OnRowClick);
    }
  }

  private bool OffersGather => _current is { Heading: null, Group: LeveNeedGroup.Gather }
    && LeveNeeds is { GatherBuddyLoaded: true };

  private unsafe void OnRowClick(AtkEventListener* thisPtr, AtkEventType eventType, int eventParam, AtkEvent* atkEvent, AtkEventData* data)
  {
    if (!data->IsRightClick || !OffersGather) return;

    string name = _current!.Name;
    _menu ??= new ContextMenu();
    _menu.Clear();
    _menu.AddItem("Gather (GatherBuddy)", () => LeveNeeds?.Gather(name));
    _menuOwner = this;
    _menu.Open();
  }

  protected override void Dispose(bool isNativeDestructor)
  {
    // The game keeps a pointer to an open menu's handler, so close it before
    // the handler is freed. A click on it would otherwise call freed memory.
    if (ReferenceEquals(_menuOwner, this))
    {
      _menu?.Close();
      _menuOwner = null;
    }
    _menu?.Dispose();
    _menu = null;
    base.Dispose(isNativeDestructor);
  }

  protected override void SetNodeData(LeveNeed itemData)
  {
    _current = itemData;

    if (itemData.Heading is { } heading)
    {
      ItemIcon.IsVisible = FlagButton.IsVisible = BuyButton.IsVisible = SecondNode.IsVisible = false;
      TitleNode.FontType = NativeTheme.HeadingFont;
      TitleNode.FontSize = NativeTheme.HeadingFontSize;
      TitleNode.TextColor = NativeTheme.Text;
      TitleNode.String = heading;
      DetailNode.IsVisible = itemData.HeadingNote is not null;
      DetailNode.TextColor = NativeTheme.Text;
      DetailNode.String = itemData.HeadingNote ?? "";
      SetTooltip("");
      Layout();
      return;
    }

    TitleNode.FontType = FontType.Axis;
    TitleNode.FontSize = 12;
    TitleNode.TextColor = NativeTheme.Text;
    TitleNode.String = $"{itemData.Held}/{itemData.Needed} {itemData.Name}";

    (string first, string second) = Lines(itemData);
    DetailNode.IsVisible = true;
    DetailNode.TextColor = NativeTheme.Text;
    DetailNode.String = first;
    SecondNode.IsVisible = second.Length > 0;
    SecondNode.TextColor = NativeTheme.Text;
    SecondNode.String = second;

    ItemIcon.IsVisible = itemData.IconId != 0;
    if (itemData.IconId != 0) ItemIcon.IconId = itemData.IconId;

    ItemPlace? flag = itemData.GatherPlace ?? itemData.HuntPlace;
    FlagButton.IsVisible = flag is not null;
    FlagButton.TextTooltip = flag is null ? "" : $"Open the map here:\n{flag.Label}";

    BuyButton.IsVisible = itemData.BuyPlace is not null;
    if (itemData.BuyPlace is { } buy)
    {
      BuyButton.IconId = itemData.BuyIconId != 0 ? itemData.BuyIconId : FlagIconId;
      BuyButton.TextTooltip = $"Open the map at the vendor:\n{buy.Label}\n{itemData.BuyNote}";
    }
    else BuyButton.TextTooltip = "";

    List<string> tips = [.. itemData.Sources];
    if (OffersGather) tips.Add("Right-click: Gather (GatherBuddy)");
    SetTooltip(string.Join("\n", tips));
    Layout();
  }

  /// <summary>
  /// The two lines under the title. Hunt and Buy each get a line of their
  /// own (Haven, 8 Dec 2026: on one line the text was cut off). Held amounts
  /// outside the bags come last, because they change what to do first:
  /// fetch before crafting.
  /// </summary>
  private static (string First, string Second) Lines(LeveNeed need)
  {
    string elsewhere = need.Elsewhere <= 0 ? ""
      : need.ElsewhereNote is { } where ? $"{need.Elsewhere} to fetch from {where}"
      : $"{need.Elsewhere} in the saddlebag or with a retainer";

    string first = need.Group switch
    {
      LeveNeedGroup.Gather => need.GatherNote ?? "Gathered",
      LeveNeedGroup.Other => need.HuntPlace is { } hunt ? $"Hunt: {hunt.Label}"
        : need.BuyNote is null ? "No source known to Time Memoria" : "",
      LeveNeedGroup.Craft => need.CraftJob ?? "Crafted",
      _ => ""
    };

    string second = need.Group == LeveNeedGroup.Other && need.BuyNote is { } buy ? $"Buy: {buy}"
      : need.Group == LeveNeedGroup.Gather ? need.TripNote ?? "" : "";

    // A line left empty takes the next one, so no row shows a gap.
    if (first.Length == 0) (first, second) = (second, "");
    if (elsewhere.Length > 0)
    {
      if (first.Length == 0) first = elsewhere;
      else if (second.Length == 0) second = elsewhere;
      else second += $"  •  {elsewhere}";
    }

    return (first, second);
  }

  /// <summary>
  /// The list of every source sits on the title, not on the row: the
  /// Hunting Log rows, whose buttons work, keep their tooltip on a text
  /// column too. Only set when it changes: each change rebuilds the addon's
  /// collision list.
  /// </summary>
  private void SetTooltip(string text)
  {
    if (_tooltip == text) return;
    _tooltip = text;
    TitleNode.TextTooltip = text;
  }

  protected override void OnSizeChanged()
  {
    base.OnSizeChanged();
    Layout();
  }

  private void Layout()
  {
    float right = Width - 8.0f;
    float buttonY = (Height - FlagButton.Height) / 2.0f;

    foreach (RowIconButtonNode button in new[] { FlagButton, BuyButton })
    {
      if (!button.IsVisible) continue;
      right -= button.Width;
      button.Position = new Vector2(right, buttonY);
      right -= 4.0f;
    }

    float left = 10.0f;
    if (_current?.Heading is null && ItemIcon.IsVisible)
    {
      ItemIcon.Position = new Vector2(left, (Height - ItemIcon.Height) / 2.0f);
      left += ItemIcon.Width + 6.0f;
    }

    float textWidth = right - left;

    if (_current?.Heading is not null)
    {
      // With a note (the total cost to buy the group), the heading moves up
      // and the note sits under it.
      bool note = _current.HeadingNote is not null;
      TitleNode.Size = new Vector2(textWidth, note ? 20.0f : Height - 4.0f);
      TitleNode.Position = new Vector2(left, note ? 10.0f : 8.0f);
      DetailNode.Size = new Vector2(textWidth, 16.0f);
      DetailNode.Position = new Vector2(left, 32.0f);
      return;
    }

    TitleNode.Size = new Vector2(textWidth, 20.0f);
    TitleNode.Position = new Vector2(left, 2.0f);

    DetailNode.Size = new Vector2(textWidth, 16.0f);
    DetailNode.Position = new Vector2(left, 21.0f);

    SecondNode.Size = new Vector2(textWidth, 16.0f);
    SecondNode.Position = new Vector2(left, 37.0f);
  }
}
