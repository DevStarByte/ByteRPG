using System;
using Godot;

namespace ByteRPG;

/// Settings panel, used from the title screen and in-game (Esc). In-game it also offers "Leave game".
public partial class SettingsUi : Control
{
    public Action? Closed, Leave;
    Label? _fps;

    public override void _Ready()
    {
        Theme = Ui.Cute(11);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop; // block clicks to the game behind
        var dim = new ColorRect { Color = Toon.Ink with { A = 0.35f } };
        AddChild(dim);
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var panel = new PanelContainer { Position = new Vector2(130, 5), Size = new Vector2(220, 260) };
        panel.AddThemeStyleboxOverride("panel", Ui.Panel(Ui.Paper));
        AddChild(panel);
        StickerTab.For(panel, "Settings", Ui.Bubblegum);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 3);
        panel.AddChild(col);
        col.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });

        Toggle(col, "Fullscreen", Settings.Fullscreen, v => Settings.Fullscreen = v);
        Toggle(col, "VSync", Settings.VSync, v => Settings.VSync = v);
        Toggle(col, "Shadows", Settings.Shadows, v => Settings.Shadows = v);
        Slider(col, "Render scale", Settings.RenderScale, 0.5f, 1, 0.05f, v => Settings.RenderScale = v, v => $"{v:P0}");
        Slider(col, "Camera speed", Settings.CameraSpeed, 0.25f, 3, 0.05f, v => Settings.CameraSpeed = v, v => $"{v:0.00}x");
        Toggle(col, "Invert camera", Settings.InvertCamera, v => Settings.InvertCamera = v);
        Toggle(col, "Show FPS", Settings.ShowFps, v => Settings.ShowFps = v);
        Slider(col, "Music", Settings.MusicVolume, 0, 1, 0.05f, v => Settings.MusicVolume = v, v => $"{v:P0}");
        Slider(col, "Sounds", Settings.SfxVolume, 0, 1, 0.05f, v => Settings.SfxVolume = v, v => $"{v:P0}");

        var row = new HBoxContainer();
        col.AddChild(row);
        var back = new Button { Text = "Back", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        back.Pressed += () => Closed?.Invoke();
        row.AddChild(back);
        if (Leave == null) // title screen only: start the shared world over
        {
            var reset = new Button { Text = "Reset world", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            reset.Pressed += () =>
            {
                if (reset.Text != "Really reset?") { reset.Text = "Really reset?"; return; }
                Save.DeleteWorld();
                reset.Text = "World reset";
                reset.Disabled = true;
            };
            row.AddChild(reset);
        }
        if (Leave != null)
        {
            var leave = new Button { Text = "Leave game", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            leave.Pressed += () => Leave();
            row.AddChild(leave);
        }
        back.CallDeferred(Control.MethodName.GrabFocus);
    }

    void Changed()
    {
        Settings.Save();
        Settings.Apply(GetTree());
    }

    void Toggle(VBoxContainer col, string label, bool value, Action<bool> set)
    {
        var c = new CheckButton { Text = label, ButtonPressed = value };
        c.AddThemeColorOverride("font_color", Toon.Ink);
        c.AddThemeColorOverride("font_hover_color", Toon.Ink);
        c.AddThemeColorOverride("font_pressed_color", Toon.Ink);
        c.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
        c.AddThemeStyleboxOverride("hover", new StyleBoxEmpty());
        c.AddThemeStyleboxOverride("pressed", new StyleBoxEmpty());
        c.Toggled += v => { set(v); Changed(); };
        col.AddChild(c);
    }

    void Slider(VBoxContainer col, string label, float value, float min, float max, float step, Action<float> set, Func<float, string> fmt)
    {
        var row = new HBoxContainer();
        col.AddChild(row);
        row.AddChild(new Label { Text = label, CustomMinimumSize = new Vector2(80, 0) });
        var s = new HSlider { MinValue = min, MaxValue = max, Step = step, Value = value, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        var v = new Label { Text = fmt(value), CustomMinimumSize = new Vector2(38, 0), HorizontalAlignment = HorizontalAlignment.Right };
        s.ValueChanged += x => { set((float)x); v.Text = fmt((float)x); Changed(); };
        row.AddChild(s);
        row.AddChild(v);
    }
}
