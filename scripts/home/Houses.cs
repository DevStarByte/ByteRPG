using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ByteRPG;

/// How a player's house looks. Colors are indices into Toon.PlayerColors; Round = round windows.
public record HouseStyle(string Owner, int Wall, int Roof, int Door, bool Round, string Wallpaper = "", string Floor = "");

/// Player houses on HousePlots: claiming, painting, and building the 3D house. The host owns the data
/// (keyed by plot index, owner = character name) and saves it with the world.
public partial class Houses : Node3D
{
    public readonly Dictionary<int, HouseStyle> Styles = new(); // everyone (host is the source)
    readonly Dictionary<int, Node3D> _views = new();
    readonly Dictionary<int, Node3D> _rooms = new();
    public const float RoomW = 8, RoomD = 6, DoorRange = 1.7f;

    /// Each house's room sits far outside the level (diorama: no front wall, camera looks in from +Z).
    public static Vector3 RoomOrigin(int plot) => new(120 + plot % 4 * 16, 0, 120 + plot / 4 * 14);
    public static Vector3 RoomEntry(int plot) => RoomOrigin(plot) + new Vector3(0, 0, RoomD / 2 - 1.2f);

    /// The plot whose house door (outside) or exit mat (inside) the position is next to.
    public int? DoorNear(Vector3 at) => Styles.Keys.Where(p => Plot(p) is { } pl && pl.DoorPos.DistanceTo(at) < DoorRange).Select(p => (int?)p).FirstOrDefault();
    public int? ExitNear(Vector3 at) => Styles.Keys.Where(p => _rooms.ContainsKey(p) && (RoomEntry(p) + new Vector3(0, 0, 0.6f)).DistanceTo(at) < DoorRange).Select(p => (int?)p).FirstOrDefault();
    public int? InsideRoom(Vector3 at) => Styles.Keys.Where(p => _rooms.ContainsKey(p)
        && Mathf.Abs(at.X - RoomOrigin(p).X) < RoomW / 2 + 1 && Mathf.Abs(at.Z - RoomOrigin(p).Z) < RoomD / 2 + 1).Select(p => (int?)p).FirstOrDefault();

    /// Local: walk through a door (teleports only yourself; position sync shows it to everyone).
    public void Enter(int plot) => G.Teleport(RoomEntry(plot));
    public void Leave(int plot) { if (Plot(plot) is { } p) G.Teleport(p.DoorPos + p.GlobalBasis.Z * 1.2f); }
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
        Send(plot, style);
        Rpc(nameof(Announce), $"{r.Name} moved into Cozy Lane!");
    }

    public void RequestPaint(HouseStyle s) => RpcId(1, nameof(Paint), s.Wall, s.Roof, s.Door, s.Round);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Paint(int wall, int roof, int door, bool round)
    {
        if (!Multiplayer.IsServer() || !G.Roster.TryGetValue(Sender(), out var r) || OwnedBy(r.Name) is not { } plot) return;
        int C(int i) => Mathf.Clamp(i, 0, Toon.PlayerColors.Length - 1);
        Send(plot, Styles[plot] with { Wall = C(wall), Roof = C(roof), Door = C(door), Round = round });
    }

    void Send(int plot, HouseStyle s) => Rpc(nameof(SetStyle), plot, s.Owner, s.Wall, s.Roof, s.Door, s.Round, s.Wallpaper, s.Floor);

    /// Decorating: put up wallpaper or lay a floor from your bag; the previous one goes back to your bag.
    public void RequestRoomItem(string item) => RpcId(1, nameof(UseRoomItem), item);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void UseRoomItem(string item)
    {
        var id = Sender();
        if (!Multiplayer.IsServer() || !G.Roster.TryGetValue(id, out var r) || OwnedBy(r.Name) is not { } plot || G.Loot.Count(id, item) <= 0) return;
        if (G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p || InsideRoom(p.GlobalPosition) != plot) return;
        var s = Styles[plot];
        var slot = ItemDef.Get(item)?.Slot;
        if (slot is not ("wallpaper" or "floor")) return;
        var old = slot == "wallpaper" ? s.Wallpaper : s.Floor;
        G.Loot.AddItem(id, item, -1);
        if (old != "") G.Loot.AddItem(id, old, 1);
        Send(plot, slot == "wallpaper" ? s with { Wallpaper = item } : s with { Floor = item });
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SetStyle(int plot, string owner, int wall, int roof, int door, bool round, string wallpaper, string floor)
    {
        // unknown item ids (old or edited saves) fall back to the plain look
        Styles[plot] = new HouseStyle(owner, wall, roof, door, round,
            ItemDef.Get(wallpaper)?.Slot == "wallpaper" ? wallpaper : "", ItemDef.Get(floor)?.Slot == "floor" ? floor : "");
        Build(plot);
        GD.Print($"house {plot}: {owner}");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Announce(string text) => G.Chat.Add(text, Toon.Mint);

    /// Host: send every house to everyone (new joiner, or after loading the world).
    public void SyncAll() { foreach (var (plot, s) in Styles) Send(plot, s); }

    /// Everyone: the level changed; rebuild houses for whatever plots the new level has.
    public void Rebuild()
    {
        foreach (var v in _views.Values.Concat(_rooms.Values)) v.QueueFree();
        _views.Clear();
        _rooms.Clear();
        foreach (var plot in Styles.Keys) Build(plot);
    }

    void Build(int plot)
    {
        if (_views.Remove(plot, out var old)) old.QueueFree();
        if (_rooms.Remove(plot, out var oldRoom)) oldRoom.QueueFree();
        if (Plot(plot) is not { } p || !Styles.TryGetValue(plot, out var s)) return;
        var room = PlayerHouse.BuildRoom(s);
        room.Position = RoomOrigin(plot);
        AddChild(room);
        _rooms[plot] = room;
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

    /// The inside: floor, back and side walls in the house's colors, a window, and a door mat to leave.
    public static Node3D BuildRoom(HouseStyle s)
    {
        var r = new Node3D();
        float w = Houses.RoomW, d = Houses.RoomD, hgt = 3;
        var wall = ItemDef.Get(s.Wallpaper)?.Color ?? Toon.PlayerColors[s.Wall].Lightened(0.25f);
        var floor = ItemDef.Get(s.Floor)?.Color ?? new Color("#e8c9a0");
        Toon.Add(r, new BoxMesh { Size = new Vector3(w, 0.2f, d) }, floor, new Vector3(0, -0.1f, 0), false);
        Toon.Add(r, new BoxMesh { Size = new Vector3(w + 6, 0.1f, d + 6) }, Toon.Ink.Lightened(0.55f), new Vector3(0, -0.3f, 0), false); // soft "outside" around the room
        Toon.Add(r, new BoxMesh { Size = new Vector3(w, hgt, 0.2f) }, wall, new Vector3(0, hgt / 2, -d / 2));
        foreach (var x in new[] { -w / 2, w / 2 }) Toon.Add(r, new BoxMesh { Size = new Vector3(0.2f, hgt, d) }, wall.Darkened(0.05f), new Vector3(x, hgt / 2, 0));
        Toon.Add(r, new BoxMesh { Size = new Vector3(w, 0.25f, 0.25f) }, Toon.PlayerColors[s.Roof].Darkened(0.1f), new Vector3(0, hgt, -d / 2)); // trim in roof color
        if (s.Round) Toon.Add(r, new CylinderMesh { TopRadius = 0.6f, BottomRadius = 0.6f, Height = 0.1f, RadialSegments = 14 }, Toon.Sky, new Vector3(0, 1.8f, -d / 2 + 0.12f)).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
        else Toon.Add(r, new BoxMesh { Size = new Vector3(1.4f, 1, 0.1f) }, Toon.Sky, new Vector3(0, 1.8f, -d / 2 + 0.12f));
        Toon.Add(r, new BoxMesh { Size = new Vector3(1.4f, 0.03f, 0.8f) }, Toon.PlayerColors[s.Door], new Vector3(0, 0.02f, d / 2 - 0.6f), false); // door mat
        r.AddChild(new Label3D
        {
            Text = $"{s.Owner}'s house", Position = new Vector3(0, hgt + 0.6f, -d / 2), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 26, OutlineSize = 8, PixelSize = 0.01f, Modulate = Toon.Cream, OutlineModulate = Toon.Ink,
        });
        var body = new StaticBody3D { CollisionLayer = FollowCam.WorldLayer, CollisionMask = 0 };
        void Box(Vector3 size, Vector3 pos) => body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = pos });
        Box(new Vector3(w, 0.2f, d), new Vector3(0, -0.1f, 0));
        Box(new Vector3(w, 4, 0.2f), new Vector3(0, 2, -d / 2));
        Box(new Vector3(0.2f, 4, d), new Vector3(-w / 2, 2, 0));
        Box(new Vector3(0.2f, 4, d), new Vector3(w / 2, 2, 0));
        r.AddChild(body);
        // invisible front edge so you leave by the mat; on the player layer so the camera's spring arm ignores it
        var edge = new StaticBody3D { CollisionLayer = FollowCam.PlayerLayer, CollisionMask = 0 };
        edge.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(w, 4, 0.2f) }, Position = new Vector3(0, 2, d / 2 + 0.3f) });
        r.AddChild(edge);
        return r;
    }
}
