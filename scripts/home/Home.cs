using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ByteRPG;

/// Furniture placed in the HomePlot. The host keeps the list; anyone can place from their bag or pick a piece back up.
public partial class Home : Node3D
{
    public const float PickRange = 1.6f;
    record Piece(int Id, string Item, Vector3 Pos, float Rot, string Level, string Placer = ""); // Level: shows only there; Placer: gets it back on separation
    readonly Dictionary<int, Piece> _pieces = new();  // host
    readonly Dictionary<int, Node3D> _views = new();  // everyone
    int _next;
    Game G => GetParent<Game>();

    HomePlot? PlotAt(Vector3 at) => GetTree().GetNodesInGroup("home_plot").OfType<HomePlot>().FirstOrDefault(p => p.IsInsideTree() && p.Contains(at));

    /// Host: called from Loot.Use for furniture items. Returns false if the player isn't inside the home.
    public bool Place(long id, string item)
    {
        var p = G.Players.GetNodeOrNull<Player>(id.ToString());
        if (p == null || PlotAt(p.GlobalPosition) is not { } plot) return false;
        var piece = new Piece(_next++, item, p.GlobalPosition with { Y = 0 } - p.Chibi.GlobalBasis.Z * 0.9f, p.Chibi.Rotation.Y, G.LevelOf(id), p.PlayerName);
        if (!plot.Contains(piece.Pos)) piece = piece with { Pos = p.GlobalPosition with { Y = 0 } };
        _pieces[piece.Id] = piece;
        Rpc(nameof(Placed), piece.Id, piece.Item, piece.Pos, piece.Rot, piece.Level);
        GD.Print($"placed {item}");
        return true;
    }

    /// Decorating mode: place an item from your bag at an exact spot in your own room.
    public void RequestPlaceAt(string item, Vector3 pos, float rot) => RpcId(1, nameof(PlaceAt), item, pos, rot);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void PlaceAt(string item, Vector3 pos, float rot)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        if (ItemDef.Get(item)?.Slot != "furniture" || G.Loot.Count(id, item) <= 0 || !MayDecorate(id, pos)) return;
        G.Loot.AddItem(id, item, -1);
        var piece = new Piece(_next++, item, pos with { Y = 0 }, Mathf.Snapped(rot, Mathf.Pi / 2), G.LevelOf(id), G.Roster[id].Name);
        _pieces[piece.Id] = piece;
        Rpc(nameof(Placed), piece.Id, piece.Item, piece.Pos, piece.Rot, piece.Level);
        GD.Print($"decorated {item} at {pos.Snapped(Vector3.One * 0.1f)}");
    }

    /// Host: the player is in their own room and pos is inside it.
    bool MayDecorate(long id, Vector3 pos) =>
        G.Roster.TryGetValue(id, out var r) && G.Houses.OwnedBy(r.Name) is { } plot && G.Houses.InsideRoom(pos) == plot
        && G.Players.GetNodeOrNull<Player>(id.ToString()) is { } p && G.Houses.InsideRoom(p.GlobalPosition) == plot;

    public int? NearestPiece(Vector3 at) => _views.Where(v => v.Value.GlobalPosition.DistanceTo(at) < PickRange)
        .OrderBy(v => v.Value.GlobalPosition.DistanceTo(at)).Select(v => (int?)v.Key).FirstOrDefault();
    public string NameOf(int id) => _views.TryGetValue(id, out var v) ? ItemDef.Get((string)v.GetMeta("item"))?.Name ?? "" : "";

    public void RequestPickUp(int piece) => RpcId(1, nameof(PickUp), piece);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void PickUp(int pieceId)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        if (!_pieces.TryGetValue(pieceId, out var piece) || G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p) return;
        // room furniture belongs to the house owner (who can grab it from anywhere in the room); elsewhere you must stand close
        if (G.Houses.InsideRoom(piece.Pos) != null ? !MayDecorate(id, piece.Pos) : p.GlobalPosition.DistanceTo(piece.Pos) > PickRange + 0.5f) return;
        _pieces.Remove(pieceId);
        Rpc(nameof(Removed), pieceId);
        G.Loot.AddItem(id, piece.Item, 1);
    }

    /// Saved positions are inside the level (as if it sat at the origin), so they survive levels moving around.
    public List<FurnitureSave> Export() => _pieces.Values.Select(p => (p, at: p.Pos - World.Origin(p.Level)))
        .Select(x => new FurnitureSave(x.p.Item, x.at.X, x.at.Y, x.at.Z, x.p.Rot, x.p.Level, x.p.Placer)).ToList();

    /// Host: furniture from the world save (sent to everyone by SyncAll).
    public void Import(List<FurnitureSave> list)
    {
        foreach (var f in list.Where(f => ItemDef.Get(f.Item)?.Slot == "furniture"))
        {
            var level = f.Level ?? "res://scenes/levels/Town.tscn";
            var p = new Piece(_next++, f.Item, new Vector3(f.X, f.Y, f.Z) + World.Origin(level), f.Rot, level, f.Placer ?? "");
            _pieces[p.Id] = p;
        }
    }

    /// Host: move every piece inside a house's rooms into someone's bag (only pieces placed by `placer`, or all if null).
    public void ReturnFromHouse(int plot, long toPeer, string? placer)
    {
        foreach (var piece in _pieces.Values.Where(x => G.Houses.InsideRoom(x.Pos) == plot && (placer == null || x.Placer == placer)).ToList())
        {
            _pieces.Remove(piece.Id);
            Rpc(nameof(Removed), piece.Id);
            G.Loot.AddItem(toPeer, piece.Item, 1);
        }
    }

    /// Host: (re)send all furniture, e.g. to a new joiner or after returning to the level with the home.
    public void SyncAll() { foreach (var x in _pieces.Values) Rpc(nameof(Placed), x.Id, x.Item, x.Pos, x.Rot, x.Level); }

    /// Host: (re)send the furniture of the level a player just arrived in.
    public void SyncTo(long id)
    {
        foreach (var x in _pieces.Values.Where(x => x.Level == G.LevelOf(id))) RpcId(id, nameof(Placed), x.Id, x.Item, x.Pos, x.Rot, x.Level);
    }

    /// Host: a placed bed near the position (its view may only exist on the sleeper's screen).
    public bool BedNear(Vector3 at) => _pieces.Values.Any(x => x.Item.StartsWith("bed_") && (x.Pos with { Y = at.Y }).DistanceTo(at) < Beds.Range);

    /// Everyone: the level changed, so the old views are gone with it.
    public void ClearViews() { foreach (var v in _views.Values) v.QueueFree(); _views.Clear(); }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Placed(int id, string item, Vector3 pos, float rot, string level)
    {
        if (_views.ContainsKey(id) || level != G.World.Current) return;
        var v = Build(item);
        v.Position = pos;
        v.Rotation = new Vector3(0, rot, 0);
        v.SetMeta("item", item);
        if (item.StartsWith("bed_")) v.AddToGroup("bed");
        AddChild(v);
        _views[id] = v;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Removed(int id) { if (_views.Remove(id, out var v)) v.QueueFree(); }

    /// Furniture models from primitives (placeholder art, like the chibis).
    public static Node3D Build(string item)
    {
        var n = new Node3D();
        var wood = new Color("#c9a27e");
        switch (item)
        {
            case "lamp":
                Toon.Add(n, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.12f, Height = 1.1f, RadialSegments = 12 }, wood, Vector3.Up * 0.55f);
                Toon.Add(n, new SphereMesh { Radius = 0.2f, Height = 0.4f, RadialSegments = 16, Rings = 8 }, Toon.Butter, Vector3.Up * 1.2f);
                break;
            case "rug":
                Toon.Add(n, new CylinderMesh { TopRadius = 0.9f, BottomRadius = 0.9f, Height = 0.03f, RadialSegments = 28 }, Toon.Pink, Vector3.Up * 0.07f, false);
                Toon.Add(n, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 0.035f, RadialSegments = 28 }, Toon.Cream, Vector3.Up * 0.08f, false);
                break;
            case "planter":
                Toon.Add(n, new BoxMesh { Size = new Vector3(0.3f, 0.35f, 0.5f) }, Toon.Ink.Lightened(0.3f), Vector3.Up * 0.18f);
                foreach (var (x, z) in new[] { (0f, -0.1f), (0.08f, 0.1f), (-0.08f, 0.05f) })
                    Toon.Add(n, new SphereMesh { Radius = 0.12f, Height = 0.24f, RadialSegments = 12, Rings = 6 }, Toon.Grass.Darkened(0.2f), new Vector3(x, 0.45f, z));
                Toon.Add(n, new SphereMesh { Radius = 0.06f, Height = 0.12f, RadialSegments = 12, Rings = 6 }, Toon.Pink, new Vector3(0, 0.6f, 0));
                break;
            case var b when b.StartsWith("bed_"):
                Toon.Add(n, new BoxMesh { Size = new Vector3(1.3f, 0.35f, 2.1f) }, wood, Vector3.Up * 0.25f);
                Toon.Add(n, new BoxMesh { Size = new Vector3(1.2f, 0.18f, 1.5f) }, ItemDef.Get(item)!.Color, new Vector3(0, 0.5f, 0.25f));
                Toon.Add(n, new BoxMesh { Size = new Vector3(0.8f, 0.16f, 0.4f) }, Colors.White, new Vector3(0, 0.5f, -0.75f));
                Toon.Add(n, new BoxMesh { Size = new Vector3(1.3f, 0.8f, 0.12f) }, wood.Darkened(0.15f), new Vector3(0, 0.6f, -1.05f));
                break;
            case var c when c.StartsWith("chair_"):
                Toon.Add(n, new BoxMesh { Size = new Vector3(0.55f, 0.1f, 0.55f) }, ItemDef.Get(item)!.Color, Vector3.Up * 0.45f);
                Toon.Add(n, new BoxMesh { Size = new Vector3(0.55f, 0.55f, 0.08f) }, ItemDef.Get(item)!.Color, new Vector3(0, 0.75f, -0.24f));
                foreach (var (x, z) in new[] { (-0.22f, -0.22f), (0.22f, -0.22f), (-0.22f, 0.22f), (0.22f, 0.22f) })
                    Toon.Add(n, new BoxMesh { Size = new Vector3(0.06f, 0.42f, 0.06f) }, wood, new Vector3(x, 0.21f, z));
                break;
            case var cu when cu.StartsWith("cushion_"):
                Toon.Add(n, new SphereMesh { Radius = 0.35f, Height = 0.3f, RadialSegments = 20, Rings = 8 }, ItemDef.Get(item)!.Color, Vector3.Up * 0.15f);
                break;
            case "shelf":
                Toon.Add(n, new BoxMesh { Size = new Vector3(1.2f, 1.6f, 0.4f) }, wood, Vector3.Up * 0.8f);
                foreach (var y in new[] { 0.45f, 0.95f, 1.4f }) Toon.Add(n, new BoxMesh { Size = new Vector3(1.1f, 0.05f, 0.42f) }, wood.Darkened(0.2f), Vector3.Up * y, false);
                Toon.Add(n, new BoxMesh { Size = new Vector3(0.15f, 0.3f, 0.25f) }, Toon.Pink, new Vector3(-0.3f, 0.62f, 0.05f), false);
                Toon.Add(n, new BoxMesh { Size = new Vector3(0.15f, 0.25f, 0.25f) }, Toon.Sky, new Vector3(-0.12f, 0.6f, 0.05f), false);
                break;
            case "stool":
                Toon.Add(n, new CylinderMesh { TopRadius = 0.25f, BottomRadius = 0.22f, Height = 0.45f, RadialSegments = 16 }, wood, Vector3.Up * 0.22f);
                break;
            case "crystal_lamp":
                Toon.Add(n, new CylinderMesh { TopRadius = 0.18f, BottomRadius = 0.25f, Height = 0.3f, RadialSegments = 16 }, new Color("#b8b0c8"), Vector3.Up * 0.15f);
                Toon.Add(n, new PrismMesh { Size = new Vector3(0.3f, 0.6f, 0.3f) }, Toon.Lilac, Vector3.Up * 0.6f);
                break;
            case "fruit_basket":
                Toon.Add(n, new CylinderMesh { TopRadius = 0.35f, BottomRadius = 0.25f, Height = 0.25f, RadialSegments = 20 }, wood, Vector3.Up * 0.12f);
                foreach (var (x, z) in new[] { (-0.12f, 0f), (0.12f, 0.05f), (0f, -0.12f) })
                    Toon.Add(n, new SphereMesh { Radius = 0.11f, Height = 0.22f, RadialSegments = 16, Rings = 8 }, new Color("#ff8a8a"), new Vector3(x, 0.3f, z));
                break;
            case "flower_pot":
                Toon.Add(n, new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.15f, Height = 0.3f, RadialSegments = 16 }, new Color("#e0a07a"), Vector3.Up * 0.15f);
                Toon.Add(n, new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.02f, Height = 0.4f, RadialSegments = 8 }, Toon.Grass.Darkened(0.2f), Vector3.Up * 0.5f, false);
                Toon.Add(n, new SphereMesh { Radius = 0.12f, Height = 0.2f, RadialSegments = 16, Rings = 8 }, Toon.Pink, Vector3.Up * 0.75f);
                break;
            case "picture":
                Toon.Add(n, new BoxMesh { Size = new Vector3(0.8f, 0.6f, 0.06f) }, wood, Vector3.Up * 0.9f);
                Toon.Add(n, new BoxMesh { Size = new Vector3(0.65f, 0.45f, 0.07f) }, Toon.Sky, Vector3.Up * 0.9f, false);
                Toon.Add(n, new SphereMesh { Radius = 0.09f, Height = 0.12f, RadialSegments = 12, Rings = 6 }, Toon.Butter, new Vector3(0.15f, 1f, 0.04f), false);
                Toon.Add(n, new BoxMesh { Size = new Vector3(0.05f, 0.9f, 0.05f) }, wood.Darkened(0.2f), new Vector3(0, 0.45f, -0.15f)).Rotation = new Vector3(0.3f, 0, 0);
                break;
            case "wool_blanket":
                Toon.Add(n, new BoxMesh { Size = new Vector3(1.2f, 0.08f, 0.9f) }, Toon.Cream, Vector3.Up * 0.05f, false);
                Toon.Add(n, new BoxMesh { Size = new Vector3(1.2f, 0.09f, 0.18f) }, Toon.Pink.Lightened(0.2f), new Vector3(0, 0.06f, 0.2f), false);
                break;
            case "egg_basket":
                Toon.Add(n, new CylinderMesh { TopRadius = 0.32f, BottomRadius = 0.24f, Height = 0.25f, RadialSegments = 20 }, wood, Vector3.Up * 0.12f);
                foreach (var (x, z, c) in new[] { (-0.1f, 0f, Toon.Mint), (0.12f, 0.05f, Toon.Pink), (0f, -0.12f, Toon.Butter) })
                    Toon.Add(n, new SphereMesh { Radius = 0.09f, Height = 0.24f, RadialSegments = 16, Rings = 8 }, c, new Vector3(x, 0.32f, z));
                break;
            case "fish_trophy" or "blue_ribbon":
                var gold = item == "fish_trophy" ? Toon.Butter : Toon.Sky;
                Toon.Add(n, new BoxMesh { Size = new Vector3(0.4f, 0.15f, 0.3f) }, wood.Darkened(0.2f), Vector3.Up * 0.08f);
                Toon.Add(n, new CylinderMesh { TopRadius = 0.18f, BottomRadius = 0.06f, Height = 0.35f, RadialSegments = 16 }, gold, Vector3.Up * 0.33f);
                Toon.Add(n, new SphereMesh { Radius = 0.12f, Height = 0.24f, RadialSegments = 16, Rings = 8 }, gold.Lightened(0.2f), Vector3.Up * 0.6f);
                break;
            case "star_lantern":
                Toon.Add(n, new CylinderMesh { TopRadius = 0.03f, BottomRadius = 0.1f, Height = 1.2f, RadialSegments = 12 }, wood, Vector3.Up * 0.6f);
                Toon.Add(n, new PrismMesh { Size = new Vector3(0.4f, 0.4f, 0.12f) }, Toon.Butter.Lightened(0.2f), Vector3.Up * 1.35f);
                break;
            case "teapot":
                Toon.Add(n, new SphereMesh { Radius = 0.22f, Height = 0.36f, RadialSegments = 20, Rings = 10 }, Toon.Mint.Lightened(0.1f), Vector3.Up * 0.2f);
                Toon.Add(n, new CylinderMesh { TopRadius = 0.03f, BottomRadius = 0.05f, Height = 0.25f, RadialSegments = 12 }, Toon.Mint, new Vector3(0.25f, 0.25f, 0)).Rotation = new Vector3(0, 0, -0.8f);
                Toon.Add(n, new SphereMesh { Radius = 0.05f, Height = 0.1f, RadialSegments = 12, Rings = 6 }, Toon.Pink, Vector3.Up * 0.4f);
                break;
            case "music_box":
                Toon.Add(n, new BoxMesh { Size = new Vector3(0.5f, 0.3f, 0.35f) }, Toon.Pink, Vector3.Up * 0.15f);
                Toon.Add(n, new BoxMesh { Size = new Vector3(0.52f, 0.06f, 0.37f) }, Toon.Butter, Vector3.Up * 0.32f);
                Toon.Add(n, new SphereMesh { Radius = 0.07f, Height = 0.14f, RadialSegments = 12, Rings = 6 }, Toon.Cream, Vector3.Up * 0.42f);
                break;
            case "globe":
                Toon.Add(n, new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.18f, Height = 0.2f, RadialSegments = 16 }, wood, Vector3.Up * 0.1f);
                Toon.Add(n, new SphereMesh { Radius = 0.25f, Height = 0.5f, RadialSegments = 20, Rings = 12 }, Toon.Sky, Vector3.Up * 0.45f);
                Toon.Add(n, new SphereMesh { Radius = 0.12f, Height = 0.15f, RadialSegments = 12, Rings = 6 }, Toon.Mint, new Vector3(0.12f, 0.52f, 0.12f), false);
                break;
            case "slime_plush":
                Toon.Add(n, new SphereMesh { Radius = 0.3f, Height = 0.4f, RadialSegments = 20, Rings = 10 }, Toon.Mint, Vector3.Up * 0.2f);
                foreach (var x in new[] { -0.1f, 0.1f })
                    Toon.Add(n, new SphereMesh { Radius = 0.035f, Height = 0.07f, RadialSegments = 12, Rings = 6 }, Toon.Ink, new Vector3(x, 0.26f, 0.27f), false);
                break;
            default: // table
                Toon.Add(n, new BoxMesh { Size = new Vector3(1.1f, 0.08f, 0.7f) }, wood, Vector3.Up * 0.6f);
                foreach (var (x, z) in new[] { (-0.45f, -0.25f), (0.45f, -0.25f), (-0.45f, 0.25f), (0.45f, 0.25f) })
                    Toon.Add(n, new BoxMesh { Size = new Vector3(0.07f, 0.56f, 0.07f) }, wood.Darkened(0.2f), new Vector3(x, 0.28f, z));
                break;
        }
        return n;
    }

    /// Debug: place everything furniture-like in the host's bag at a few spots in the plot.
    public void DebugFurnish()
    {
        if (GetTree().GetNodesInGroup("home_plot").OfType<HomePlot>().FirstOrDefault(p => p.IsInsideTree()) is not { } plot ||
            G.Players.GetNodeOrNull<Player>("1") is not { } p) return;
        var i = 0;
        foreach (var item in (G.Loot.Bags.GetValueOrDefault(1) ?? new()).Keys.Where(k => ItemDef.Get(k)?.Slot == "furniture").ToList())
        {
            p.GlobalPosition = plot.GlobalPosition + new Vector3(-1.5f + i++ * 1.2f, 0, 0.5f);
            if (Place(1, item)) G.Loot.AddItem(1, item, -1);
        }
    }
}
