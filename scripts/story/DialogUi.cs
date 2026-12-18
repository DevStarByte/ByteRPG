using System;
using Godot;

namespace Bytebloom;

/// Dialogue box, talk prompt, quest tracker and ending card.
public partial class DialogUi : CanvasLayer
{
    public Action<int>? Picked;
    PanelContainer _box = null!;
    Label _name = null!, _text = null!, _prompt = null!, _tracker = null!;
    VBoxContainer _choices = null!;
    PanelContainer _ending = null!;
    Label _endTitle = null!, _endText = null!, _endCount = null!;
    bool _canPick;
    StickerTab _nameTab = null!;

    public override void _Ready()
    {
        var theme = new Theme { DefaultFontSize = 10 };
        _box = new PanelContainer { Visible = false, Theme = theme };
        _box.Theme = Ui.Cute(10);
        _box.AddThemeStyleboxOverride("panel", Ui.Panel(Ui.Paper));
        AddChild(_box);
        _nameTab = StickerTab.For(_box, "", Ui.Bubblegum);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 2);
        _box.AddChild(col);
        _name = Text(col, Toon.Pink.Darkened(0.35f), 11);
        _text = Text(col, Toon.Ink, 10);
        _text.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        _choices = new VBoxContainer();
        _choices.AddThemeConstantOverride("separation", 1);
        col.AddChild(_choices);

        _prompt = new Label { HorizontalAlignment = HorizontalAlignment.Center, Theme = theme };
        Outline(_prompt, Colors.White);
        AddChild(_prompt);
        _prompt.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
        (_prompt.OffsetTop, _prompt.OffsetBottom) = (-98, -84); // just above where the dialog box starts
        _tracker = new Label { HorizontalAlignment = HorizontalAlignment.Right, Theme = theme };
        Outline(_tracker, Toon.Butter);
        AddChild(_tracker);
        _tracker.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        (_tracker.OffsetLeft, _tracker.OffsetRight, _tracker.OffsetTop, _tracker.OffsetBottom) = (-200, -6, 50, 80); // under the clock
        _tracker.GrowHorizontal = Control.GrowDirection.Begin;

        _ending = new PanelContainer { Visible = false, Theme = theme };
        _ending.AddThemeStyleboxOverride("panel", Ui.Panel(Toon.Lilac.Lightened(0.55f)));
        _ending.Theme = Ui.Cute(10);
        AddChild(_ending);
        var ecol = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _ending.AddChild(ecol);
        _endCount = Text(ecol, Toon.Ink.Lightened(0.3f), 9);
        _endTitle = Text(ecol, Ui.Ink, 18);
        _endTitle.AddThemeFontOverride("font", Ui.Display);
        _endText = Text(ecol, Toon.Ink, 10);
        _endText.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        foreach (var l in new[] { _endCount, _endTitle, _endText }) l.HorizontalAlignment = HorizontalAlignment.Center;
        var ok = new Button { Text = L.T("Dialog_Continue"), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        ok.Pressed += () => _ending.Visible = false;
        ecol.AddChild(ok);
    }

    static StyleBoxFlat Panel(Color c, int pad)
    {
        var s = new StyleBoxFlat { BgColor = c, BorderColor = Toon.Ink };
        s.SetBorderWidthAll(2);
        s.SetCornerRadiusAll(8);
        s.SetContentMarginAll(pad);
        return s;
    }

    static Label Text(Container parent, Color c, int size)
    {
        var l = new Label();
        l.AddThemeColorOverride("font_color", c);
        l.AddThemeFontSizeOverride("font_size", size);
        parent.AddChild(l);
        return l;
    }

    static void Outline(Label l, Color c)
    {
        l.AddThemeColorOverride("font_color", c);
        l.AddThemeColorOverride("font_outline_color", Toon.Ink);
        l.AddThemeConstantOverride("outline_size", 3);
    }

    public void Show(string name, string text, string[] choices, bool canPick, string speakerName)
    {
        _canPick = canPick;
        Audio.Play("blip");
        _nameTab.Text = name;
        _name.Text = canPick ? "" : L.T("Dialog_Choosing", speakerName);
        _name.Visible = !canPick;
        _text.Text = text;
        foreach (var c in _choices.GetChildren())
        {
            _choices.RemoveChild(c);
            c.QueueFree();
        } // remove now so ResetSize below ignores them

        for (var i = 0; i < choices.Length; i++)
        {
            var idx = i;
            var b = new Button
                { Text = $"{i + 1}  {choices[i]}", Alignment = HorizontalAlignment.Left, Disabled = !canPick };
            b.AddThemeColorOverride("font_color", Toon.Ink);
            b.AddThemeColorOverride("font_hover_color", Toon.Pink.Darkened(0.4f));
            b.AddThemeColorOverride("font_disabled_color", Toon.Ink.Lightened(0.4f));
            b.Pressed += () => Picked?.Invoke(idx);
            _choices.AddChild(b);
        }

        _box.Visible = true;
        _box.Modulate = Colors.Transparent; // shown by Fit next frame, once the layout has settled
        Fit();
        Callable.From(Fit).CallDeferred();
        if (canPick) Ui.FocusFirst(_box);
    }

    /// Shrinks the box around its text and keeps its bottom edge in place. The wrapped text needs its width first:
    /// a label that was never laid out (box hidden) measures one character per line, a box taller than the screen.
    void Fit()
    {
        _text.CustomMinimumSize = new Vector2(Ui.Fit(320), 0);
        _text.Size = new Vector2(_text.CustomMinimumSize.X, 0);
        Ui.Place(_box, Control.LayoutPreset.CenterBottom, 8);
        if (_box.Size.Y < Ui.Screen.Y) _box.Modulate = Colors.White;
    }

    public new void Hide() => _box.Visible = false;
    public void SetPrompt(string text) => _prompt.Text = text;
    public void SetTracker(string text) => _tracker.Text = text;

    public void ShowEnding(string title, string text, string count)
    {
        (_endTitle.Text, _endText.Text, _endCount.Text) = (title, text, count);
        _endText.CustomMinimumSize = new Vector2(Ui.Fit(270), 0);
        _ending.Visible = true;
        Ui.Place(_ending, Control.LayoutPreset.Center);
        Ui.FocusFirst(_ending);
        Audio.Play("ending");
    }

    public override void _UnhandledInput(InputEvent e)
    {
        // number keys pick choices
        if (!_box.Visible || !_canPick || e is not InputEventKey { Pressed: true } k) return;
        var n = (int)k.PhysicalKeycode - (int)Key.Key1;
        if (n >= 0 && n < _choices.GetChildCount())
        {
            Picked?.Invoke(n);
            GetViewport().SetInputAsHandled();
        }
    }
}