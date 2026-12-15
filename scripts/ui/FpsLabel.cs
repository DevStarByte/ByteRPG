using Godot;

namespace ByteRPG;

/// Small FPS counter in the top-right corner, shown when the setting is on.
public partial class FpsLabel : CanvasLayer
{
    readonly Label _l = new()
    {
        Position = new Vector2(420, 258), Size = new Vector2(56, 10), HorizontalAlignment = HorizontalAlignment.Right
    };

    public override void _Ready()
    {
        Layer = 100;
        _l.AddThemeFontSizeOverride("font_size", 8);
        _l.AddThemeColorOverride("font_color", Colors.White);
        _l.AddThemeColorOverride("font_outline_color", Toon.Ink);
        _l.AddThemeConstantOverride("outline_size", 3);
        AddChild(_l);
    }

    public override void _Process(double delta)
    {
        _l.Visible = Settings.ShowFps;
        if (_l.Visible) _l.Text = $"{Engine.GetFramesPerSecond()} fps";
    }
}