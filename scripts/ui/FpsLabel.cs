using Godot;

namespace Bytebloom;

/// Small FPS counter in the top-right corner, shown when the setting is on.
public partial class FpsLabel : CanvasLayer
{
    readonly Label _l = new() { HorizontalAlignment = HorizontalAlignment.Right, GrowHorizontal = Control.GrowDirection.Begin };

    public override void _Ready()
    {
        Layer = 100;
        _l.AddThemeFontSizeOverride("font_size", 8);
        _l.AddThemeColorOverride("font_color", Colors.White);
        _l.AddThemeColorOverride("font_outline_color", Toon.Ink);
        _l.AddThemeConstantOverride("outline_size", 3);
        AddChild(_l);
        _l.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight);
        (_l.OffsetLeft, _l.OffsetRight, _l.OffsetTop, _l.OffsetBottom) = (-60, -4, -12, -2);
    }

    public override void _Process(double delta)
    {
        _l.Visible = Settings.ShowFps;
        if (_l.Visible) _l.Text = $"{Engine.GetFramesPerSecond()} fps";
    }
}