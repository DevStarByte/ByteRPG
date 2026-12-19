using System;
using System.Linq;
using Godot;

namespace Bytebloom;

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
        Ui.Window(panel, Ui.Paper);
        AddChild(panel);
        StickerTab.For(panel, L.T("Settings_Title"), Ui.Bubblegum);
        var outer = new VBoxContainer();
        outer.AddThemeConstantOverride("separation", 2);
        panel.AddChild(outer);
        outer.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
        // a few things per page instead of everything at once: tabs on top, the page scrolls if the UI size is big
        var tabs = new HBoxContainer();
        tabs.AddThemeConstantOverride("separation", 4);
        outer.AddChild(tabs);
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        outer.AddChild(_scroll);
        var pages = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        pages.AddThemeConstantOverride("margin_top", 6);
        pages.AddThemeConstantOverride("margin_left", 4);
        pages.AddThemeConstantOverride("margin_right", 4);
        _scroll.AddChild(pages);
        var group = new ButtonGroup();

        VBoxContainer Page(int index, string title, Color color)
        {
            var page = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Visible = false };
            page.AddThemeConstantOverride("separation", 6);
            pages.AddChild(page);
            var tab = new Button { Text = title, ToggleMode = true, ButtonGroup = group, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            tab.AddThemeStyleboxOverride("normal", Ui.Sticker(Ui.Paper.Darkened(0.05f), 12, 2));
            tab.AddThemeStyleboxOverride("hover", Ui.Sticker(color.Lightened(0.45f), 12, 2));
            tab.AddThemeStyleboxOverride("pressed", Ui.Sticker(color, 12, 4));
            tab.AddThemeStyleboxOverride("hover_pressed", Ui.Sticker(color, 12, 4));
            tab.Toggled += on =>
            {
                page.Visible = on;
                if (on) _lastPage = index;
            };
            tabs.AddChild(tab);
            return page;
        }

        if (Photo != null || Invite != null || Farmhands != null) // in-game: map, photos and friends (also for gamepads without a share button)
        {
            var game = Page(0, L.T("Settings_TabGame"), Ui.Mint);
            if (Photo != null && Scrapbook != null && Map != null)
                foreach (var (text, act) in new[] { (L.T("Map_Title"), Map), (L.T("Action_photo"), Photo), (L.T("Scrap_Title"), Scrapbook) })
                    Act(game, text, act);
            if (Invite != null) Act(game, L.T("Settings_Invite"), Invite); // in a Steam game: the overlay's invite dialog
            if (Farmhands != null) Act(game, L.T("Farmhands_Title"), Farmhands); // host: friends' characters kept in this world
        }

        var picture = Page(1, L.T("Settings_TabPicture"), Ui.Sky);
        var switches = Flow(picture);
        Toggle(switches, L.T("Settings_Fullscreen"), Settings.Fullscreen, v => Settings.Fullscreen = v);
        Toggle(switches, L.T("Settings_VSync"), Settings.VSync, v => Settings.VSync = v);
        Toggle(switches, L.T("Settings_Shadows"), Settings.Shadows, v => Settings.Shadows = v);
        Toggle(switches, L.T("Settings_ShowFps"), Settings.ShowFps, v => Settings.ShowFps = v);
        Slider(picture, L.T("Settings_UiSize"), Settings.UiScale, Settings.MinUi, Settings.MaxUi, 0.25f, v => Settings.UiScale = v,
            v => $"{v:P0}");
        Slider(picture, L.T("Settings_RenderScale"), Settings.RenderScale, 0.5f, 1, 0.05f, v => Settings.RenderScale = v,
            v => $"{v:P0}");
        MaxFps(picture);

        var sound = Page(2, L.T("Settings_TabSound"), Ui.Butter);
        Slider(sound, L.T("Settings_Master"), Settings.MasterVolume, 0, 1, 0.05f, v => Settings.MasterVolume = v,
            v => $"{v:P0}");
        Slider(sound, L.T("Settings_Music"), Settings.MusicVolume, 0, 1, 0.05f, v => Settings.MusicVolume = v,
            v => $"{v:P0}");
        Slider(sound, L.T("Settings_Sounds"), Settings.SfxVolume, 0, 1, 0.05f, v => Settings.SfxVolume = v,
            v => $"{v:P0}");
        var soundSwitches = Flow(sound);
        Toggle(soundSwitches, L.T("Settings_MuteUnfocused"), Settings.MuteUnfocused, v => Settings.MuteUnfocused = v);
        Toggle(soundSwitches, L.T("Settings_Footsteps"), Settings.Footsteps, v => Settings.Footsteps = v);

        var comfort = Page(3, L.T("Settings_TabComfort"), Ui.Bubblegum);
        var shows = Flow(comfort);
        Toggle(shows, L.T("Settings_ShowNames"), Settings.ShowNames, v => Settings.ShowNames = v);
        Toggle(shows, L.T("Settings_ShowChat"), Settings.ShowChat, v => Settings.ShowChat = v);
        Toggle(shows, L.T("Settings_Rumble"), Settings.Rumble, v => Settings.Rumble = v);
        Toggle(shows, L.T("Settings_ToggleReel"), Settings.ToggleReel, v => Settings.ToggleReel = v);
        Language(comfort);
        Cycle(comfort, () => L.T("Settings_Colorblind", L.T("Settings_Colorblind" + Settings.Colorblind)),
            () => Settings.Colorblind = (Settings.Colorblind + 1) % 4);
        var controls = new Button { Text = L.T("Settings_Controls") };
        controls.Pressed += () => ShowControls(controls);
        comfort.AddChild(controls);

        // the page that was open last time (reopening after a language change keeps it); the Game page only in-game
        var tabButtons = tabs.GetChildren().OfType<Button>().ToList();
        var first = tabButtons.Count == 4 ? _lastPage : Mathf.Max(0, _lastPage - 1);
        tabButtons[Mathf.Clamp(first, 0, tabButtons.Count - 1)].ButtonPressed = true;

        Update(outer);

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
    Vector2 _laidOutFor;
    static int _lastPage; // 0 Game, 1 Picture, 2 Sound, 3 Comfort

    /// Up to 380 wide and as tall as the screen allows, centered; again whenever the UI size or window changes.
    public override void _Process(double delta)
    {
        if (Ui.Screen == _laidOutFor) return;
        _laidOutFor = Ui.Screen;
        _scroll.CustomMinimumSize = new Vector2(Ui.Fit(360), Mathf.Min(132, Ui.Screen.Y - 110)); // same size on every page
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

    /// The FPS limit: cycles on click.
    void MaxFps(VBoxContainer col)
    {
        string FpsText() => L.T("Settings_MaxFps", Settings.MaxFps == 0 ? L.T("Settings_Unlimited") : Settings.MaxFps);
        var fps = new Button { Text = FpsText() };
        fps.Pressed += () =>
        {
            Settings.MaxFps = FpsSteps[(Array.IndexOf(FpsSteps, Settings.MaxFps) + 1) % FpsSteps.Length];
            fps.Text = FpsText();
            Changed();
        };
        col.AddChild(fps);
    }

    /// A button that steps through a setting's choices on each click.
    void Cycle(VBoxContainer col, Func<string> text, Action next)
    {
        var b = new Button { Text = text() };
        b.Pressed += () =>
        {
            next();
            b.Text = text();
            Changed();
        };
        col.AddChild(b);
    }

    static void Act(VBoxContainer page, string text, Action act)
    {
        var b = new Button { Text = text };
        b.Pressed += act;
        page.AddChild(b);
    }

    /// Switches side by side, two to a row when there is room.
    static HFlowContainer Flow(VBoxContainer page)
    {
        var flow = new HFlowContainer();
        flow.AddThemeConstantOverride("h_separation", 12);
        flow.AddThemeConstantOverride("v_separation", 0);
        flow.ChildEnteredTree += c => ((Control)c).CustomMinimumSize = new Vector2(160, 0); // even pairs, not 3 + 1
        page.AddChild(flow);
        return flow;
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