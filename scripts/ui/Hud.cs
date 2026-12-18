using Godot;

namespace Bytebloom;

/// Top-left party list: everyone's name and HP bar, and the guide's goal under it. Top right: the sky clock, date, time, weather and coins.
public partial class Hud : CanvasLayer
{
    VBoxContainer _list = null!;

    // top right: date, clock, weather and coins
    Label _date = null!, _clock = null!, _coins = null!, _goal = null!;
    PanelContainer _panel = null!;
    readonly SkyClock _skyClock = new() { CustomMinimumSize = new Vector2(26, 26) };
    readonly ColorRect _fade = new() { Color = Toon.Ink with { A = 0 }, MouseFilter = Control.MouseFilterEnum.Ignore };
    readonly Label _caption = new() // a line on the dark of the fade (bedtime)
    {
        Modulate = Colors.Transparent, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    Game? _game;

    public override void _Ready()
    {
        Layer = 0; // under every window (they use the default layer 1), so open menus cover the HUD
        var left = new VBoxContainer { Position = new Vector2(6, 6), Theme = new Theme { DefaultFontSize = 10 } };
        left.AddThemeConstantOverride("separation", 3);
        AddChild(left);
        _list = new VBoxContainer();
        _list.AddThemeConstantOverride("separation", 1);
        left.AddChild(_list);
        _goal = Corner(left); // the first-day guide's goal under the party (see Guide); the story tracker owns the right
        _goal.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        _goal.AddThemeFontSizeOverride("font_size", 9);
        _goal.AddThemeStyleboxOverride("normal", Ui.Sticker(Ui.Mint.Lerp(Ui.Paper, 0.4f), 6, 2, 5, 0));
        _goal.Visible = false;
        // top right: a sticker panel tinted by season (sky clock, date, time and weather), coins below it
        var corner = new VBoxContainer { Theme = new Theme { DefaultFontSize = 9 } };
        corner.AddThemeConstantOverride("separation", 2);
        AddChild(corner);
        corner.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        corner.OffsetLeft = corner.OffsetRight = -4; // grows leftwards from 4px off the right edge
        corner.OffsetTop = 4;
        corner.GrowHorizontal = Control.GrowDirection.Begin;
        _panel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd };
        corner.AddChild(_panel);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 5);
        _panel.AddChild(row);
        row.AddChild(_skyClock);
        var lines = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        lines.AddThemeConstantOverride("separation", -1);
        row.AddChild(lines);
        _date = Corner(lines);
        _date.AddThemeFontOverride("font", Ui.Display);
        _clock = Corner(lines);
        _clock.AddThemeColorOverride("font_color", Toon.Ink.Lightened(0.2f));
        _coins = Corner(corner);
        _coins.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        _coins.AddThemeStyleboxOverride("normal", Ui.Sticker(Ui.Butter, 6, 2, 5, 0));
        AddChild(_fade);
        _fade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _caption.Theme = Ui.Cute(13);
        _caption.AddThemeColorOverride("font_color", Toon.Cream);
        AddChild(_caption);
        _caption.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _caption.OffsetLeft = _caption.OffsetRight = 0;
        _caption.AnchorLeft = 0.15f;
        _caption.AnchorRight = 0.85f;
    }

    static Label Corner(Container box)
    {
        var l = new Label();
        l.AddThemeColorOverride("font_color", Toon.Ink);
        box.AddChild(l);
        return l;
    }

    public override void _Process(double delta)
    {
        if (_game == null || !IsInstanceValid(_game)) return;
        var sky = _game.Sky;
        _clock.Text =
            $"{Calendar.WeekdayName(sky.DayCount)} {Calendar.Clock(sky.Time)}  {(sky.Weather == 0 ? (sky.Time is > 0.25 and < 0.78 ? L.T("Weather_Sunny") : L.T("Weather_ClearNight")) : Sky.WeatherNames[sky.Weather])}";
    }

    public void Goal(string? text)
    {
        _goal.Text = text ?? "";
        _goal.Visible = text != null;
    }

    /// Fades the screen to night and back (sleeping).
    public void Fade(double secs, string caption = "")
    {
        var t = _fade.CreateTween();
        t.TweenProperty(_fade, "color:a", 1f, secs * 0.4);
        t.TweenInterval(secs * 0.2);
        t.TweenProperty(_fade, "color:a", 0f, secs * 0.4);
        if (caption == "") return;
        _caption.Text = caption;
        var c = _caption.CreateTween();
        c.TweenInterval(secs * 0.25);
        c.TweenProperty(_caption, "modulate:a", 1f, secs * 0.15);
        c.TweenInterval(secs * 0.3);
        c.TweenProperty(_caption, "modulate:a", 0f, secs * 0.15);
    }

    public void Refresh(Game g)
    {
        _game = g;
        _date.Text = Calendar.Date(g.Sky.DayCount);
        _panel.AddThemeStyleboxOverride("panel", Ui.Sticker(Calendar.SeasonColors[g.Sky.Season].Lerp(Ui.Paper, 0.55f), 8, 3, 4, 3));
        _skyClock.G = g;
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
    }
}
/// A round clock whose face is a window onto today's sky: it takes the sky's own color (dawn pink, day blue,
/// sunset peach, night indigo, grey in rain), with the sun crossing it by day and the moon by night.
public partial class SkyClock : Control
{
    public Game? G;

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        if (G == null || !IsInstanceValid(G) || G.World.Env == null) return;
        var c = Size / 2;
        var r = Mathf.Min(Size.X, Size.Y) / 2 - 1;
        var t = G.Sky.Time;
        var face = G.World.Env.BackgroundColor;
        DrawCircle(c, r, face);
        var ink = face.Luminance < 0.45f ? Toon.Cream : Toon.Ink; // hands stay readable on the night sky

        // sun from 6 am to about 6:40 pm (when the HUD says "Sunny"), moon the rest; both rise left and set right
        var day = t is > 0.25 and < 0.78;
        var f = day ? (t - 0.25) / 0.53 : (t + 1 - 0.78) % 1 / 0.47;
        var a = Mathf.Pi + (float)f * Mathf.Pi;
        var body = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * 0.58f;
        if (day)
        {
            DrawCircle(body, r * 0.22f, Toon.Butter);
        }
        else
        {
            DrawCircle(body, r * 0.2f, Toon.Cream);
            DrawCircle(body + new Vector2(r * 0.09f, -r * 0.06f), r * 0.16f, face); // bite out a crescent
        }

        for (var i = 0; i < 4; i++)
        {
            DrawCircle(c + Vector2.Right.Rotated(i * Mathf.Pi / 2) * (r - 2.5f), 0.7f, ink);
        }

        // hands in the clock text's 10-minute steps, so the face and the text agree
        var minutes = (int)(t * 24 * 60) / 10 * 10;
        var hour = Vector2.Up.Rotated(minutes / 60 % 12 / 12f * Mathf.Tau);
        var minute = Vector2.Up.Rotated(minutes % 60 / 60f * Mathf.Tau);
        DrawLine(c, c + hour * r * 0.45f, ink, 2, true);
        DrawLine(c, c + minute * r * 0.7f, ink, 1.2f, true);
        DrawCircle(c, 1.3f, ink);
        DrawArc(c, r, 0, Mathf.Tau, 32, Toon.Ink, 2, true);
    }
}
