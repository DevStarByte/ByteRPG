using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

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
        var panel = _panel = new PanelContainer(); // sized like SettingsUi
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

        // label + key, twice per row, scrolling: 20 actions don't fit on one screen
        var scroll = _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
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

        // gamepad buttons can't be moved; list them so they can be found
        var pad = new Label { Text = L.T("Controls_Pad"), AutowrapMode = TextServer.AutowrapMode.WordSmart };
        pad.AddThemeFontSizeOverride("font_size", 8);
        pad.AddThemeColorOverride("font_color", Ui.Ink.Lightened(0.35f));
        col.AddChild(pad);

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

    PanelContainer _panel = null!;
    ScrollContainer _scroll = null!;
    Vector2 _laidOutFor;

    public override void _Process(double delta)
    {
        if (Ui.Screen == _laidOutFor) return;
        _laidOutFor = Ui.Screen;
        _scroll.CustomMinimumSize = new Vector2(Ui.Fit(420), Mathf.Max(30, Mathf.Min(196, Ui.Screen.Y - 76) - 90)); // minus the camera rows and the gamepad legend
        Ui.Place(_panel, LayoutPreset.Center);
    }

    /// Esc / gamepad B goes back (before the game behind closes one of its windows).
    public override void _UnhandledInput(InputEvent e)
    {
        if (!e.IsActionPressed("ui_cancel") || !IsVisibleInTree()) return;
        GetViewport().SetInputAsHandled();
        Closed?.Invoke();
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
