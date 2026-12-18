using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// The shop counter (buy today's stock) and the sell crate (sell from your bag, paid next morning). F closes.
public partial class StoreUi : CanvasLayer
{
    public Game G = null!;
    public string? Mode; // "shop", "catalog" (at the shop too) or "crate"
    PanelContainer _panel = null!;
    VBoxContainer _rows = null!;
    StickerTab _tab = null!;

    public override void _Ready()
    {
        _panel = new PanelContainer { Visible = false, Theme = Ui.Cute(10) };
        _panel.AddThemeStyleboxOverride("panel", Ui.Panel(Ui.Paper));
        AddChild(_panel);
        _tab = StickerTab.For(_panel, "", Ui.Butter);
        var scroll = _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        _panel.AddChild(scroll);
        _rows = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _rows.AddThemeConstantOverride("separation", 0);
        scroll.AddChild(_rows);
        G.Loot.Changed += Refresh;
    }

    public override void _ExitTree() => G.Loot.Changed -= Refresh;

    public bool IsOpen => _panel.Visible;

    public void Open(string mode)
    {
        Mode = mode;
        _tab.Text = mode == "shop"
            ? L.T("Store_ShopTab", L.Season(G.Sky.Season), Calendar.Day(G.Sky.DayCount))
            : mode == "catalog" ? L.T("Catalog_Tab") : L.T("Sign_SellCrate");
        _panel.Visible = true;
        Refresh();
        Ui.FocusFirst(_panel);
    }

    ScrollContainer _scroll = null!;

    public void Close()
    {
        Mode = null;
        _panel.Visible = false;
    }

    void Refresh()
    {
        if (!_panel.Visible) return;
        var focus = Ui.FocusIndex(_panel);
        foreach (var c in _rows.GetChildren())
        {
            _rows.RemoveChild(c);
            c.QueueFree();
        }

        var me = Multiplayer.GetUniqueId();
        var coins = G.Loot.Count(me, "coin");
        if (Mode == "catalog")
        {
            var owned = G.Pets.MyStats.Keys.Where(k => k.StartsWith(Stamps.Owned)).Select(k => k[Stamps.Owned.Length..])
                .Where(Stamps.Catalogs).OrderBy(i => ItemDef.Get(i)!.Slot).ThenBy(i => ItemDef.Get(i)!.Name).ToList();
            Line(L.T("Catalog_Intro", owned.Count, ItemDef.All.Count(d => Stamps.Catalogs(d.Id)), coins));
            Row(L.T("Catalog_Back"), "<", true, () => Open("shop"));
            foreach (var item in owned)
            {
                var price = Shop.Price(ItemDef.Get(item)!);
                var it = item;
                Row(ItemDef.Get(item)!.Name, $"{price}", coins >= price, () => G.Shop.RequestOrder(it));
            }
        }
        else if (Mode == "shop")
        {
            Line(L.T("Store_YouHave", coins));
            Row(L.T("Catalog_Open"), ">", true, () => Open("catalog"));
            foreach (var (item, price) in Shop.Stock(G.Sky.DayCount))
            {
                var def = ItemDef.Get(item)!;
                var extra = Crop.FromSeeds(item) is { } c
                    ? L.T("Store_SeedInfo", c.Days, c.Regrow > 0 ? L.T("Store_Regrows", c.Regrow) : "")
                    : "";
                var it = item;
                Row($"{def.Name}{extra}", $"{price}", coins >= price, () => G.Shop.RequestBuy(it));
            }
        }
        else
        {
            Line(G.Shop.Pending > 0 ? L.T("Store_InCrate", G.Shop.Pending) : L.T("Store_PutIn"));
            var bag = (G.Loot.Bags.GetValueOrDefault(me) ?? new())
                .Where(b => b.Key != "coin" && ItemDef.Get(b.Key)?.Value > 0).OrderBy(b => b.Key).ToList();
            if (bag.Count == 0) Line(L.T("Store_NothingToSell"));
            foreach (var (item, n) in bag)
            {
                var def = ItemDef.Get(item)!;
                var it = item;
                var row = Row($"{def.Name} x{n}", $"+{G.Shop.Pay(def, 1, G.Pets.MyStats)}", true, () => G.Shop.RequestSell(it, 1));
                if (n > 1)
                {
                    var all = new Button { Text = L.T("Store_SellAll", G.Shop.Pay(def, n, G.Pets.MyStats)) };
                    var count = n;
                    all.Pressed += () => G.Shop.RequestSell(it, count);
                    row.AddChild(all);
                }
            }
        }

        _scroll.CustomMinimumSize = new Vector2(Ui.Fit(250), Mathf.Min(170, Ui.FitHeight(26)));
        Ui.Place(_panel, Control.LayoutPreset.CenterTop, 26);
        Ui.Refocus(_panel, focus);
    }

    void Line(string text)
    {
        var l = new Label
            { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(Ui.Fit(240), 0) };
        l.AddThemeColorOverride("font_color", Ui.Ink.Lightened(0.35f));
        l.AddThemeFontSizeOverride("font_size", 9);
        _rows.AddChild(l);
    }

    HBoxContainer Row(string label, string button, bool enabled, System.Action pressed)
    {
        var row = new HBoxContainer();
        var l = new Label { Text = label, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClipText = true };
        l.AddThemeColorOverride("font_color", Toon.Ink);
        row.AddChild(l);
        var b = new Button { Text = button, Disabled = !enabled, CustomMinimumSize = new Vector2(40, 0) };
        b.Pressed += pressed;
        row.AddChild(b);
        _rows.AddChild(row);
        return row;
    }
}