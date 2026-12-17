using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ByteRPG;

/// Controls panel, opened from the settings: camera options and one key per action. Click a key, then press the
/// new one (Esc keeps the old key). Saved with the other settings.
public partial class ControlsUi : Control
{
    public Action? Closed;
    public SettingsUi Host = null!; // its toggles and sliders save and apply on change
    string? _waiting; // the action whose new key we wait for
    readonly Dictionary<string, Button> _keys = new();

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var panel = new PanelContainer { Position = new Vector2(20, 14), Size = new Vector2(440, 240) }; // same as SettingsUi
        panel.AddThemeStyleboxOverride("panel", Ui.Panel(Ui.Paper));
        AddChild(panel);
        StickerTab.For(panel, L.T("Settings_Controls"), Ui.Bubblegum);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 2);
        panel.AddChild(col);
        col.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });

        Host.Toggle(col, L.T("Settings_InvertCamera"), Settings.InvertCamera, v => Settings.InvertCamera = v);
        Host.Slider(col, L.T("Settings_CameraSpeed"), Settings.CameraSpeed, 0.25f, 3, 0.05f, v => Settings.CameraSpeed = v,
            v => $"{v:0.00}x");
        Host.Slider(col, L.T("Settings_CameraDistance"), Settings.CameraDistance, Settings.MinDistance, Settings.MaxDistance,
            0.5f, v => Settings.CameraDistance = v, v => $"{v:0.0}");

        // label + key, twice per row, scrolling: 18 actions don't fit the 270px UI otherwise
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        col.AddChild(scroll);
        var grid = new GridContainer { Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 4);
        grid.AddThemeConstantOverride("v_separation", 1);
        scroll.AddChild(grid);
        foreach (var a in Inputs.Rebindable)
        {
            grid.AddChild(new Label { Text = L.T("Action_" + a), SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true });
            var b = new Button { CustomMinimumSize = new Vector2(46, 0) };
            b.Pressed += () =>
            {
                _waiting = a;
                Refresh();
            };
            grid.AddChild(b);
            _keys[a] = b;
        }

        Refresh();

        var row = new HBoxContainer();
        col.AddChild(row);
        var back = new Button { Text = L.T("Ui_Back"), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        back.Pressed += () => Closed?.Invoke();
        row.AddChild(back);
        var reset = new Button { Text = L.T("Controls_Reset"), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        reset.Pressed += () =>
        {
            _waiting = null;
            Inputs.ResetKeys();
            Settings.Save();
            Refresh();
        };
        row.AddChild(reset);
        back.CallDeferred(Control.MethodName.GrabFocus);
    }

    void Refresh()
    {
        foreach (var (a, b) in _keys)
            b.Text = a == _waiting ? L.T("Controls_Press") : Inputs.Name(Inputs.KeyOf(a));
    }

    public override void _Input(InputEvent e)
    {
        if (_waiting == null || e is not InputEventKey { Pressed: true, Echo: false } k) return;
        GetViewport().SetInputAsHandled(); // the key is the new binding, not a game or menu input
        if (k.PhysicalKeycode != Key.Escape)
        {
            Inputs.Bind(_waiting, k.PhysicalKeycode);
            Settings.Save();
        }

        _waiting = null;
        Refresh();
    }
}
