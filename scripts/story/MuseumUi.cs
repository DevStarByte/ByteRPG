using System.Linq;
using Godot;

namespace Bytebloom;

/// The collection board: everything the town wants one of, who donated it, and a Donate button for what you carry.
public partial class MuseumUi : CanvasLayer
{
    public Game G = null!;
    PanelContainer _panel = null!;
    GridContainer _grid = null!;
    Label _progress = null!;

    public override void _Ready()
    {
        _panel = new PanelContainer { Visible = false, Theme = Ui.Cute(8) };
        _panel.AddThemeStyleboxOverride("panel", Ui.Panel(Ui.Paper));
        AddChild(_panel);
        StickerTab.For(_panel, L.T("Museum_Title"), Toon.Lilac);
        var col = new VBoxContainer();
        _panel.AddChild(col);
        _progress = new Label { HorizontalAlignment = HorizontalAlignment.Right };
        _progress.AddThemeColorOverride("font_color", Ui.Ink.Lightened(0.35f));
        col.AddChild(_progress);
        _grid = new GridContainer { Columns = 4 };
        _grid.AddThemeConstantOverride("h_separation", 4);
        _grid.AddThemeConstantOverride("v_separation", 0);
        col.AddChild(_grid);
        G.Loot.Changed += Refresh;
        G.Villagers.MuseumChanged += Refresh;
    }

    public override void _ExitTree()
    {
        G.Loot.Changed -= Refresh;
        G.Villagers.MuseumChanged -= Refresh;
    }

    public bool IsOpen => _panel.Visible;

    public void Open()
    {
        _panel.Visible = true;
        Refresh();
        Ui.FocusFirst(_panel);
    }

    public void Close() => _panel.Visible = false;

    void Refresh()
    {
        if (!_panel.Visible) return;
        var focus = Ui.FocusIndex(_panel);
        _grid.Columns = Mathf.Clamp((int)((Ui.Screen.X - 40) / 106), 2, 4); // fewer columns at a big UI size
        foreach (var c in _grid.GetChildren())
        {
            _grid.RemoveChild(c);
            c.QueueFree();
        }

        var me = Multiplayer.GetUniqueId();
        var museum = G.Villagers.Museum;
        _progress.Text = L.T("Museum_Progress", museum.Count, Villagers.Collectibles.Length, Villagers.DonationReward);
        foreach (var item in Villagers.Collectibles)
        {
            var def = ItemDef.Get(item)!;
            if (museum.TryGetValue(item, out var by))
            {
                var l = new Label
                    { Text = $"{def.Name} ({by})", CustomMinimumSize = new Vector2(102, 0), ClipText = true };
                l.AddThemeColorOverride("font_color", def.Color.Darkened(0.45f));
                _grid.AddChild(l);
            }
            else if (G.Loot.Count(me, item) > 0)
            {
                var b = new Button
                    { Text = L.T("Museum_Donate", def.Name), CustomMinimumSize = new Vector2(102, 0), ClipText = true };
                var it = item;
                b.Pressed += () => G.Villagers.RequestDonate(it);
                _grid.AddChild(b);
            }
            else
            {
                var l = new Label { Text = "???", CustomMinimumSize = new Vector2(102, 0) };
                l.AddThemeColorOverride("font_color", Ui.Ink.Lightened(0.55f));
                _grid.AddChild(l);
            }
        }

        Ui.Place(_panel, Control.LayoutPreset.Center);
        Ui.Refocus(_panel, focus);
    }
}