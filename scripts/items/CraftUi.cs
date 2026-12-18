using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Recipe list for the station you're standing at. Click a recipe to make it.
public partial class CraftUi : CanvasLayer
{
    public Loot Loot = null!;
    public string? Station;
    PanelContainer _panel = null!;
    VBoxContainer _rows = null!;

    public override void _Ready()
    {
        _panel = new PanelContainer { Visible = false, Theme = Ui.Cute(10) };
        _panel.AddThemeStyleboxOverride("panel", Ui.Panel(Ui.Paper));
        AddChild(_panel);
        _tab = StickerTab.For(_panel, "", Ui.Butter);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        _panel.AddChild(scroll);
        _rows = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _rows.AddThemeConstantOverride("separation", 0);
        scroll.AddChild(_rows);
        Loot.Changed += Refresh;
    }

    public override void _ExitTree() => Loot.Changed -= Refresh;

    public void Open(string station, string title)
    {
        Station = station;
        _panel.Visible = true;
        _title = title;
        _tab.Text = title;
        Refresh();
        Ui.FocusFirst(_panel);
    }

    public void Close() { Station = null; _panel.Visible = false; }
    public bool IsOpen => _panel.Visible;
    string _title = "";
    StickerTab _tab = null!;

    void Refresh()
    {
        if (!_panel.Visible || Station == null) return;
        var focus = Ui.FocusIndex(_panel);
        foreach (var c in _rows.GetChildren()) { _rows.RemoveChild(c); c.QueueFree(); }
        var me = Multiplayer.GetUniqueId();
        var title = new Label { Text = L.T(Ui.Pad ? "Craft_PickPad" : "Craft_Pick"), HorizontalAlignment = HorizontalAlignment.Right, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        title.AddThemeColorOverride("font_color", Ui.Ink.Lightened(0.35f));
        title.AddThemeFontSizeOverride("font_size", 9);
        _rows.AddChild(title);
        var stats = Loot.GetParent<Game>().Pets.MyStats;
        if (Station == Recipe.Kitchen) // the recipe book: what I know, and who will write me the rest
        {
            var book = new Label { Text = L.T("Book_Count", Recipe.Book.Count(r => Recipe.Knows(stats, r)), Recipe.Book.Count()), AutowrapMode = TextServer.AutowrapMode.WordSmart };
            book.AddThemeColorOverride("font_color", Toon.Peach.Darkened(0.45f));
            _rows.AddChild(book);
            foreach (var r in Recipe.Book.Where(r => !Recipe.Knows(stats, r)))
            {
                var hint = new Label { Text = "   " + L.T("Book_Unknown", Story.Data.Npc(r.Teacher).Name, Recipe.BookHearts), AutowrapMode = TextServer.AutowrapMode.WordSmart };
                hint.AddThemeColorOverride("font_color", Toon.Ink.Lightened(0.45f));
                _rows.AddChild(hint);
            }
        }
        foreach (var r in Recipe.All.Where(r => (r.Station == Station || Station == Recipe.Kitchen && r.Station == "pot") && Recipe.Knows(stats, r))
                     .OrderBy(r => r.Station == "pot"))
        {
            var can = r.Needs.All(n => Loot.Have(me, n.Key) >= n.Value);
            var needs = string.Join(", ", r.Needs.Select(n => $"{ItemDef.Get(n.Key)?.Name} {Loot.Have(me, n.Key)}/{n.Value}"));
            var b = new Button { Text = $"{ItemDef.Get(r.Output)?.Name}\n   {needs}", Flat = true, Alignment = HorizontalAlignment.Left, Disabled = !can, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            b.AddThemeColorOverride("font_color", Toon.Ink);
            b.AddThemeColorOverride("font_disabled_color", Toon.Ink.Lightened(0.45f));
            var id = r.Id;
            b.Pressed += () => Loot.RequestCraft(id);
            _rows.AddChild(b);
        }
        // fixed width, grows with the recipes but never past the bottom of the screen (like ListUi)
        var scroll = _rows.GetParent<ScrollContainer>();
        scroll.CustomMinimumSize = new Vector2(Ui.Fit(Width), Mathf.Min(_rows.GetCombinedMinimumSize().Y, Ui.FitHeight(30)));
        Ui.Place(_panel, Control.LayoutPreset.CenterTop, 30);
        Ui.Refocus(_panel, focus);
    }

    const float Width = 230;
}
