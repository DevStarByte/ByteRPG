using System;
using System.Collections.Generic;
using Godot;

namespace Bytebloom;

/// One sticker window for all the small menus: the request board, mail, the merchant, the animal pen, festival
/// booths and the quest log. Whoever opens it gives a title and a function that lists the rows; the rows are drawn
/// again whenever the bag or the story variables change. Interact closes it when you walk away from Near.
public partial class ListUi : CanvasLayer
{
    public record Row(string Text, string? Button = null, Action? Press = null, Color? Color = null);

    public Game G = null!;
    PanelContainer _panel = null!;
    VBoxContainer _rows = null!;
    StickerTab _tab = null!;
    Func<List<Row>> _list = () => new();
    public Func<bool> Near = () => true;
    public string Id = ""; // who opened it (toggle keys close their own window)

    public bool IsOpen => _panel.Visible;

    public override void _Ready()
    {
        _panel = new PanelContainer { Visible = false, Theme = Ui.Cute(9) };
        _panel.AddThemeStyleboxOverride("panel", Ui.Panel(Ui.Paper));
        AddChild(_panel);
        _tab = StickerTab.For(_panel, "", Ui.Mint);
        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true
        };
        _panel.AddChild(scroll);
        _rows = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _rows.AddThemeConstantOverride("separation", 1);
        scroll.AddChild(_rows);
        G.Loot.Changed += Refresh;
        G.Story.VarsChanged += Refresh;
    }

    public override void _ExitTree()
    {
        G.Loot.Changed -= Refresh;
        G.Story.VarsChanged -= Refresh;
    }

    public void Open(string id, string title, Color color, Func<List<Row>> list, Func<bool>? near = null)
    {
        (Id, _list, Near) = (id, list, near ?? (() => true));
        _tab.Text = title;
        _tab.AddThemeStyleboxOverride("normal", Ui.Sticker(color, 7, 3, 7, 1));
        if (!_panel.Visible) Audio.Play("page", -4);
        _panel.Visible = true;
        Refresh();
        if (id != "quests") Ui.FocusFirst(_panel); // the quest log stays open while you walk around
    }

    public void Close()
    {
        _panel.Visible = false;
        Id = "";
    }

    public void Refresh()
    {
        if (!_panel.Visible) return;
        var focus = Ui.FocusIndex(_panel);
        foreach (var c in _rows.GetChildren())
        {
            _rows.RemoveChild(c);
            c.QueueFree();
        }

        foreach (var r in _list())
        {
            var line = new HBoxContainer();
            _rows.AddChild(line);
            var l = new Label
            {
                Text = r.Text, AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(Ui.Fit(300) - 120, 0)
            };
            l.AddThemeColorOverride("font_color", r.Color ?? Ui.Ink);
            line.AddChild(l);
            if (r.Button == null) continue;
            var b = new Button { Text = r.Button, Disabled = r.Press == null };
            if (r.Press is { } press) b.Pressed += press;
            line.AddChild(b);
        }

        // grow with the content, but never past the bottom of the screen
        var scroll = _rows.GetParent<ScrollContainer>();
        scroll.CustomMinimumSize = new Vector2(Ui.Fit(300), Mathf.Min(_rows.GetCombinedMinimumSize().Y, Ui.FitHeight(24)));
        Ui.Place(_panel, Control.LayoutPreset.CenterTop);
        Ui.Refocus(_panel, focus);
    }
}
