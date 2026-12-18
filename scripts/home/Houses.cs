using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// How a player's house looks. Colors are indices into Toon.PlayerColors; Round = round windows.
public record HouseStyle(
    string Owner,
    int Wall,
    int Roof,
    int Door,
    bool Round,
    string Wallpaper = "",
    string Floor = "",
    int Tier = 0);

/// One walkable room of a house: the main room, or the upstairs room (tier 2).
public record Area(int Plot, Vector3 Center, float W, float D, bool Upstairs);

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

    public static Vector3 UpOrigin(int plot) => RoomOrigin(plot) + new Vector3(0, 0, 60);

    /// In either room of the house on this plot (rooms are at most 12x8).
    public static bool InHouse(int plot, Vector3 at) =>
        new[] { RoomOrigin(plot), UpOrigin(plot) }.Any(o => Mathf.Abs(at.X - o.X) < 7 && Mathf.Abs(at.Z - o.Z) < 5);

    /// Tier 0: 8x6 room. Tier 1: 12x8. Tier 2: 12x8 plus an 8x6 upstairs room. Tier 3: the upstairs grows to 12x8.
    public static (float W, float D) MainSize(int tier) => tier >= 1 ? (12f, 8f) : (RoomW, RoomD);

    public static (float W, float D) UpSize(int tier) => tier >= 3 ? (12f, 8f) : (RoomW, RoomD);

    public static readonly (string Label, Dictionary<string, int> Cost)[] Expansions =
    {
        ("House_ExpandRoom", new() { ["wood"] = 10, ["stone"] = 6 }),
        ("House_ExpandFloor", new() { ["wood"] = 15, ["stone"] = 10, ["crystal"] = 2 }),
        ("House_ExpandUp", new() { ["wood"] = 25, ["iron_ore"] = 8, ["coin"] = 3000 }),
    };

    int Tier(int plot) => Styles.TryGetValue(plot, out var s) ? s.Tier : 0;
    public Vector3 RoomEntry(int plot) => RoomOrigin(plot) + new Vector3(0, 0, MainSize(Tier(plot)).D / 2 - 1.2f);

    Vector3 StairsUp(int plot)
    {
        var (w, d) = MainSize(Tier(plot));
        return RoomOrigin(plot) + new Vector3(w / 2 - 1.3f, 0, -d / 2 + 1.3f);
    }

    Vector3 StairsDown(int plot)
    {
        var (w, d) = UpSize(Tier(plot));
        return UpOrigin(plot) + new Vector3(w / 2 - 1.3f, 0, d / 2 - 1.3f);
    }

    public IEnumerable<Area> Areas => Styles.Where(s => _rooms.ContainsKey(s.Key)).SelectMany(s =>
    {
        var (w, d) = MainSize(s.Value.Tier);
        var main = new Area(s.Key, RoomOrigin(s.Key), w, d, false);
        return s.Value.Tier >= 2
            ? new[] { main, new Area(s.Key, UpOrigin(s.Key), UpSize(s.Value.Tier).W, UpSize(s.Value.Tier).D, true) }
            : new[] { main };
    });

    public Area? AreaAt(Vector3 at) => Areas.FirstOrDefault(a =>
        Mathf.Abs(at.X - a.Center.X) < a.W / 2 + 1 && Mathf.Abs(at.Z - a.Center.Z) < a.D / 2 + 1);

    /// Stairs next to the position: (plot, true) = going up, (plot, false) = going down.
    public (int Plot, bool Up)? StairsNear(Vector3 at) => Styles
        .Where(s => s.Value.Tier >= 2 && _rooms.ContainsKey(s.Key))
        .Select(s => StairsUp(s.Key).DistanceTo(at) < DoorRange ? (s.Key, true) :
            StairsDown(s.Key).DistanceTo(at) < DoorRange ? (s.Key, false) : ((int, bool)?)null)
        .FirstOrDefault(x => x != null);

    public void Climb(int plot, bool up) =>
        G.Teleport(up ? StairsDown(plot) + new Vector3(-1.4f, 0, -0.6f) : StairsUp(plot) + new Vector3(-1.4f, 0, 0.6f));

    /// The plot whose house door (outside) or exit mat (inside) the position is next to.
    public int? DoorNear(Vector3 at) => Styles.Keys
        .Where(p => Plot(p) is { } pl && pl.DoorPos.DistanceTo(at) < DoorRange).Select(p => (int?)p).FirstOrDefault();

    public int? ExitNear(Vector3 at) => Styles.Keys
        .Where(p => _rooms.ContainsKey(p) && (RoomEntry(p) + new Vector3(0, 0, 0.6f)).DistanceTo(at) < DoorRange)
        .Select(p => (int?)p).FirstOrDefault();

    public int? InsideRoom(Vector3 at) => AreaAt(at)?.Plot;

    /// Local: walk through a door (teleports only yourself; position sync shows it to everyone).
    public void Enter(int plot) => G.Teleport(RoomEntry(plot));

    public void Leave(int plot)
    {
        if (Plot(plot) is { } p) G.Teleport(p.DoorPos + p.GlobalBasis.Z * 1.2f);
    }

    Game G => GetParent<Game>();

    public static IEnumerable<HousePlot> Plots(SceneTree tree) =>
        tree.GetNodesInGroup("house_plot").OfType<HousePlot>().Where(p => p.IsInsideTree());

    public HousePlot? Plot(int index) => Plots(GetTree()).FirstOrDefault(p => p.Index == index);

    /// Your house, or your spouse's: married partners share one home.
    public int? OwnedBy(string name) => Styles.Where(s =>
            s.Value.Owner == name || (G.Marriage.SpouseOf(name) is { } sp && s.Value.Owner == sp))
        .OrderBy(s => s.Value.Owner != name).Select(s => (int?)s.Key).FirstOrDefault();

    /// Host: at the wedding, if both had a house, the accepter's house is given up and its furniture goes back to them.
    public void MergeForWedding(string proposer, string accepter, long accepterPeer)
    {
        if (Styles.Any(s => s.Value.Owner == proposer) && Styles.FirstOrDefault(s => s.Value.Owner == accepter) is
                { Value: not null } theirs)
        {
            G.Home.ReturnFromHouse(theirs.Key, accepterPeer, null);
            Rpc(nameof(Remove), theirs.Key);
        }
    }

    /// Host: after separating, the house stays with its builder; the partner's furniture in it goes back to the partner (if online).
    public void SplitAfterSeparation(string a, string b)
    {
        foreach (var (owner, partner) in new[] { (a, b), (b, a) })
            if (Styles.FirstOrDefault(s => s.Value.Owner == owner) is { Value: not null } house
                && G.Roster.FirstOrDefault(r => r.Value.Name == partner) is { Value.Name: not null } pr)
                G.Home.ReturnFromHouse(house.Key, pr.Key, partner);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Remove(int plot)
    {
        Styles.Remove(plot);
        GD.Print($"house {plot} given up");
        if (_views.Remove(plot, out var v)) v.QueueFree();
        if (_rooms.Remove(plot, out var r)) r.QueueFree();
    }

    string MyName => G.Roster.TryGetValue(Multiplayer.GetUniqueId(), out var r) ? r.Name : "";
    public int? Mine => OwnedBy(MyName);

    /// The plot sign the local player stands at, if any.
    public HousePlot? SignNear(Vector3 at) =>
        Plots(GetTree()).FirstOrDefault(p => p.SignPos.DistanceTo(at) < HousePlot.SignRange);

    public string Prompt(HousePlot plot) =>
        !Styles.TryGetValue(plot.Index, out var s) ? (Mine == null ? L.T("House_Claim") : L.T("House_Free")) :
        plot.Index == Mine ? L.T("House_Yours") : L.T("House_Of", s.Owner);

    long Sender()
    {
        var id = Multiplayer.GetRemoteSenderId();
        return id == 0 ? 1 : id;
    }

    public void RequestClaim(int plot) => RpcId(1, nameof(Claim), plot);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Claim(int plot)
    {
        if (!Multiplayer.IsServer()) return;
        var id = Sender();
        if (!G.Roster.TryGetValue(id, out var r) || Styles.ContainsKey(plot) || OwnedBy(r.Name) != null ||
            Plot(plot) is not { } p) return;
        if (G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } pl ||
            pl.GlobalPosition.DistanceTo(p.SignPos) > HousePlot.SignRange + 1) return;
        // start in the player's own colors
        var style = new HouseStyle(r.Name, 6, r.Look.Color, r.Look.OutfitColor, false);
        Send(plot, style);
        Rpc(nameof(Announce), L.Msg("House_MovedIn", r.Name));
    }

    public void RequestPaint(HouseStyle s) => RpcId(1, nameof(Paint), s.Wall, s.Roof, s.Door, s.Round);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Paint(int wall, int roof, int door, bool round)
    {
        if (!Multiplayer.IsServer() || !G.Roster.TryGetValue(Sender(), out var r) ||
            OwnedBy(r.Name) is not { } plot) return;
        int C(int i) => Mathf.Clamp(i, 0, Toon.PlayerColors.Length - 1);
        Send(plot, Styles[plot] with { Wall = C(wall), Roof = C(roof), Door = C(door), Round = round });
    }

    void Send(int plot, HouseStyle s) => Rpc(nameof(SetStyle), plot, s.Owner, s.Wall, s.Roof, s.Door, s.Round,
        s.Wallpaper, s.Floor, s.Tier);

    public void RequestExpand() => RpcId(1, nameof(Expand));

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Expand()
    {
        var id = Sender();
        if (!Multiplayer.IsServer() || !G.Roster.TryGetValue(id, out var r) || OwnedBy(r.Name) is not { } plot) return;
        var s = Styles[plot];
        if (s.Tier >= Expansions.Length || Expansions[s.Tier].Cost.Any(c => G.Loot.Count(id, c.Key) < c.Value)) return;
        foreach (var (item, n) in Expansions[s.Tier].Cost) G.Loot.AddItem(id, item, -n);
        Send(plot, s with { Tier = s.Tier + 1 });
        Rpc(nameof(Announce), L.Msg("House_Bigger", r.Name));
    }

    /// Decorating: put up wallpaper or lay a floor from your bag; the previous one goes back to your bag.
    public void RequestRoomItem(string item) => RpcId(1, nameof(UseRoomItem), item);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void UseRoomItem(string item)
    {
        var id = Sender();
        if (!Multiplayer.IsServer() || !G.Roster.TryGetValue(id, out var r) || OwnedBy(r.Name) is not { } plot ||
            G.Loot.Count(id, item) <= 0) return;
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
    void SetStyle(int plot, string owner, int wall, int roof, int door, bool round, string wallpaper, string floor,
        int tier)
    {
        // unknown item ids (old or edited saves) fall back to the plain look
        Styles[plot] = new HouseStyle(owner, wall, roof, door, round,
            ItemDef.Get(wallpaper)?.Slot == "wallpaper" ? wallpaper : "",
            ItemDef.Get(floor)?.Slot == "floor" ? floor : "", Mathf.Clamp(tier, 0, Expansions.Length));
        Build(plot);
        GD.Print($"house {plot}: {owner}");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Announce(string text) => G.Chat.Add(text, Toon.Mint);

    /// Host: send every house to everyone (new joiner, or after loading the world).
    public void SyncAll()
    {
        foreach (var (plot, s) in Styles) Send(plot, s);
    }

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
        var (w, d) = MainSize(s.Tier);
        var room = PlayerHouse.BuildRoom(s, w, d, upstairs: false);
        room.Position = RoomOrigin(plot);
        if (s.Tier >= 2)
        {
            var (uw, ud) = UpSize(s.Tier);
            var up = PlayerHouse.BuildRoom(s, uw, ud, upstairs: true);
            up.Position = UpOrigin(plot) - RoomOrigin(plot); // child of the main room so both go away together
            room.AddChild(up);
        }

        AddChild(room);
        _rooms[plot] = room;
        var house = PlayerHouse.Build(s);
        house.Transform = p.GlobalTransform;
        AddChild(house);
        _views[plot] = house;
    }

    public List<HouseStyle> Export(out List<int> plots)
    {
        plots = Styles.Keys.ToList();
        return Styles.Values.ToList();
    }

    public void Import(IEnumerable<(int Plot, HouseStyle Style)> houses)
    {
        foreach (var (p, s) in houses) Styles[p] = s;
    }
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
        var trim = Toon.Cream;
        var stone = new Color("#c8bfd6");
        // same cozy parts as a TownHouse: stone base, trim under the eaves, ridge, chimney, arched door, framed windows
        Toon.Add(h, new BoxMesh { Size = new Vector3(4.2f, 0.35f, 3.6f) }, stone, new Vector3(0, 0.17f, -0.6f));
        Toon.Add(h, new BoxMesh { Size = new Vector3(4, 2.6f, 3.4f) }, wall, new Vector3(0, 1.3f, -0.6f));
        Toon.Add(h, new BoxMesh { Size = new Vector3(4.2f, 0.12f, 3.6f) }, trim, new Vector3(0, 2.6f, -0.6f));
        Toon.Add(h, new PrismMesh { Size = new Vector3(4.6f, 1.7f, 4) }, roof, new Vector3(0, 3.45f, -0.6f));
        Toon.Add(h, new CylinderMesh { TopRadius = 0.1f, BottomRadius = 0.1f, Height = 4.1f, RadialSegments = 8 }, roof.Darkened(0.15f),
            new Vector3(0, 4.3f, -0.6f)).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
        Toon.Add(h, new BoxMesh { Size = new Vector3(0.45f, 1.0f, 0.45f) }, stone, new Vector3(1.1f, 4.1f, -1.4f));
        Toon.Add(h, new BoxMesh { Size = new Vector3(0.6f, 0.12f, 0.6f) }, stone.Darkened(0.15f), new Vector3(1.1f, 4.65f, -1.4f));
        Toon.Add(h, new BoxMesh { Size = new Vector3(1, 1.2f, 0.1f) }, door, new Vector3(0, 0.9f, 1.16f));
        Toon.Add(h, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 0.1f, RadialSegments = 14 }, door,
            new Vector3(0, 1.5f, 1.16f)).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
        Toon.Add(h, new SphereMesh { Radius = 0.06f, Height = 0.12f, RadialSegments = 6, Rings = 3 }, Toon.Butter,
            new Vector3(0.3f, 0.85f, 1.23f), false);
        Toon.Add(h, new BoxMesh { Size = new Vector3(1.4f, 0.12f, 0.5f) }, stone, new Vector3(0, 0.06f, 1.4f));
        foreach (var x in new[] { -1.3f, 1.3f })
        {
            if (s.Round)
            {
                Toon.Add(h, new CylinderMesh { TopRadius = 0.44f, BottomRadius = 0.44f, Height = 0.08f, RadialSegments = 14 },
                    trim, new Vector3(x, 1.6f, 1.14f)).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
                Toon.Add(h, new CylinderMesh { TopRadius = 0.36f, BottomRadius = 0.36f, Height = 0.1f, RadialSegments = 12 },
                    Toon.Sky, new Vector3(x, 1.6f, 1.16f)).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
            }
            else
            {
                Toon.Add(h, new BoxMesh { Size = new Vector3(0.9f, 0.8f, 0.08f) }, trim, new Vector3(x, 1.6f, 1.14f));
                Toon.Add(h, new BoxMesh { Size = new Vector3(0.75f, 0.65f, 0.1f) }, Toon.Sky, new Vector3(x, 1.6f, 1.16f));
            }
            Toon.Add(h, new BoxMesh { Size = new Vector3(0.85f, 0.18f, 0.22f) }, roof.Darkened(0.2f), new Vector3(x, 1.08f, 1.22f));
            for (var i = -1; i <= 1; i++)
                Toon.Add(h, new SphereMesh { Radius = 0.1f, Height = 0.2f, RadialSegments = 8, Rings = 4 },
                    i == 0 ? Toon.Butter : Toon.Pink, new Vector3(x + i * 0.25f, 1.23f, 1.24f));
        }

        h.AddChild(new Label3D
        {
            Text = L.T("House_Of", s.Owner), Position = new Vector3(0, 4.6f, -0.6f),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 26, OutlineSize = 8, PixelSize = 0.01f, Modulate = Toon.Cream, OutlineModulate = Toon.Ink,
        });
        var body = new StaticBody3D { CollisionLayer = FollowCam.WorldLayer, CollisionMask = 0 };
        body.AddChild(new CollisionShape3D
            { Shape = new BoxShape3D { Size = new Vector3(4, 4, 3.4f) }, Position = new Vector3(0, 2, -0.6f) });
        h.AddChild(body);
        return h;
    }

    /// The inside: floor, back and side walls in the house's colors, a window, and a door mat to leave.
    public static Node3D BuildRoom(HouseStyle s, float w, float d, bool upstairs)
    {
        var r = new Node3D();
        float hgt = 3;
        var wall = ItemDef.Get(s.Wallpaper)?.Color ?? Toon.PlayerColors[s.Wall].Lightened(0.25f);
        var floor = ItemDef.Get(s.Floor)?.Color ?? new Color("#e8c9a0");
        Toon.Add(r, new BoxMesh { Size = new Vector3(w, 0.2f, d) }, floor, new Vector3(0, -0.1f, 0), false);
        // each wall is its own node with a camera-layer body, so FollowCam hides it when it blocks the view
        Node3D Wall(Vector3 size, Vector3 pos, Color c)
        {
            var g = new Node3D { Position = pos };
            r.AddChild(g);
            Toon.Add(g, new BoxMesh { Size = size }, c, Vector3.Zero);
            var cb = new StaticBody3D { CollisionLayer = FollowCam.CameraLayer, CollisionMask = 0 };
            cb.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
            g.AddChild(cb);
            return g;
        }

        var back = Wall(new Vector3(w, hgt, 0.2f), new Vector3(0, hgt / 2, -d / 2), wall);
        foreach (var x in new[] { -w / 2, w / 2 })
            Wall(new Vector3(0.2f, hgt, d), new Vector3(x, hgt / 2, 0), wall.Darkened(0.05f));
        // front wall: downstairs it has the door you came in by (you still leave by the mat in front of it)
        var front = Wall(new Vector3(w, hgt, 0.2f), new Vector3(0, hgt / 2, d / 2), wall);
        if (!upstairs)
        {
            front.GetChild<MeshInstance3D>(0).Visible = false; // swap the solid wall for pieces around a doorway
            float gap = 1.1f, top = 1.6f, side = w / 2 - gap / 2;
            foreach (var x in new[] { -1f, 1f })
                Toon.Add(front, new BoxMesh { Size = new Vector3(side, hgt, 0.2f) }, wall,
                    new Vector3(x * (gap / 2 + side / 2), 0, 0));
            Toon.Add(front, new BoxMesh { Size = new Vector3(gap, hgt - top, 0.2f) }, wall,
                new Vector3(0, top + (hgt - top) / 2 - hgt / 2, 0));
            Toon.Add(front, new BoxMesh { Size = new Vector3(1, 1.5f, 0.1f) }, Toon.PlayerColors[s.Door].Darkened(0.3f),
                new Vector3(0, 0.75f - hgt / 2, 0));
            Toon.Add(front, new SphereMesh { Radius = 0.06f, Height = 0.12f, RadialSegments = 6, Rings = 3 },
                Toon.Butter, new Vector3(0.3f, 0.75f - hgt / 2, -0.08f), false);
        }

        Toon.Add(back, new BoxMesh { Size = new Vector3(w, 0.25f, 0.25f) }, Toon.PlayerColors[s.Roof].Darkened(0.1f),
            new Vector3(0, hgt / 2, 0)); // trim in roof color
        if (s.Round)
            Toon.Add(back, new CylinderMesh { TopRadius = 0.6f, BottomRadius = 0.6f, Height = 0.1f, RadialSegments = 14 },
                Toon.Sky, new Vector3(0, 1.8f - hgt / 2, 0.12f)).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
        else
            Toon.Add(back, new BoxMesh { Size = new Vector3(1.4f, 1, 0.1f) }, Toon.Sky,
                new Vector3(0, 1.8f - hgt / 2, 0.12f));
        if (!upstairs)
            Toon.Add(r, new BoxMesh { Size = new Vector3(1.4f, 0.03f, 0.8f) }, Toon.PlayerColors[s.Door],
                new Vector3(0, 0.02f, d / 2 - 0.6f), false); // door mat
        if (s.Tier >= 2) // little staircase: up in the main room's back corner, down in the upstairs front corner
        {
            var at = upstairs
                ? new Vector3(w / 2 - 1.3f, 0, d / 2 - 1.3f)
                : new Vector3(w / 2 - 1.3f, 0, -d / 2 + 1.3f);
            for (var i = 0; i < 3; i++)
                Toon.Add(r, new BoxMesh { Size = new Vector3(1, 0.2f, 0.35f) },
                    new Color("#c9a27e").Darkened(i * 0.08f),
                    at + new Vector3(0, 0.1f + i * 0.2f, (upstairs ? 1 : -1) * (i * 0.3f - 0.3f)));
        }

        r.AddChild(new Label3D
        {
            Text = upstairs ? L.T("House_Upstairs", s.Owner) : L.T("House_Of", s.Owner),
            Position = new Vector3(0, hgt + 0.6f, -d / 2), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 26, OutlineSize = 8, PixelSize = 0.01f, Modulate = Toon.Cream, OutlineModulate = Toon.Ink,
        });
        var body = new StaticBody3D { CollisionLayer = FollowCam.WorldLayer, CollisionMask = 0 };

        void Box(Vector3 size, Vector3 pos) => body.AddChild(new CollisionShape3D
            { Shape = new BoxShape3D { Size = size }, Position = pos });

        Box(new Vector3(w, 0.2f, d), new Vector3(0, -0.1f, 0));
        r.AddChild(body);
        // walls on the player layer: they stop players, but the camera's spring arm passes through (they hide instead)
        var walls = new StaticBody3D { CollisionLayer = FollowCam.PlayerLayer, CollisionMask = 0 };
        foreach (var (size, pos) in new[]
                 {
                     (new Vector3(w, 4, 0.2f), new Vector3(0, 2, -d / 2)),
                     (new Vector3(0.2f, 4, d), new Vector3(-w / 2, 2, 0)),
                     (new Vector3(0.2f, 4, d), new Vector3(w / 2, 2, 0)),
                 })
            walls.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = pos });
        r.AddChild(walls);
        // invisible front edge so you leave by the mat; on the player layer so the camera's spring arm ignores it
        var edge = new StaticBody3D { CollisionLayer = FollowCam.PlayerLayer, CollisionMask = 0 };
        edge.AddChild(new CollisionShape3D
            { Shape = new BoxShape3D { Size = new Vector3(w, 4, 0.2f) }, Position = new Vector3(0, 2, d / 2 + 0.3f) });
        r.AddChild(edge);
        return r;
    }
}
