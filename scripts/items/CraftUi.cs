using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ByteRPG;

/// Recipe list for the station you're standing at. Click a recipe to make it.
public partial class CraftUi : CanvasLayer
{
    public Loot Loot = null!;
    public string? Station;
    PanelContainer _panel = null!;
    VBoxContainer _rows = null!;

    public override void _Ready()
    {
        _panel = new PanelContainer { Position = new Vector2(120, 30), Size = new Vector2(240, 150), Visible = false, Theme = Ui.Cute(10) };
        _panel.AddThemeStyleboxOverride("panel", Ui.Panel(Ui.Paper));
        AddChild(_panel);
        _tab = StickerTab.For(_panel, "", Ui.Butter);
        _rows = new VBoxContainer();
        _rows.AddThemeConstantOverride("separation", 0);
        _panel.AddChild(_rows);
        Loot.Changed += Refresh;
    }

    public override void _ExitTree() => Loot.Changed -= Refresh;

    public void Open(string station, string title)
    {
        Station = station;
        _panel.Visible = true;
        _title = title;
        _tab.Text = title;
        Refresh();
    }

    public void Close() { Station = null; _panel.Visible = false; }
    public bool IsOpen => _panel.Visible;
    string _title = "";
    StickerTab _tab = null!;

    void Refresh()
    {
        if (!_panel.Visible || Station == null) return;
        foreach (var c in _rows.GetChildren()) { _rows.RemoveChild(c); c.QueueFree(); }
        var me = Multiplayer.GetUniqueId();
        var title = new Label { Text = "Pick something to make. F closes.", HorizontalAlignment = HorizontalAlignment.Right };
        title.AddThemeColorOverride("font_color", Ui.Ink.Lightened(0.35f));
        title.AddThemeFontSizeOverride("font_size", 9);
        _rows.AddChild(title);
        foreach (var r in Recipe.All.Where(r => r.Station == Station))
        {
            var can = r.Needs.All(n => Loot.Count(me, n.Key) >= n.Value);
            var needs = string.Join(", ", r.Needs.Select(n => $"{ItemDef.Get(n.Key)?.Name} {Loot.Count(me, n.Key)}/{n.Value}"));
            var b = new Button { Text = $"{ItemDef.Get(r.Output)?.Name}  ({needs})", Flat = true, Alignment = HorizontalAlignment.Left, Disabled = !can };
            b.AddThemeColorOverride("font_color", Toon.Ink);
            b.AddThemeColorOverride("font_disabled_color", Toon.Ink.Lightened(0.45f));
            var id = r.Id;
            b.Pressed += () => Loot.RequestCraft(id);
            _rows.AddChild(b);
        }
        _panel.ResetSize();
    }
}
