using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ByteRPG;

/// Bag window (I / Tab / gamepad Y): click an item to equip, unequip or eat it.
public partial class InventoryUi : CanvasLayer
{
    public Loot Loot = null!;
    PanelContainer _panel = null!;
    VBoxContainer _rows = null!;

    public override void _Ready()
    {
        _panel = new PanelContainer { Position = new Vector2(300, 40), Size = new Vector2(170, 150), Visible = false, Theme = Ui.Cute(10) };
        _panel.AddThemeStyleboxOverride("panel", Ui.Panel(Ui.Paper));
        AddChild(_panel);
        StickerTab.For(_panel, "Bag", Ui.Sky);
        _rows = new VBoxContainer();
        _rows.AddThemeConstantOverride("separation", 0);
        _panel.AddChild(_rows);
        Loot.Changed += Refresh;
    }

    public override void _ExitTree() => Loot.Changed -= Refresh;

    public override void _UnhandledInput(InputEvent e)
    {
        if (!e.IsActionPressed("inventory") || Chat.Typing) return;
        _panel.Visible = !_panel.Visible;
        Refresh();
    }

    void Refresh()
    {
        if (!_panel.Visible) return;
        foreach (var c in _rows.GetChildren()) { _rows.RemoveChild(c); c.QueueFree(); }
        var me = Multiplayer.GetUniqueId();
        var gear = Loot.Gear.GetValueOrDefault(me) ?? new();
        foreach (var slot in ItemDef.Slots)
        {
            var item = gear.TryGetValue(slot, out var id) ? ItemDef.Get(id) : null;
            Button($"{char.ToUpper(slot[0])}{slot[1..]}: {item?.Name ?? "nothing equipped"}", item?.Id, Toon.Ink);
        }
        var bag = Loot.Bags.GetValueOrDefault(me);
        if (bag == null || bag.Count == 0) Line("(empty, go pop some slimes!)", Toon.Ink.Lightened(0.4f));
        else foreach (var (id, n) in bag.OrderBy(b => b.Key))
            if (ItemDef.Get(id) is { } def) Button($"{def.Name} x{n}{Hint(def)}", id, def.Color.Darkened(0.45f));
    }

    static string Hint(ItemDef d) =>
        d.Id == "bouquet" ? "  (give to someone next to you)" :
        d.Id == "pendant" ? "  (sweethearts: propose to them)" :
        d.Slot == "furniture" ? "  (place at home)" :
        d.Slot is "wallpaper" or "floor" ? "  (use while decorating)" :
        d.Heal > 0 ? $"  (eat: +{d.Heal} HP)" : d.DmgPct > 0 ? $"  (+{d.DmgPct:P0} dmg)" : d.Hp > 0 ? $"  (+{d.Hp} HP)" : d.SpeedPct > 0 ? $"  (+{d.SpeedPct:P0} speed)" : "";

    void Line(string text, Color c)
    {
        var l = new Label { Text = text };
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
