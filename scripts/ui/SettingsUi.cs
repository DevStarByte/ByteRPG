using System;
using System.Linq;
using Godot;

namespace ByteRPG;

/// Settings panel, used from the title screen and in-game (Esc). In-game it also offers "Leave game".
public partial class SettingsUi : Control
{
    public Action? Closed, Leave, LanguageChanged, Invite, Farmhands, RestartToUpdate, Photo, Scrapbook, Map;
    Label? _fps;

    public override void _Ready()
    {
        Theme = Ui.Cute(11);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop; // block clicks to the game behind
        var dim = new ColorRect { Color = Toon.Ink with { A = 0.35f } };
        AddChild(dim);
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var panel = _panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", Ui.Panel(Ui.Paper));
        AddChild(panel);
        StickerTab.For(panel, L.T("Settings_Title"), Ui.Bubblegum);
        var outer = new VBoxContainer();
        outer.AddThemeConstantOverride("separation", 2);
        panel.AddChild(outer);
        outer.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
        // everything but the bottom buttons scrolls, so the panel fits any UI size; switches and sliders flow into
        // as many columns as the width allows
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        outer.AddChild(_scroll);
        var col = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        col.AddThemeConstantOverride("separation", 2);
        _scroll.AddChild(col);

        var toggles = new HFlowContainer();
        toggles.AddThemeConstantOverride("h_separation", 12);
        toggles.AddThemeConstantOverride("v_separation", 0);
        col.AddChild(toggles);
        Toggle(toggles, L.T("Settings_Fullscreen"), Settings.Fullscreen, v => Settings.Fullscreen = v);
        Toggle(toggles, L.T("Settings_VSync"), Settings.VSync, v => Settings.VSync = v);
        Toggle(toggles, L.T("Settings_Shadows"), Settings.Shadows, v => Settings.Shadows = v);
        Toggle(toggles, L.T("Settings_ShowFps"), Settings.ShowFps, v => Settings.ShowFps = v);
        Toggle(toggles, L.T("Settings_ShowNames"), Settings.ShowNames, v => Settings.ShowNames = v);
        Toggle(toggles, L.T("Settings_ShowChat"), Settings.ShowChat, v => Settings.ShowChat = v);
        Toggle(toggles, L.T("Settings_MuteUnfocused"), Settings.MuteUnfocused, v => Settings.MuteUnfocused = v);
        Toggle(toggles, L.T("Settings_Rumble"), Settings.Rumble, v => Settings.Rumble = v);
        Toggle(toggles, L.T("Settings_ToggleReel"), Settings.ToggleReel, v => Settings.ToggleReel = v);
        var sliders = _sliders = new GridContainer { Columns = 2 };
        sliders.AddThemeConstantOverride("h_separation", 14);
        col.AddChild(sliders);
        Slider(sliders, L.T("Settings_UiSize"), Settings.UiScale, Settings.MinUi, Settings.MaxUi, 0.25f, v => Settings.UiScale = v,
            v => $"{v:P0}");
        Slider(sliders, L.T("Settings_RenderScale"), Settings.RenderScale, 0.5f, 1, 0.05f, v => Settings.RenderScale = v,
            v => $"{v:P0}");
        Slider(sliders, L.T("Settings_Master"), Settings.MasterVolume, 0, 1, 0.05f, v => Settings.MasterVolume = v,
            v => $"{v:P0}");
        Slider(sliders, L.T("Settings_Music"), Settings.MusicVolume, 0, 1, 0.05f, v => Settings.MusicVolume = v,
            v => $"{v:P0}");
        Slider(sliders, L.T("Settings_Sounds"), Settings.SfxVolume, 0, 1, 0.05f, v => Settings.SfxVolume = v,
            v => $"{v:P0}");
        Language(col);
        FpsAndControls(col);

        if (Invite != null) // in a Steam game: the overlay's invite dialog
        {
            var invite = new Button { Text = L.T("Settings_Invite") };
            invite.Pressed += () => Invite();
            col.AddChild(invite);
        }

        if (Farmhands != null) // host: friends' characters kept in this world
        {
            var farmhands = new Button { Text = L.T("Farmhands_Title") };
            farmhands.Pressed += () => Farmhands();
            col.AddChild(farmhands);
        }

        if (Photo != null && Scrapbook != null && Map != null) // in-game: also for gamepads without a share button
        {
            var shots = new HBoxContainer();
            col.AddChild(shots);
            foreach (var (text, act) in new[] { (L.T("Action_photo"), Photo), (L.T("Scrap_Title"), Scrapbook), (L.T("Map_Title"), Map) })
            {
                var b = new Button { Text = text, SizeFlagsHorizontal = SizeFlags.ExpandFill };
                b.Pressed += () => act();
                shots.AddChild(b);
            }
        }

        Update(col);

        var row = new HBoxContainer();
        outer.AddChild(row);
        var back = new Button { Text = L.T("Ui_Back"), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        back.Pressed += () => Closed?.Invoke();
        row.AddChild(back);
        if (Leave == null) // title screen only: start the shared world over
        {
            var reset = new Button { Text = L.T("Settings_ResetWorld"), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            reset.Pressed += () =>
            {
                if (reset.Text != L.T("Settings_ReallyReset"))
                {
                    reset.Text = L.T("Settings_ReallyReset");
                    return;
                }

                Save.DeleteWorld();
                reset.Text = L.T("Settings_WorldReset");
                reset.Disabled = true;
            };
            row.AddChild(reset);
        }

        if (Leave != null)
        {
            var leave = new Button { Text = L.T("Settings_LeaveGame"), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            leave.Pressed += () => Leave();
            row.AddChild(leave);
        }

        back.CallDeferred(Control.MethodName.GrabFocus);
    }

    PanelContainer _panel = null!;
    ScrollContainer _scroll = null!;
    GridContainer _sliders = null!;
    Vector2 _laidOutFor;

    /// Up to 440 wide and as tall as the screen allows, centered; again whenever the UI size or window changes.
    public override void _Process(double delta)
    {
        if (Ui.Screen == _laidOutFor) return;
        _laidOutFor = Ui.Screen;
        _sliders.Columns = Ui.Fit(420) >= 400 ? 2 : 1;
        _scroll.CustomMinimumSize = new Vector2(Ui.Fit(420), Mathf.Min(196, Ui.Screen.Y - 76));
        Ui.Place(_panel, LayoutPreset.Center);
    }

    /// Esc / gamepad B goes back (before the game behind closes one of its windows).
    public override void _UnhandledInput(InputEvent e)
    {
        if (!e.IsActionPressed("ui_cancel") || !IsVisibleInTree()) return;
        GetViewport().SetInputAsHandled();
        Closed?.Invoke();
    }

    /// The version, the update state, and a button: check now, or restart into a downloaded update.
    void Update(VBoxContainer col)
    {
        var row = new HBoxContainer();
        col.AddChild(row);
        var status = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart, VerticalAlignment = VerticalAlignment.Center };
        status.AddThemeFontSizeOverride("font_size", 8);
        var button = new Button { Visible = Updater.IsInstalled };
        row.AddChild(status);
        row.AddChild(button);

        void Show()
        {
            status.Text = L.T("Update_Version", Updater.CurrentVersion) + (Updater.Status == "" ? "" : "  " + Updater.Status);
            button.Text = L.T(Updater.ReadyVersion != null ? "Update_Restart" : "Update_Check");
        }

        button.Pressed += () =>
        {
            if (Updater.ReadyVersion != null) RestartToUpdate?.Invoke();
            else _ = Updater.CheckAsync();
        };
        Show();
        Updater.Changed += Show;
        TreeExiting += () => Updater.Changed -= Show;
    }

    static readonly int[] FpsSteps = { 0, 30, 60, 120, 144 };

    /// One row: the FPS limit (cycles on click) and the button to the controls panel.
    void FpsAndControls(VBoxContainer col)
    {
        var row = new HBoxContainer();
        col.AddChild(row);
        string FpsText() => L.T("Settings_MaxFps", Settings.MaxFps == 0 ? L.T("Settings_Unlimited") : Settings.MaxFps);
        var fps = new Button { Text = FpsText(), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        fps.Pressed += () =>
        {
            Settings.MaxFps = FpsSteps[(Array.IndexOf(FpsSteps, Settings.MaxFps) + 1) % FpsSteps.Length];
            fps.Text = FpsText();
            Changed();
        };
        row.AddChild(fps);
        var controls = new Button { Text = L.T("Settings_Controls"), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        controls.Pressed += () => ShowControls(controls);
        row.AddChild(controls);
    }

    public void ShowControls(Button? from = null)
    {
        var hidden = GetChildren().OfType<CanvasItem>().Where(c => c.Visible && c is not ColorRect).ToList(); // keep the dim
        foreach (var c in hidden) c.Visible = false;
        var ui = new ControlsUi { Host = this };
        ui.Closed = () =>
        {
            ui.QueueFree();
            foreach (var c in hidden) c.Visible = true;
            from?.GrabFocus();
        };
        AddChild(ui);
    }

    void Changed()
    {
        Settings.Save();
        Settings.Apply(GetTree());
    }

    /// System language, then every language we have. Changing it rebuilds the open menus (Main does that).
    void Language(VBoxContainer col)
    {
        var codes = new[] { "" }.Concat(L.Languages.Select(l => l.Code)).ToArray();

        string Name(string code) => code == ""
            ? L.T("Settings_LanguageSystem", L.Languages.First(l => l.Code == L.Code).Name)
            : L.Languages.First(l => l.Code == code).Name;

        var row = new HBoxContainer();
        col.AddChild(row);
        row.AddChild(new Label { Text = L.T("Settings_Language"), CustomMinimumSize = new Vector2(80, 0) });
        var b = new Button { Text = Name(Settings.Language), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        b.Pressed += () =>
        {
            Settings.Language = codes[(Array.IndexOf(codes, Settings.Language) + 1) % codes.Length];
            L.Use(Settings.Language);
            Settings.Save();
            LanguageChanged?.Invoke();
        };
        row.AddChild(b);
    }

    internal void Toggle(Container col, string label, bool value, Action<bool> set)
    {
        var c = new CheckButton { Text = label, ButtonPressed = value, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        c.AddThemeColorOverride("font_color", Toon.Ink);
        c.AddThemeColorOverride("font_hover_color", Toon.Ink);
        c.AddThemeColorOverride("font_pressed_color", Toon.Ink);
        c.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
        c.AddThemeStyleboxOverride("hover", new StyleBoxEmpty());
        c.AddThemeStyleboxOverride("pressed", new StyleBoxEmpty());
        c.Toggled += v =>
        {
            set(v);
            Changed();
        };
        col.AddChild(c);
    }

    internal void Slider(Container col, string label, float value, float min, float max, float step, Action<float> set,
        Func<float, string> fmt)
    {
        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(180, 0) };
        col.AddChild(row);
        row.AddChild(new Label { Text = label, CustomMinimumSize = new Vector2(80, 0) });
        var s = new HSlider
        {
            MinValue = min, MaxValue = max, Step = step, Value = value, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter
        };
        var v = new Label
        {
            Text = fmt(value), CustomMinimumSize = new Vector2(38, 0), HorizontalAlignment = HorizontalAlignment.Right
        };
        s.ValueChanged += x =>
        {
            set((float)x);
            v.Text = fmt((float)x);
            Changed();
        };
        row.AddChild(s);
        row.AddChild(v);
    }
}