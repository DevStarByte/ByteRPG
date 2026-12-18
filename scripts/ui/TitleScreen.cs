using System;
using System.Collections.Generic;
using Godot;

namespace Bytebloom;

/// Title screen over the live town: bouncing logo, Play and Quit.
public partial class TitleScreen : Control
{
    public Action? Play, Quit, OpenSettings, OpenEndings;
    readonly List<Label> _letters = new();
    double _t;

    public override void _Ready()
    {
        Theme = Ui.Cute(12);
        var center = new CenterContainer();
        AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var col = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        col.AddThemeConstantOverride("separation", 6);
        center.AddChild(col);

        var logo = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        logo.AddThemeConstantOverride("separation", 0);
        col.AddChild(logo);
        var colors = new[] { Toon.Pink, Toon.Peach, Toon.Butter, Toon.Mint, Toon.Sky, Toon.Lilac, Toon.Pink };
        var i = 0;
        foreach (var ch in "Bytebloom")
        {
            // each letter sits in a fixed box so it can hop without moving its neighbours
            var w = Ui.Display.GetStringSize(ch.ToString(), HorizontalAlignment.Left, -1, 40).X;
            var holder = new Control { CustomMinimumSize = new Vector2(w + 1, 56) };
            var l = new Label { Text = ch.ToString(), HorizontalAlignment = HorizontalAlignment.Center };
            l.AddThemeFontOverride("font", Ui.Display);
            l.AddThemeFontSizeOverride("font_size", 40);
            l.AddThemeColorOverride("font_color", colors[i++ % colors.Length]);
            l.AddThemeColorOverride("font_outline_color", Toon.Ink);
            l.AddThemeConstantOverride("outline_size", 10);
            holder.AddChild(l);
            logo.AddChild(holder);
            _letters.Add(l);
        }

        var sub = new Label { Text = L.T("Title_Tagline"), HorizontalAlignment = HorizontalAlignment.Center };
        sub.AddThemeColorOverride("font_color", Colors.White);
        sub.AddThemeColorOverride("font_outline_color", Toon.Ink);
        sub.AddThemeConstantOverride("outline_size", 5);
        col.AddChild(sub);
        col.AddChild(new Control { CustomMinimumSize = new Vector2(0, 18) });

        foreach (var (text, action) in new (string, Action)[]
                 {
                     (L.T("Title_Play"), () => Play?.Invoke()), (L.T("Title_Endings"), () => OpenEndings?.Invoke()),
                     (L.T("Title_Settings"), () => OpenSettings?.Invoke()), (L.T("Title_Quit"), () => Quit?.Invoke())
                 })
        {
            var b = new Button
                { Text = text, CustomMinimumSize = new Vector2(120, 24), SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
            b.Pressed += action;
            col.AddChild(b);
            if (text == L.T("Title_Play"))
                b.CallDeferred(Control.MethodName.GrabFocus); // Enter / gamepad A starts right away
        }

        var foot = new Label
            { Text = L.T("Title_Footer") };
        foot.AddThemeFontSizeOverride("font_size", 8);
        foot.AddThemeColorOverride("font_color", Colors.White);
        foot.AddThemeColorOverride("font_outline_color", Toon.Ink);
        foot.AddThemeConstantOverride("outline_size", 4);
        AddChild(foot);
        foot.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft);
        (foot.OffsetLeft, foot.OffsetTop, foot.OffsetBottom) = (8, -16, -4);
    }

    public override void _Process(double delta)
    {
        _t += delta;
        for (var i = 0; i < _letters.Count; i++)
        {
            var hop = Mathf.Abs(Mathf.Sin((float)_t * 2.4f + i * 0.45f));
            _letters[i].Position = new Vector2(0, 6 - hop * 6);
            _letters[i].Rotation = Mathf.Sin((float)_t * 2f + i) * 0.06f;
        }
    }
}