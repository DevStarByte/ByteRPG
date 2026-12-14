using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ByteRPG;

/// Furniture placed in the HomePlot. The host keeps the list; anyone can place from their bag or pick a piece back up.
public partial class Home : Node3D
{
    public const float PickRange = 1.6f;
    record Piece(int Id, string Item, Vector3 Pos, float Rot, string Level); // Level: furniture only shows in its own level
    readonly Dictionary<int, Piece> _pieces = new();  // host
    readonly Dictionary<int, Node3D> _views = new();  // everyone
    int _next;
    Game G => GetParent<Game>();

    public HomePlot? Plot => GetTree().GetNodesInGroup("home_plot").OfType<HomePlot>().FirstOrDefault(p => p.IsInsideTree());

    /// Host: called from Loot.Use for furniture items. Returns false if the player isn't inside the home.
    public bool Place(long id, string item)
    {
        var p = G.Players.GetNodeOrNull<Player>(id.ToString());
        if (p == null || Plot is not { } plot || !plot.Contains(p.GlobalPosition)) return false;
        var piece = new Piece(_next++, item, p.GlobalPosition with { Y = 0 } - p.Chibi.GlobalBasis.Z * 0.9f, p.Chibi.Rotation.Y, G.World.Current);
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
        var piece = new Piece(_next++, item, pos with { Y = 0 }, Mathf.Snapped(rot, Mathf.Pi / 2), G.World.Current);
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

    public List<FurnitureSave> Export() => _pieces.Values.Select(p => new FurnitureSave(p.Item, p.Pos.X, p.Pos.Y, p.Pos.Z, p.Rot, p.Level)).ToList();

    /// Host: furniture from the world save (sent to everyone by SyncAll).
    public void Import(List<FurnitureSave> list)
    {
        foreach (var f in list.Where(f => ItemDef.Get(f.Item)?.Slot == "furniture"))
        {
            var p = new Piece(_next++, f.Item, new Vector3(f.X, f.Y, f.Z), f.Rot, f.Level ?? "res://levels/Town.tscn");
            _pieces[p.Id] = p;
        }
    }

    /// Host: (re)send all furniture, e.g. to a new joiner or after returning to the level with the home.
    public void SyncAll() { foreach (var x in _pieces.Values) Rpc(nameof(Placed), x.Id, x.Item, x.Pos, x.Rot, x.Level); }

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
                Toon.Add(n, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.12f, Height = 1.1f, RadialSegments = 6 }, wood, Vector3.Up * 0.55f);
                Toon.Add(n, new SphereMesh { Radius = 0.2f, Height = 0.4f, RadialSegments = 8, Rings = 4 }, Toon.Butter, Vector3.Up * 1.2f);
                break;
            case "rug":
                Toon.Add(n, new CylinderMesh { TopRadius = 0.9f, BottomRadius = 0.9f, Height = 0.03f, RadialSegments = 14 }, Toon.Pink, Vector3.Up * 0.07f, false);
                Toon.Add(n, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 0.035f, RadialSegments = 14 }, Toon.Cream, Vector3.Up * 0.08f, false);
                break;
            case "planter":
                Toon.Add(n, new BoxMesh { Size = new Vector3(0.3f, 0.35f, 0.5f) }, Toon.Ink.Lightened(0.3f), Vector3.Up * 0.18f);
                foreach (var (x, z) in new[] { (0f, -0.1f), (0.08f, 0.1f), (-0.08f, 0.05f) })
                    Toon.Add(n, new SphereMesh { Radius = 0.12f, Height = 0.24f, RadialSegments = 6, Rings = 3 }, Toon.Grass.Darkened(0.2f), new Vector3(x, 0.45f, z));
                Toon.Add(n, new SphereMesh { Radius = 0.06f, Height = 0.12f, RadialSegments = 6, Rings = 3 }, Toon.Pink, new Vector3(0, 0.6f, 0));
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
        if (Plot is not { } plot || G.Players.GetNodeOrNull<Player>("1") is not { } p) return;
        var i = 0;
        foreach (var item in (G.Loot.Bags.GetValueOrDefault(1) ?? new()).Keys.Where(k => ItemDef.Get(k)?.Slot == "furniture").ToList())
        {
            p.GlobalPosition = plot.GlobalPosition + new Vector3(-1.5f + i++ * 1.2f, 0, 0.5f);
            if (Place(1, item)) G.Loot.AddItem(1, item, -1);
        }
    }
}
