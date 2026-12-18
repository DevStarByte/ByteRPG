using System;
using Godot;

namespace Bytebloom;

/// Endings gallery: endings you've seen show their story; the rest stay a mystery.
public partial class EndingsUi : Control
{
    public Action? Closed;

    public override void _Ready()
    {
        Theme = Ui.Cute(10);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var dim = new ColorRect { Color = Ui.Ink with { A = 0.35f } };
        AddChild(dim);
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", Ui.Panel(Ui.Paper));
        AddChild(panel);
        var seen = Save.SeenEndings();
        var endings = Story.Data.Endings;
        var found = 0;
        foreach (var e in endings)
            if (seen.Contains(e.Id))
                found++;
        StickerTab.For(panel, L.T("Endings_Title", found, endings.Length), Ui.Butter);
        var outer = new VBoxContainer();
        panel.AddChild(outer);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        outer.AddChild(scroll);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(col);
        var hint = new Label { Text = found == endings.Length ? L.T("Endings_AllFound") : L.T("Endings_Hint") };
        hint.AddThemeFontSizeOverride("font_size", 8);
        hint.AddThemeColorOverride("font_color", Ui.Ink.Lightened(0.4f));
        col.AddChild(new Control { CustomMinimumSize = new Vector2(0, 2) });
        col.AddChild(hint);
        foreach (var e in endings)
        {
            var known = seen.Contains(e.Id);
            var title = new Label { Text = known ? L.Or($"Ending_{e.Id}_Title", e.Title) : "???" };
            title.AddThemeFontOverride("font", Ui.Display);
            title.AddThemeFontSizeOverride("font_size", 11);
            title.AddThemeColorOverride("font_color", known ? Ui.Ink : Ui.Ink.Lightened(0.5f));
            col.AddChild(title);
            if (!known) continue;
            var text = new Label
            {
                Text = L.Or($"Ending_{e.Id}_Text", e.Text),
                AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(Ui.Fit(330) - 14, 0),
            };
            text.AddThemeFontSizeOverride("font_size", 8);
            text.AddThemeColorOverride("font_color", Ui.Ink.Lightened(0.15f));
            col.AddChild(text);
        }

        var back = new Button { Text = L.T("Ui_Back"), SizeFlagsHorizontal = SizeFlags.ShrinkEnd };
        back.Pressed += () => Closed?.Invoke();
        outer.AddChild(back);
        back.CallDeferred(Control.MethodName.GrabFocus);
        // the list scrolls once every ending is found (or at a big UI size); the panel stays centered
        scroll.CustomMinimumSize = new Vector2(Ui.Fit(330), Mathf.Min(col.GetCombinedMinimumSize().Y, Ui.Screen.Y - 76));
        Ui.Place(panel, LayoutPreset.Center);
    }
}