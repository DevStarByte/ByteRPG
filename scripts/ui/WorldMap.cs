using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// The world map (M, or the quest log): every place as a sticker, the roads between them, and who is where.
/// Every peer gets every player's pose, and each level sits at its own World.Origin, so a position tells the place.
public partial class WorldMap : CanvasLayer
{
    /// Each place: level, English title (L.Place), sticker color, grid cell.
    public static readonly (string Path, string Title, Color Color, Vector2 Cell)[] Places =
    {
        ("res://scenes/levels/Snowfield.tscn", "Snowball Field", Toon.Sky, new(1, 0)),
        ("res://scenes/levels/Lane.tscn", "Cozy Lane", Toon.Pink, new(0, 1)),
        ("res://scenes/levels/Town.tscn", "Puffwell Town", Toon.Butter, new(1, 1)),
        ("res://scenes/levels/Farm.tscn", "Sunny Farm", Toon.Grass, new(2, 1)),
        ("res://scenes/levels/Meadow.tscn", "Blossom Meadow", Toon.Mint, new(1, 2)),
        ("res://scenes/levels/Forest.tscn", "Whisper Forest", Toon.Grass.Darkened(0.15f), new(2, 2)),
        ("res://scenes/levels/Cave.tscn", "Crystal Cave", Toon.Lilac, new(3, 2)),
        ("res://scenes/levels/Mine.tscn", "The Mine", Toon.Peach, new(3, 3)),
        (Finds.Beach, "Sunny Shore", new Color("#ffe2a8"), new(3, 1)),
        (Finds.Valley, "Lantern Vale", Toon.Lilac.Lightened(0.2f), new(2, 3)), // "???" until the ending opens it
    };

    /// The portals between places (indexes into Places).
    static readonly (int A, int B)[] Roads = { (0, 2), (1, 2), (2, 3), (2, 4), (4, 5), (5, 6), (6, 7), (3, 8), (5, 9) };

    static readonly Vector2 CellSize = new(150, 78);
    public Game G = null!;
    PanelContainer _panel = null!;
    readonly Label[] _who = new Label[Places.Length], _names = new Label[Places.Length];
    Control _board = null!;
    double _t;

    public bool IsOpen => _panel.Visible;
    public void Close() => _panel.Visible = false;

    public override void _Ready()
    {
        _panel = new PanelContainer { Visible = false, Theme = Ui.Cute(10) };
        Ui.Window(_panel, Ui.Paper);
        AddChild(_panel);
        StickerTab.For(_panel, L.T("Map_Title"), Ui.Mint);
        var board = _board = new Control { CustomMinimumSize = CellSize * new Vector2(4, 4) };
        _panel.AddChild(board);
        Vector2 Mid(int i) => (Places[i].Cell + new Vector2(0.5f, 0.4f)) * CellSize;
        board.Draw += () =>
        {
            foreach (var (a, b) in Roads.Where(r => Known(r.A) && Known(r.B))) board.DrawLine(Mid(a), Mid(b), Toon.Path.Darkened(0.2f), 6, true);
        };
        for (var i = 0; i < Places.Length; i++)
        {
            var name = _names[i] = new Label { Text = L.Place(Places[i].Title), HorizontalAlignment = HorizontalAlignment.Center };
            name.AddThemeStyleboxOverride("normal", Ui.Sticker(Places[i].Color, 8, 3, 6, 2));
            name.AddThemeColorOverride("font_color", Toon.Ink);
            board.AddChild(name);
            name.Position = Mid(i) - name.GetCombinedMinimumSize() / 2;
            _who[i] = new Label
            {
                HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Position = Places[i].Cell * CellSize + new Vector2(4, CellSize.Y * 0.4f + 14), Size = new Vector2(CellSize.X - 8, 30),
            };
            _who[i].AddThemeColorOverride("font_color", Toon.Pink.Darkened(0.4f));
            board.AddChild(_who[i]);
        }
    }

    public void Toggle()
    {
        _panel.Visible = !_panel.Visible;
        if (_panel.Visible) Audio.Play("page", -4);
        for (var i = 0; i < Places.Length; i++) _names[i].Text = Known(i) ? L.Place(Places[i].Title) : "???";
        _board.QueueRedraw();
        _t = 0;
        Ui.Place(_panel, Control.LayoutPreset.Center);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsActionPressed("map") && !Chat.Typing) Toggle();
    }

    /// Lantern Vale stays a secret until the ending (the story's finale_done); every other place is always known.
    bool Known(int i) => Places[i].Path != Finds.Valley || G.Story.Vars.GetValueOrDefault("finale_done") > 0;

    /// Who is in which place, refreshed twice a second while the map is open.
    public override void _Process(double delta)
    {
        if (!_panel.Visible || (_t -= delta) > 0) return;
        _t = 0.5;
        var me = Multiplayer.GetUniqueId();
        var players = G.Players.GetChildren().OfType<Player>().ToList();
        for (var i = 0; i < Places.Length; i++)
            _who[i].Text = string.Join(", ", players.Where(p => PlaceOf(p.GlobalPosition) == Places[i].Path)
                .Select(p => p.PeerId == me ? L.T("Map_You") : p.PlayerName));
    }

    /// The place a position is in ("" if none on the map). House rooms sit in the town's space, so they count as town.
    public static string PlaceOf(Vector3 pos) =>
        Places.FirstOrDefault(pl => Mathf.Abs(pos.X - World.Origin(pl.Path).X) < World.Gap / 2).Path ?? "";
}
