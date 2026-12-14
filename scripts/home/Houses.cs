using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ByteRPG;

/// How a player's house looks. Colors are indices into Toon.PlayerColors; Round = round windows.
public record HouseStyle(string Owner, int Wall, int Roof, int Door, bool Round);

/// Player houses on HousePlots: claiming, painting, and building the 3D house. The host owns the data
/// (keyed by plot index, owner = character name) and saves it with the world.
public partial class Houses : Node3D
{
    public readonly Dictionary<int, HouseStyle> Styles = new(); // everyone (host is the source)
    readonly Dictionary<int, Node3D> _views = new();
    Game G => GetParent<Game>();

    public static IEnumerable<HousePlot> Plots(SceneTree tree) => tree.GetNodesInGroup("house_plot").OfType<HousePlot>().Where(p => p.IsInsideTree());
    public HousePlot? Plot(int index) => Plots(GetTree()).FirstOrDefault(p => p.Index == index);

    public int? OwnedBy(string name) => Styles.Where(s => s.Value.Owner == name).Select(s => (int?)s.Key).FirstOrDefault();
    string MyName => G.Roster.TryGetValue(Multiplayer.GetUniqueId(), out var r) ? r.Name : "";
    public int? Mine => OwnedBy(MyName);

    /// The plot sign the local player stands at, if any.
    public HousePlot? SignNear(Vector3 at) => Plots(GetTree()).FirstOrDefault(p => p.SignPos.DistanceTo(at) < HousePlot.SignRange);

    public string Prompt(HousePlot plot) =>
        !Styles.TryGetValue(plot.Index, out var s) ? (Mine == null ? "[F] Claim this plot" : "This plot is free") :
        s.Owner == MyName ? "[F] Paint your house" : $"{s.Owner}'s house";

    long Sender() { var id = Multiplayer.GetRemoteSenderId(); return id == 0 ? 1 : id; }

    public void RequestClaim(int plot) => RpcId(1, nameof(Claim), plot);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Claim(int plot)
    {
        if (!Multiplayer.IsServer()) return;
        var id = Sender();
        if (!G.Roster.TryGetValue(id, out var r) || Styles.ContainsKey(plot) || OwnedBy(r.Name) != null || Plot(plot) is not { } p) return;
        if (G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } pl || pl.GlobalPosition.DistanceTo(p.SignPos) > HousePlot.SignRange + 1) return;
        // start in the player's own colors
        var style = new HouseStyle(r.Name, 6, r.Look.Color, r.Look.OutfitColor, false);
        Rpc(nameof(SetStyle), plot, style.Owner, style.Wall, style.Roof, style.Door, style.Round);
        Rpc(nameof(Announce), $"{r.Name} moved into Cozy Lane!");
    }

    public void RequestPaint(HouseStyle s) => RpcId(1, nameof(Paint), s.Wall, s.Roof, s.Door, s.Round);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Paint(int wall, int roof, int door, bool round)
    {
        if (!Multiplayer.IsServer() || !G.Roster.TryGetValue(Sender(), out var r) || OwnedBy(r.Name) is not { } plot) return;
        int C(int i) => Mathf.Clamp(i, 0, Toon.PlayerColors.Length - 1);
        Rpc(nameof(SetStyle), plot, r.Name, C(wall), C(roof), C(door), round);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SetStyle(int plot, string owner, int wall, int roof, int door, bool round)
    {
        Styles[plot] = new HouseStyle(owner, wall, roof, door, round);
        Build(plot);
        GD.Print($"house {plot}: {owner}");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Announce(string text) => G.Chat.Add(text, Toon.Mint);

    /// Host: send every house to everyone (new joiner, or after loading the world).
    public void SyncAll() { foreach (var (plot, s) in Styles) Rpc(nameof(SetStyle), plot, s.Owner, s.Wall, s.Roof, s.Door, s.Round); }

    /// Everyone: the level changed; rebuild houses for whatever plots the new level has.
    public void Rebuild()
    {
        foreach (var v in _views.Values) v.QueueFree();
        _views.Clear();
        foreach (var plot in Styles.Keys) Build(plot);
    }

    void Build(int plot)
    {
        if (_views.Remove(plot, out var old)) old.QueueFree();
        if (Plot(plot) is not { } p || !Styles.TryGetValue(plot, out var s)) return;
        var house = PlayerHouse.Build(s);
        house.Transform = p.GlobalTransform;
        AddChild(house);
        _views[plot] = house;
    }

    public List<HouseStyle> Export(out List<int> plots) { plots = Styles.Keys.ToList(); return Styles.Values.ToList(); }
    public void Import(IEnumerable<(int Plot, HouseStyle Style)> houses) { foreach (var (p, s) in houses) Styles[p] = s; }
}

/// Builds a player's house from primitives (placeholder art like the rest of the town). Faces +Z.
public static class PlayerHouse
{
    public static Node3D Build(HouseStyle s)
    {
        var h = new Node3D();
        var wall = Toon.PlayerColors[s.Wall];
        var roof = Toon.PlayerColors[s.Roof].Darkened(0.1f);
        var door = Toon.PlayerColors[s.Door].Darkened(0.3f);
        Toon.Add(h, new BoxMesh { Size = new Vector3(4, 2.6f, 3.4f) }, wall, new Vector3(0, 1.3f, -0.6f));
        Toon.Add(h, new PrismMesh { Size = new Vector3(4.6f, 1.7f, 4) }, roof, new Vector3(0, 3.45f, -0.6f));
        Toon.Add(h, new BoxMesh { Size = new Vector3(1, 1.5f, 0.1f) }, door, new Vector3(0, 0.75f, 1.16f));
        Toon.Add(h, new SphereMesh { Radius = 0.06f, Height = 0.12f, RadialSegments = 6, Rings = 3 }, Toon.Butter, new Vector3(0.3f, 0.75f, 1.23f), false);
        foreach (var x in new[] { -1.3f, 1.3f })
        {
            if (s.Round) Toon.Add(h, new CylinderMesh { TopRadius = 0.36f, BottomRadius = 0.36f, Height = 0.1f, RadialSegments = 12 }, Toon.Sky, new Vector3(x, 1.6f, 1.16f)).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
            else Toon.Add(h, new BoxMesh { Size = new Vector3(0.75f, 0.65f, 0.1f) }, Toon.Sky, new Vector3(x, 1.6f, 1.16f));
        }
        h.AddChild(new Label3D
        {
            Text = $"{s.Owner}'s house", Position = new Vector3(0, 4.6f, -0.6f), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 26, OutlineSize = 8, PixelSize = 0.01f, Modulate = Toon.Cream, OutlineModulate = Toon.Ink,
        });
        var body = new StaticBody3D { CollisionLayer = FollowCam.WorldLayer, CollisionMask = 0 };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(4, 4, 3.4f) }, Position = new Vector3(0, 2, -0.6f) });
        h.AddChild(body);
        return h;
    }
}
