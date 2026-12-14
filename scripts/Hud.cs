using Godot;

namespace ByteRPG;

/// Top-left party list: everyone's name and HP bar.
public partial class Hud : CanvasLayer
{
    VBoxContainer _list = null!;

    public override void _Ready()
    {
        _list = new VBoxContainer { Position = new Vector2(6, 6), Theme = new Theme { DefaultFontSize = 10 } };
        _list.AddThemeConstantOverride("separation", 1);
        AddChild(_list);
    }

    public void Refresh(Game g)
    {
        foreach (var c in _list.GetChildren()) c.QueueFree();
        foreach (var (id, r) in g.Roster)
        {
            var max = r.Look.ClassDef.MaxHp;
            var hp = g.Hp.TryGetValue(id, out var h) ? h : max;
            var row = new HBoxContainer();
            var name = new Label { Text = r.Name, CustomMinimumSize = new Vector2(64, 0) };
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
    }
}
