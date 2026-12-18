using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// "Sticker book" UI: every window is a pastel vinyl sticker with an ink outline, a thicker bottom edge,
/// and a tilted title tab (the one bold element). Buttons are pills that press in when clicked.
public static class Ui
{
    // tokens
    public static readonly Color Ink = new("#4a3a5c"), Paper = new("#fbf4ff"), Bubblegum = new("#ff9ec7"),
        Butter = new("#ffe98a"), Mint = new("#a8ebc4"), Sky = new("#a9d6ff");
    public static readonly Font Display = GD.Load<FontFile>("res://assets/fonts/MochiyPopOne-Latin.ttf");
    public static readonly FontVariation Body = new()
    {
        BaseFont = GD.Load<FontFile>("res://assets/fonts/Nunito.ttf"),
        VariationOpentype = new Godot.Collections.Dictionary { { TextServerManager.GetPrimaryInterface().NameToTag("wght"), 750 } },
    };

    /// Size of the UI canvas: 480x270 at UI size 100% on a 16:9 screen, wider or taller on other screen shapes,
    /// smaller at a bigger UI size (Settings.UiScale). Windows anchor to it instead of sitting at fixed spots.
    public static Vector2 Screen => ((SceneTree)Engine.GetMainLoop()).Root.GetVisibleRect().Size;

    /// A preferred width that still fits the screen, leaving room for a window's border.
    public static float Fit(float w) => Mathf.Min(w, Screen.X - 32);

    /// The most a window's content may grow downwards from y before it has to scroll.
    public static float FitHeight(float y, float bottom = 30) => Mathf.Max(40, Screen.Y - y - bottom);

    /// Sizes a window to its content and pins it to a screen anchor; call again when its content changes.
    /// Top anchors keep margin free above the window for its title tab.
    public static void Place(Control w, Control.LayoutPreset at, int margin = 24)
    {
        w.ResetSize();
        w.SetAnchorsAndOffsetsPreset(at, Control.LayoutPresetMode.KeepSize, margin);
    }

    /// Set from the last input (Main): true after a gamepad button or stick, false after a key or a click.
    /// Menus opened with a gamepad put focus on their first button, so the d-pad and A work right away.
    public static bool Pad;

    static List<Control> Focusable(Control menu) => menu.FindChildren("*", "", true, false).OfType<Control>()
        .Where(c => c is BaseButton or Slider && c.FocusMode != Control.FocusModeEnum.None && c.IsVisibleInTree()).ToList();

    public static void FocusFirst(Control menu)
    {
        if (Pad) Focusable(menu).FirstOrDefault()?.GrabFocus();
    }

    /// Which button of a menu has focus (-1 for none). Menus rebuild their rows on every change: read this
    /// before and pass it to Refocus after, so the gamepad stays on the same row.
    public static int FocusIndex(Control menu) => Focusable(menu).IndexOf(menu.GetViewport().GuiGetFocusOwner());

    public static void Refocus(Control menu, int was)
    {
        if (was < 0) return;
        var all = Focusable(menu);
        if (all.Count > 0) all[Mathf.Min(was, all.Count - 1)].GrabFocus();
    }

    /// Body font for everything that has no theme (chat, HUD, name tags in 3D).
    public static void InstallFonts() => ThemeDB.FallbackFont = Body;

    /// See Toon.Release (#41).
    public static void Release()
    {
        ThemeDB.FallbackFont = null;
        Body.Dispose();
    }

    public static StyleBoxFlat Sticker(Color bg, int radius, int bottom = 4, int padX = 8, int padY = 4)
    {
        var s = new StyleBoxFlat { BgColor = bg, BorderColor = Ink, AntiAliasing = true };
        s.SetBorderWidthAll(2);
        s.BorderWidthBottom = bottom;
        s.SetCornerRadiusAll(radius);
        s.ContentMarginLeft = s.ContentMarginRight = padX;
        s.ContentMarginTop = s.ContentMarginBottom = padY;
        return s;
    }

    public static Theme Cute(int fontSize = 11)
    {
        var t = new Theme { DefaultFont = Body, DefaultFontSize = fontSize };
        t.SetStylebox("normal", "Button", Sticker(Bubblegum, 14));
        t.SetStylebox("hover", "Button", Sticker(Butter, 14));
        t.SetStylebox("focus", "Button", Sticker(Butter, 14));
        var pressed = Sticker(Butter.Darkened(0.08f), 14, 2);
        pressed.ContentMarginTop += 2; // text sinks with the button
        t.SetStylebox("pressed", "Button", pressed);
        t.SetStylebox("disabled", "Button", Sticker(Paper.Darkened(0.04f), 14, 2));
        foreach (var c in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color" }) t.SetColor(c, "Button", Ink);
        t.SetColor("font_disabled_color", "Button", Ink.Lightened(0.45f));
        t.SetStylebox("normal", "LineEdit", Sticker(Colors.White, 8, 2));
        t.SetStylebox("focus", "LineEdit", Sticker(Butter.Lightened(0.6f), 8, 2));
        t.SetColor("font_color", "LineEdit", Ink);
        t.SetColor("caret_color", "LineEdit", Ink);
        t.SetColor("font_placeholder_color", "LineEdit", Ink.Lightened(0.5f));
        t.SetColor("font_color", "Label", Ink);
        foreach (var c in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color" }) t.SetColor(c, "CheckButton", Ink);
        t.SetStylebox("slider", "HSlider", Sticker(Paper.Darkened(0.08f), 6, 2, 0, 2));
        t.SetStylebox("grabber_area", "HSlider", Sticker(Bubblegum, 6, 2, 0, 2));
        t.SetStylebox("grabber_area_highlight", "HSlider", Sticker(Butter, 6, 2, 0, 2));
        return t;
    }

    /// Window background: the sticker itself.
    public static StyleBoxFlat Panel(Color bg) => Sticker(bg, 14, 5, 10, 8);

    /// Paints a window with Panel and makes it pop up each time it is shown. Scale only: DialogUi uses Modulate itself.
    public static void Window(Control w, Color bg)
    {
        w.AddThemeStyleboxOverride("panel", Panel(bg));
        w.VisibilityChanged += () =>
        {
            if (!w.IsVisibleInTree()) return; // also fires when a parent (Settings, Endings) is shown
            w.PivotOffset = w.Size / 2;
            w.Scale = Vector2.One * 0.85f;
            w.CreateTween().TweenProperty(w, "scale", Vector2.One, 0.18).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        };
    }

    /// HP/XP style pill bar.
    public static void StyleBar(ProgressBar bar, Color fill)
    {
        bar.AddThemeStyleboxOverride("background", Sticker(Ink.Lightened(0.25f), 5, 2, 0, 0));
        bar.AddThemeStyleboxOverride("fill", Sticker(fill, 5, 2, 0, 0));
    }

    /// Display-font label with outline, for big titles drawn straight over the game.
    public static Label Title(string text, int size, Color color)
    {
        var l = new Label { Text = text };
        l.AddThemeFontOverride("font", Display);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        l.AddThemeColorOverride("font_outline_color", Ink);
        l.AddThemeConstantOverride("outline_size", size / 3);
        return l;
    }
}

/// The tilted title tab that sticks out of a window's top edge. It follows the window it labels
/// (windows are containers, which would stretch a child, so the tab is a sibling).
public partial class StickerTab : Label
{
    public Control Follow = null!;
    public Vector2 Offset = new(10, -12);

    public StickerTab() { }
    public StickerTab(string text, Color color)
    {
        Text = text;
        AddThemeFontOverride("font", Ui.Display);
        AddThemeFontSizeOverride("font_size", 11);
        AddThemeColorOverride("font_color", Ui.Ink);
        AddThemeStyleboxOverride("normal", Ui.Sticker(color, 7, 3, 7, 1));
        Rotation = -0.06f;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Process(double delta)
    {
        Visible = Follow.Visible && Text != "";
        Position = Follow.Position + Offset;
    }

    /// Creates a tab for window and adds it next to it.
    public static StickerTab For(Control window, string text, Color color)
    {
        var t = new StickerTab(text, color) { Follow = window };
        window.GetParent().AddChild(t);
        return t;
    }
}
