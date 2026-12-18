using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Villagers drop by players' houses. On about half the mornings (not festival days) the host picks a villager with
/// at least 2 hearts to spend the afternoon (14:00 to 17:00) in someone's house in Cozy Lane instead of out in town
/// (story vars visit_plot and visit_npc, so every computer knows). They stand in the main room and say what they
/// think of how it's decorated when someone comes near. The next morning the owner gets a thank-you letter, with a
/// present for a well-furnished home.
public partial class Visits : Node
{
    public const double From = 14, To = 17;
    public const int MinHearts = 2, Furnished = 6;
    const float Near = 3;
    readonly RandomNumberGenerator _rng = new();
    Node3D? _view;
    string _viewKey = "", _said = "", _told = "";
    double _t;
    Game G => GetParent<Game>();

    public override void _Ready()
    {
        if (Multiplayer.IsServer()) G.Sky.DayStarted += _ => Morning();
    }

    /// Today's visit: which house and who, or null.
    public (int Plot, NpcDef Npc)? Today =>
        G.Story.Vars.GetValueOrDefault("visit_plot") is var p and > 0 && G.Story.Vars.GetValueOrDefault("visit_npc") is var n and > 0 &&
        n <= Story.Data.Npcs.Length && G.Houses.Styles.ContainsKey(p - 1)
            ? (p - 1, Story.Data.Npcs[n - 1])
            : null;

    bool Now => G.Sky.Time * 24 is >= From and < To;

    /// The villager is at someone's house right now (NpcSpot hides them in town).
    public bool Away(string npc) => Now && Today is { } v && v.Npc.Id == npc;

    /// Host, each morning: thank yesterday's host, then maybe pick today's visit.
    void Morning()
    {
        if (Today is { } was) ThankYou(was.Plot, was.Npc);
        G.Story.Vars.Remove("visit_plot");
        G.Story.Vars.Remove("visit_npc");
        var plots = G.Houses.Styles.Keys.OrderBy(k => k).ToList();
        var npcs = Story.Data.Npcs.Select((n, i) => (n, i)).Where(x => x.n.Home != null && Story.Here(G.Story.Vars, x.n) &&
            Villagers.Hearts(G.Story.Vars, x.n.Id) >= MinHearts).ToList();
        if (plots.Count > 0 && npcs.Count > 0 && !Festivals.Today(G.Sky.DayCount) && (_rng.Randf() < 0.5f || Always))
        {
            var plot = plots[_rng.RandiRange(0, plots.Count - 1)];
            var (npc, i) = npcs[_rng.RandiRange(0, npcs.Count - 1)];
            G.Story.Vars["visit_plot"] = plot + 1;
            G.Story.Vars["visit_npc"] = i + 1;
            GD.Print($"visit: {npc.Id} to house {plot} ({G.Houses.Styles[plot].Owner})");
        }

        G.Story.PushVars();
    }

    /// Tests: every morning gets a visit.
    public static bool Always;

    void ThankYou(int plot, NpcDef npc)
    {
        var owner = G.Houses.Styles[plot].Owner;
        var n = G.Home.HouseItems(plot).Count();
        var gift = n >= Furnished ? npc.Likes?.FirstOrDefault(i => ItemDef.Get(i) is { Value: > 0 }) ?? "" : "";
        G.Mail.Send(owner, n >= Furnished ? "visit" : "visit_bare", npc.Id, gift, 1);
        GD.Print($"visit thanks: {npc.Id} to {owner}, {n} pieces");
    }

    /// What the villager says about the house (from what this computer sees in it).
    public string Comment(int plot, NpcDef npc)
    {
        var items = G.Home.HouseItems(plot).ToList();
        var style = G.Houses.Styles[plot];
        var fave = items.FirstOrDefault(i => npc.Loves?.Contains(i) == true || npc.Likes?.Contains(i) == true);
        if (items.Count < 3) return L.T("Visit_Bare");
        if (fave != null) return L.T("Visit_Fave", ItemDef.Get(fave)?.Name);
        if (style.Wallpaper == "" && style.Floor == "") return L.T("Visit_Plain");
        if (items.Count >= 15) return L.T("Visit_Packed");
        if (items.Any(i => i.StartsWith("bed_")) && items.Distinct().Count() >= Furnished) return L.T("Visit_Cozy");
        return L.T($"Visit_Nice_{(G.Sky.DayCount + plot) % 3}");
    }

    /// Everyone: show the visitor in the room while it's on, and have them speak up when someone's near.
    public override void _Process(double delta)
    {
        if ((_t += delta) < 0.25) return;
        _t = 0;
        var v = Today;
        var day = G.Sky.DayCount;
        // the owner hears about it wherever they are
        if (v is { } t && Now && G.Houses.Mine == t.Plot && _told != $"{day}")
        {
            _told = $"{day}";
            G.Chat.Add(L.T("Visit_Arrived", t.Npc.Name), Toon.Mint.Darkened(0.15f));
        }

        var want = v is { } w && Now && G.Houses.Areas.Any(a => a.Plot == w.Plot && !a.Upstairs) ? $"{day}|{w.Plot}|{w.Npc.Id}" : "";
        if (want != _viewKey)
        {
            _view?.QueueFree();
            _view = null;
            _viewKey = want;
            if (want != "") G.AddChild(_view = Build(v!.Value.Plot, v.Value.Npc));
        }

        if (_view == null || _said == _viewKey || G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString()) is not { } me ||
            me.GlobalPosition.DistanceTo(_view.GlobalPosition) > Near) return;
        _said = _viewKey;
        var line = Comment(v!.Value.Plot, v.Value.Npc);
        Villagers.Bubble(_view, line);
        G.Chat.Add(L.T("Visit_Says", v.Value.Npc.Name, line), Toon.Mint.Darkened(0.2f));
        Audio.PlayAt(_view.GlobalPosition, "blip");
        _view.GetChildren().OfType<Chibi>().FirstOrDefault()?.Hop();
        GD.Print($"visit comment: {line}");
    }

    static Node3D Build(int plot, NpcDef npc)
    {
        var n = new Node3D { Position = Houses.RoomOrigin(plot) + new Vector3(-1.6f, 0, 0.4f), Rotation = new Vector3(0, Mathf.Pi, 0) }; // facing the door
        n.AddChild(new Chibi(Look.Unpack(npc.Look)));
        n.AddChild(new Label3D
        {
            Text = npc.Name, Position = Vector3.Up * 1.75f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 28, OutlineSize = 8,
            PixelSize = 0.01f, Modulate = Toon.Butter, OutlineModulate = Toon.Ink, NoDepthTest = true,
        });
        return n;
    }
}
