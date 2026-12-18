using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Bag window (I / Tab / gamepad Y): click an item to equip, unequip or eat it.
public partial class InventoryUi : CanvasLayer
{
    public Loot Loot = null!;
    PanelContainer _panel = null!;
    VBoxContainer _rows = null!;

    public override void _Ready()
    {
        _panel = new PanelContainer { Visible = false, Theme = Ui.Cute(10) };
        _panel.AddThemeStyleboxOverride("panel", Ui.Panel(Ui.Paper));
        AddChild(_panel);
        StickerTab.For(_panel, L.T("Bag_Title"), Ui.Sky);
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        _panel.AddChild(_scroll);
        _rows = new VBoxContainer();
        _rows.AddThemeConstantOverride("separation", 0);
        _scroll.AddChild(_rows);
        Loot.Changed += Refresh;
        G.Pets.Changed += Refresh;
    }

    public override void _ExitTree() { Loot.Changed -= Refresh; G.Pets.Changed -= Refresh; }

    Game G => Loot.GetParent<Game>();
    string? _npcNear;

    /// Walking up to a villager turns clicks into gifts: redraw when that changes.
    public override void _Process(double delta)
    {
        if (!_panel.Visible || G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString()) is not { } me) return;
        var npc = G.Story.NearestNpc(me.GlobalPosition);
        if (npc == _npcNear) return;
        _npcNear = npc;
        Refresh();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!e.IsActionPressed("inventory") || Chat.Typing) return;
        _panel.Visible = !_panel.Visible;
        if (_panel.Visible) Audio.Play("page", -4);
        Refresh();
        Ui.FocusFirst(_panel);
    }

    public bool IsOpen => _panel.Visible;
    public void Close() => _panel.Visible = false;
    ScrollContainer _scroll = null!;

    void Refresh()
    {
        if (!_panel.Visible) return;
        var focus = Ui.FocusIndex(_panel);
        foreach (var c in _rows.GetChildren()) { _rows.RemoveChild(c); c.QueueFree(); }
        var me = Multiplayer.GetUniqueId();
        Line(L.T("Coins_N", Loot.Count(me, "coin")), Toon.Butter.Darkened(0.45f));
        if (_npcNear != null) Line(L.T("Bag_GiftHint", Story.Data.Npc(_npcNear).Name), Toon.Pink.Darkened(0.35f));
        var gear = Loot.Gear.GetValueOrDefault(me) ?? new();
        foreach (var slot in ItemDef.Slots)
        {
            var item = gear.TryGetValue(slot, out var id) ? ItemDef.Get(id) : null;
            Button($"{L.T("Slot_" + slot)}: {item?.Name ?? L.T("Bag_NothingEquipped")}", item?.Id, Toon.Ink);
        }
        var bag = Loot.Bags.GetValueOrDefault(me);
        if (bag == null || bag.All(b => b.Key == "coin")) Line(L.T("Bag_Empty"), Toon.Ink.Lightened(0.4f));
        else foreach (var kind in bag.Where(b => b.Key != "coin" && ItemDef.Get(b.Key) != null)
                     .Select(b => (Def: ItemDef.Get(b.Key)!, N: b.Value)).GroupBy(b => b.Def.Kind)
                     .OrderBy(g => System.Array.IndexOf(ItemDef.Kinds, g.Key)))
        {
            Line(L.T("Kind_" + kind.Key), Toon.Ink.Lightened(0.45f));
            foreach (var (def, n) in kind.OrderBy(b => b.Def.Name))
                Button($"{def.Name} x{n}{(_npcNear != null ? "" : Hint(def))}", def.Id, def.Color.Darkened(0.45f));
        }
        // pets: click to switch between the ones befriended; the closest one still to win over
        var pets = G.Pets;
        var myPet = G.Roster.TryGetValue(me, out var r) ? r.Look.Pet : 0;
        if (pets.MyPets.Count > 0)
        {
            var b = new Button { Text = L.T("Bag_Pet", Pet.Names[myPet]), Flat = true, Alignment = HorizontalAlignment.Left };
            b.AddThemeColorOverride("font_color", Toon.Pink.Darkened(0.35f));
            b.Pressed += pets.Cycle;
            _rows.AddChild(b);
        }
        if (pets.NextGoal() is { } next) Line(L.T("Bag_NextPet", Pets.Hint(next, pets.MyStats)), Toon.Ink.Lightened(0.3f));
        Line(L.T("Bag_Skills", Skills.Summary(pets.MyStats)), Toon.Mint.Darkened(0.45f));
        if (Skills.Pending(pets.MyStats) is var (pathSkill, _))
        {
            var pb = new Button { Text = L.T("Bag_Path", Skills.Name(pathSkill)), Flat = true, Alignment = HorizontalAlignment.Left };
            pb.AddThemeColorOverride("font_color", Toon.Butter.Darkened(0.45f));
            pb.Pressed += pets.OpenPath;
            _rows.AddChild(pb);
        }
        // friendship with the villagers
        Line(L.T("Bag_Hearts", string.Join("  ", G.Story.Residents.Select(n => $"{n.Name} {Villagers.Hearts(G.Story.Vars, n.Id)}/{Villagers.MaxHearts}"))), Toon.Pink.Darkened(0.35f));
        // top right under the clock, growing to the left; a full bag scrolls instead of running off the screen
        _scroll.CustomMinimumSize = new Vector2(Ui.Fit(170) + 8, Mathf.Min(_rows.GetCombinedMinimumSize().Y, Ui.FitHeight(52, 8)));
        Ui.Place(_panel, Control.LayoutPreset.TopRight, 10);
        _panel.Position += new Vector2(0, 42);
        Ui.Refocus(_panel, focus);
    }

    static string Hint(ItemDef d) =>
        d.Id == "bouquet" ? L.T("Hint_Bouquet") :
        d.Id == "pendant" ? L.T("Hint_Pendant") :
        d.Slot == "furniture" ? L.T("Hint_Furniture") :
        d.Slot == "tool" ? L.T("Hint_Tool") :
        Band.Is(d.Id) ? L.T("Hint_Instrument") :
        d.Id == Hangout.Rocket ? L.T("Hint_Firework") :
        Crop.FromSeeds(d.Id) is { } c ? L.T("Hint_Seeds", L.Season(c.Season)) :
        d.Slot is "wallpaper" or "floor" ? L.T("Hint_Decor") :
        d.Heal > 0 ? L.T("Hint_Eat", d.Heal) : d.DmgPct > 0 ? L.T("Hint_Dmg", d.DmgPct) : d.Hp > 0 ? L.T("Hint_Hp", d.Hp) : d.SpeedPct > 0 ? L.T("Hint_Speed", d.SpeedPct) : "";

    void Line(string text, Color c)
    {
        var l = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(Ui.Fit(170), 0) };
        l.AddThemeColorOverride("font_color", c);
        _rows.AddChild(l);
    }

    void Button(string text, string? item, Color c)
    {
        var b = new Button { Text = text, Flat = true, Alignment = HorizontalAlignment.Left, Disabled = item == null };
        b.AddThemeColorOverride("font_color", c);
        b.AddThemeColorOverride("font_disabled_color", Toon.Ink.Lightened(0.4f));
        if (item != null) b.Pressed += () => Loot.RequestUse(item);
        _rows.AddChild(b);
    }
}
