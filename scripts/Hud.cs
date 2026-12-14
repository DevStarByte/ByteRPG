using Godot;

namespace ByteRPG;

/// Top-left party list: everyone's name and HP bar.
public partial class Hud : CanvasLayer
{
    VBoxContainer _list = null!;
    readonly ProgressBar _xp = new() { Position = new Vector2(0, 267), Size = new Vector2(480, 3), ShowPercentage = false };

    public override void _Ready()
    {
        _list = new VBoxContainer { Position = new Vector2(6, 6), Theme = new Theme { DefaultFontSize = 10 } };
        _list.AddThemeConstantOverride("separation", 1);
        AddChild(_list);
        _xp.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = Toon.Ink with { A = 0.5f } });
        _xp.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = Toon.Butter });
        AddChild(_xp);
    }

    public void Refresh(Game g)
    {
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
            var bar = new ProgressBar { MaxValue = max, Value = hp, ShowPercentage = false, CustomMinimumSize = new Vector2(60, 6), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
            bar.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = Toon.Ink });
            bar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = new Color("#ff6f9f") });
            row.AddChild(bar);
            _list.AddChild(row);
        }
        // own XP bar along the bottom edge
        var me = Multiplayer.GetUniqueId();
        if (g.Levels.TryGetValue(me, out var l))
        {
            _xp.MaxValue = Game.XpToNext(l.Lv);
            _xp.Value = l.Xp;
        }
    }
}
