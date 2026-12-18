using System;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Paint your house: wall, roof and door colors, round or square windows. Changes apply live.
public partial class HouseUi : CanvasLayer
{
    public Houses Houses = null!;
    PanelContainer _panel = null!;
    HouseStyle _style = null!;
    VBoxContainer _rows = null!;

    public bool IsOpen => _panel.Visible;

    public override void _Ready()
    {
        _panel = new PanelContainer { Visible = false, Theme = Ui.Cute(10) };
        _panel.AddThemeStyleboxOverride("panel", Ui.Panel(Ui.Paper));
        AddChild(_panel);
        StickerTab.For(_panel, L.T("House_Paint"), Ui.Mint);
        _rows = new VBoxContainer();
        _rows.AddThemeConstantOverride("separation", 3);
        _panel.AddChild(_rows);
    }

    public void Open(HouseStyle s) { _style = s; _panel.Visible = true; Draw(); Ui.FocusFirst(_panel); }
    public void Close() => _panel.Visible = false;

    void Draw()
    {
        var focus = Ui.FocusIndex(_panel);
        foreach (var c in _rows.GetChildren()) { _rows.RemoveChild(c); c.QueueFree(); }
        _rows.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
        Swatches(L.T("House_Walls"), _style.Wall, i => _style = _style with { Wall = i });
        Swatches(L.T("House_Roof"), _style.Roof, i => _style = _style with { Roof = i });
        Swatches(L.T("House_Door"), _style.Door, i => _style = _style with { Door = i });
        var win = new Button { Text = _style.Round ? L.T("House_WindowsRound") : L.T("House_WindowsSquare") };
        win.Pressed += () => { _style = _style with { Round = !_style.Round }; Apply(); };
        _rows.AddChild(win);
        var tier = _style.Tier;
        if (tier < Houses.Expansions.Length)
        {
            var (label, cost) = Houses.Expansions[tier];
            var me = Multiplayer.GetUniqueId();
            var loot = Houses.GetParent<Game>().Loot;
            var can = cost.All(c => loot.Count(me, c.Key) >= c.Value);
            var grow = new Button { Text = $"{L.T(label)} ({string.Join(", ", cost.Select(c => $"{ItemDef.Get(c.Key)?.Name} {loot.Count(me, c.Key)}/{c.Value}"))})", Disabled = !can };
            grow.Pressed += () => { Houses.RequestExpand(); _style = _style with { Tier = tier + 1 }; Draw(); };
            _rows.AddChild(grow);
        }
        else _rows.AddChild(new Label { Text = L.T("House_FullyExpanded") });
        var game = Houses.GetParent<Game>();
        var myName = game.Roster.TryGetValue(Multiplayer.GetUniqueId(), out var mr) ? mr.Name : "";
        if ((game.Marriage.SpouseOf(myName) ?? game.Marriage.SweetheartOf(myName)) is { } partner)
        {
            var sep = new Button { Text = L.T("House_Separate", Marriage.NameOf(partner)) };
            sep.Pressed += () =>
            {
                if (sep.Text != L.T("House_ReallySeparate")) { sep.Text = L.T("House_ReallySeparate"); return; }
                game.Marriage.RequestSeparate();
                Close();
            };
            _rows.AddChild(sep);
        }
        var done = new Button { Text = L.T("Ui_Done") };
        done.Pressed += Close;
        _rows.AddChild(done);
        Ui.Place(_panel, Control.LayoutPreset.CenterTop, 40);
        Ui.Refocus(_panel, focus);
    }

    void Swatches(string label, int selected, Action<int> set)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 3);
        row.AddChild(new Label { Text = label, CustomMinimumSize = new Vector2(38, 0) });
        for (var i = 0; i < Toon.PlayerColors.Length; i++)
        {
            var idx = i;
            var b = new Button { CustomMinimumSize = new Vector2(13, 13) };
            var sb = Ui.Sticker(Toon.PlayerColors[i], 4, i == selected ? 3 : 1, 0, 0);
            sb.SetBorderWidthAll(i == selected ? 2 : 1);
            foreach (var st in new[] { "normal", "hover", "pressed", "focus" }) b.AddThemeStyleboxOverride(st, sb);
            b.Pressed += () => { set(idx); Apply(); };
            row.AddChild(b);
        }
        _rows.AddChild(row);
    }

    void Apply()
    {
        Houses.RequestPaint(_style);
        Draw();
    }
}
