using Godot;

namespace ByteRPG;

/// Shared cute theme for menus: rounded pastel buttons and fields with ink outlines.
public static class Ui
{
    static StyleBoxFlat Box(Color bg, int border = 2, int radius = 8)
    {
        var s = new StyleBoxFlat { BgColor = bg, BorderColor = Toon.Ink };
        s.SetBorderWidthAll(border);
        s.SetCornerRadiusAll(radius);
        s.SetContentMarginAll(4);
        s.ContentMarginLeft = s.ContentMarginRight = 8;
        return s;
    }

    public static Theme Cute(int fontSize = 11)
    {
        var t = new Theme { DefaultFontSize = fontSize };
        t.SetStylebox("normal", "Button", Box(Toon.Pink));
        t.SetStylebox("hover", "Button", Box(Toon.Butter));
        t.SetStylebox("pressed", "Button", Box(Toon.Peach));
        t.SetStylebox("focus", "Button", Box(Toon.Butter));
        t.SetStylebox("disabled", "Button", Box(Toon.Cream));
        foreach (var c in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" }) t.SetColor(c, "Button", Toon.Ink);
        t.SetStylebox("normal", "LineEdit", Box(Toon.Cream, 2, 6));
        t.SetStylebox("focus", "LineEdit", Box(Colors.White, 2, 6));
        t.SetColor("font_color", "LineEdit", Toon.Ink);
        t.SetColor("caret_color", "LineEdit", Toon.Ink);
        t.SetColor("font_placeholder_color", "LineEdit", Toon.Ink.Lightened(0.5f));
        t.SetColor("font_color", "Label", Toon.Ink);
        return t;
    }

    public static StyleBoxFlat Panel(Color bg) => Box(bg, 2, 12);
}
