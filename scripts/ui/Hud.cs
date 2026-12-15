using Godot;

namespace ByteRPG;

/// Top-left party list: everyone's name and HP bar.
public partial class Hud : CanvasLayer
{
    VBoxContainer _list = null!;

    // UI is laid out for a fixed 480x270 canvas (stretch aspect "keep" letterboxes other window shapes).
    // shortcut: anchor HUD pieces to screen edges instead if letterboxing ever bothers players
    readonly ColorRect _xpBack = new()
        { Position = new Vector2(0, 268), Size = new Vector2(480, 2), Color = Toon.Ink with { A = 0.5f } };

    readonly ColorRect _xp = new() { Position = new Vector2(0, 268), Size = new Vector2(0, 2), Color = Toon.Butter };

    // top right: date, clock, weather and coins
    Label _date = null!, _clock = null!, _coins = null!;
    readonly ColorRect _fade = new() { Color = Toon.Ink with { A = 0 }, MouseFilter = Control.MouseFilterEnum.Ignore };
    Game? _game;

    public override void _Ready()
    {
        _list = new VBoxContainer { Position = new Vector2(6, 6), Theme = new Theme { DefaultFontSize = 10 } };
        _list.AddThemeConstantOverride("separation", 1);
        AddChild(_list);
        AddChild(_xpBack);
        AddChild(_xp);
        var box = new VBoxContainer
            { Position = new Vector2(330, 4), Size = new Vector2(146, 0), Theme = new Theme { DefaultFontSize = 10 } };
        box.AddThemeConstantOverride("separation", -2);
        AddChild(box);
        _date = Corner(box);
        _clock = Corner(box);
        _coins = Corner(box);
        _coins.AddThemeColorOverride("font_color", Toon.Butter);
        AddChild(_fade);
        _fade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    static Label Corner(VBoxContainer box)
    {
        var l = new Label { HorizontalAlignment = HorizontalAlignment.Right };
        l.AddThemeColorOverride("font_color", Colors.White);
        l.AddThemeColorOverride("font_outline_color", Toon.Ink);
        l.AddThemeConstantOverride("outline_size", 3);
        box.AddChild(l);
        return l;
    }

    public override void _Process(double delta)
    {
        if (_game == null || !IsInstanceValid(_game)) return;
        var sky = _game.Sky;
        _clock.Text =
            $"{Calendar.Clock(sky.Time)}  {(sky.Weather == 0 ? (sky.Time is > 0.25 and < 0.78 ? L.T("Weather_Sunny") : L.T("Weather_ClearNight")) : Sky.WeatherNames[sky.Weather])}";
    }

    /// Fades the screen to night and back (sleeping).
    public void Fade(double secs)
    {
        var t = _fade.CreateTween();
        t.TweenProperty(_fade, "color:a", 1f, secs * 0.4);
        t.TweenInterval(secs * 0.2);
        t.TweenProperty(_fade, "color:a", 0f, secs * 0.4);
    }

    public void Refresh(Game g)
    {
        _game = g;
        _date.Text = Calendar.Date(g.Sky.DayCount);
        _date.AddThemeColorOverride("font_color", Calendar.SeasonColors[g.Sky.Season].Lightened(0.2f));
        _coins.Text = L.T("Coins_N", g.Loot.Count(Multiplayer.GetUniqueId(), "coin"));
        foreach (var c in _list.GetChildren()) c.QueueFree();
        foreach (var (id, r) in g.Roster)
        {
            var max = g.MaxHp(id);
            var hp = g.Hp.TryGetValue(id, out var h) ? h : max;
            var row = new HBoxContainer();
            var name = new Label { Text = $"Lv{g.Lv(id)} {r.Name}", CustomMinimumSize = new Vector2(80, 0) };
            name.AddThemeColorOverride("font_color", r.Look.BodyColor.Lightened(0.3f));
            name.AddThemeColorOverride("font_outline_color", Toon.Ink);
            name.AddThemeConstantOverride("outline_size", 3);
            row.AddChild(name);
            var bar = new ProgressBar
            {
                MaxValue = max, Value = hp, ShowPercentage = false, CustomMinimumSize = new Vector2(60, 6),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
            };
            Ui.StyleBar(bar, hp * 3 < max ? Ui.Bubblegum.Darkened(0.15f) : Ui.Mint);
            row.AddChild(bar);
            _list.AddChild(row);
        }

        // own XP bar along the bottom edge
        var me = Multiplayer.GetUniqueId();
        if (g.Levels.TryGetValue(me, out var l))
        {
            _xp.Size = new Vector2(480f * l.Xp / Game.XpToNext(l.Lv), 2);
        }
    }
}