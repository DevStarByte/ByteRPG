using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Furniture placed in the HomePlot and rooms, and what's built on the farm (see FarmBuild). The host keeps the list;
/// anyone can place from their bag or pick a piece back up.
public partial class Home : Node3D
{
    public const float PickRange = 1.6f, BuildReach = 14f;
    // Level: shows only there; Placer: gets it back on separation; Day: when it was placed (fruit trees grow from it);
    // Picked: the day a fruit tree was last picked
    // Stash: what's in a chest (see HomeChests)
    record Piece(int Id, string Item, Vector3 Pos, float Rot, string Level, string Placer = "", int Day = 0, int Picked = -1)
    {
        public Dictionary<string, int>? Stash { get; set; }
    }
    readonly Dictionary<int, Piece> _pieces = new();  // host
    readonly Dictionary<int, Node3D> _views = new();  // everyone
    int _next;
    Game G => GetParent<Game>();

    public override void _Ready()
    {
        if (Multiplayer.IsServer()) G.Sky.DayStarted += _ => SyncTrees(); // trees grow and fruit overnight
        if (Multiplayer.IsServer()) G.Sky.DayStarted += Melt;
    }

    HomePlot? PlotAt(Vector3 at) => GetTree().GetNodesInGroup("home_plot").OfType<HomePlot>().FirstOrDefault(p => p.IsInsideTree() && p.Contains(at));

    /// Host: called from Loot.Use for furniture items. Returns false if the player isn't inside the home.
    public bool Place(long id, string item)
    {
        var p = G.Players.GetNodeOrNull<Player>(id.ToString());
        if (p == null || PlotAt(p.GlobalPosition) is not { } plot) return false;
        var piece = new Piece(_next++, item, p.GlobalPosition with { Y = 0 } - p.Chibi.GlobalBasis.Z * 0.9f, p.Chibi.Rotation.Y, G.LevelOf(id), p.PlayerName);
        if (!plot.Contains(piece.Pos)) piece = piece with { Pos = p.GlobalPosition with { Y = 0 } };
        _pieces[piece.Id] = piece;
        Send(piece);
        GD.Print($"placed {item}");
        return true;
    }

    /// Decorating mode: place an item from your bag at an exact spot in your own room.
    public void RequestPlaceAt(string item, Vector3 pos, float rot)
    {
        Audio.Play("drop");
        RpcId(1, nameof(PlaceAt), item, pos, rot);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void PlaceAt(string item, Vector3 pos, float rot)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        var slot = ItemDef.Get(item)?.Slot;
        if (slot is not ("furniture" or "farm" or "yard") || G.Loot.Count(id, item) <= 0) return;
        // outdoors: the farm, the town or around your own plot (see FarmBuild); indoors: your own room
        var outdoor = G.Houses.InsideRoom(pos) == null && !(G.Players.GetNodeOrNull<Player>(id.ToString()) is { } me0 && G.Houses.InsideRoom(me0.GlobalPosition) != null);
        if (outdoor)
        {
            if (G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p || p.GlobalPosition.DistanceTo(pos) > BuildReach) return;
            var level = G.LevelOf(id);
            if (FarmBuild.Why(G, level, item, pos, _pieces.Values.Where(x => x.Level == level).Select(x => (x.Item, x.Pos)), G.Roster[id].Name) is { } why)
            {
                RpcId(id, nameof(Note), why);
                GD.Print($"build refused: {item}: {L.Show(why)}");
                return;
            }
        }
        else if (slot != "furniture" || !MayDecorate(id, pos)) return;

        G.Loot.AddItem(id, item, -1);
        var piece = new Piece(_next++, item, pos with { Y = 0 }, Mathf.Snapped(rot, Mathf.Pi / 2), G.LevelOf(id), G.Roster[id].Name, G.Sky.DayCount);
        _pieces[piece.Id] = piece;
        Send(piece);
        if (outdoor)
        {
            CountBuilt();
            G.Pets.Count(id, "build");
        }

        GD.Print($"{(outdoor ? "built" : "decorated")} {item} at {pos.Snapped(Vector3.One * 0.1f)}");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Note(string text) => G.Chat.Add(text, Toon.Ink.Lightened(0.5f));

    /// Host: coop, barn and silo counts go in story vars (built_<item>), so the pen knows on every computer.
    void CountBuilt()
    {
        foreach (var b in FarmBuild.Buildings) G.Story.Vars[$"built_{b}"] = _pieces.Values.Count(x => x.Item == b);
        G.Story.PushVars();
    }

    /// Host: the player is in their own room and pos is inside it.
    bool MayDecorate(long id, Vector3 pos) =>
        G.Roster.TryGetValue(id, out var r) && G.Houses.OwnedBy(r.Name) is { } plot && G.Houses.InsideRoom(pos) == plot
        && G.Players.GetNodeOrNull<Player>(id.ToString()) is { } p && G.Houses.InsideRoom(p.GlobalPosition) == plot;

    /// The piece closest to a spot. Outdoor decor and farm buildings only count in decorating mode (all: true), so
    /// walking past a fence doesn't offer to pick it up.
    public int? NearestPiece(Vector3 at, bool all = false) => _views.Where(v => v.Value.GlobalPosition.DistanceTo(at) < PickRange
            && (all || !FarmBuild.Outdoor((string)v.Value.GetMeta("item"))))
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
        // room furniture belongs to the house owner (who can grab it from anywhere in the room), and so does what stands
        // around their plot in Cozy Lane; the farm and the town are everyone's, within decorating reach
        if (G.Houses.InsideRoom(piece.Pos) != null ? !MayDecorate(id, piece.Pos) : p.GlobalPosition.DistanceTo(piece.Pos) > BuildReach) return;
        if (FarmBuild.PlotOwnerAt(G, piece.Level, piece.Pos) is { } owner && owner != G.Roster[id].Name && G.Marriage.SpouseOf(G.Roster[id].Name) != owner)
            return;
        _pieces.Remove(pieceId);
        Rpc(nameof(Removed), pieceId);
        G.Loot.AddItem(id, piece.Item, 1);
        EmptyInto(piece, id);
        if (FarmBuild.Is(piece.Item)) CountBuilt();
    }

    /// Saved positions are inside the level (as if it sat at the origin), so they survive levels moving around.
    public List<FurnitureSave> Export() => _pieces.Values.Select(p => (p, at: p.Pos - World.Origin(p.Level)))
        .Select(x => new FurnitureSave(x.p.Item, x.at.X, x.at.Y, x.at.Z, x.p.Rot, x.p.Level, x.p.Placer, x.p.Day, x.p.Picked, x.p.Stash is { Count: > 0 } s ? new(s) : null)).ToList();

    /// Host: furniture from the world save (sent to everyone by SyncAll).
    public void Import(List<FurnitureSave> list)
    {
        foreach (var f in list.Where(f => ItemDef.Get(f.Item)?.Slot is "furniture" or "farm" or "yard"))
        {
            var level = f.Level ?? "res://scenes/levels/Town.tscn";
            var p = new Piece(_next++, f.Item, new Vector3(f.X, f.Y, f.Z) + World.Origin(level), f.Rot, level, f.Placer ?? "", f.Day, f.Picked) { Stash = f.Stash };
            _pieces[p.Id] = p;
        }

        CountBuilt();
    }

    /// Host: move every piece inside a house's rooms into someone's bag (only pieces placed by `placer`, or all if null).
    public void ReturnFromHouse(int plot, long toPeer, string? placer)
    {
        foreach (var piece in _pieces.Values.Where(x => G.Houses.InsideRoom(x.Pos) == plot && (placer == null || x.Placer == placer)).ToList())
        {
            _pieces.Remove(piece.Id);
            Rpc(nameof(Removed), piece.Id);
            G.Loot.AddItem(toPeer, piece.Item, 1);
            EmptyInto(piece, toPeer);
        }
    }

    /// Item ids of the furniture in a player's house (both floors): the host knows all of it, others what they see.
    public IEnumerable<string> HouseItems(int plot) => Multiplayer.IsServer()
        ? _pieces.Values.Where(x => Houses.InHouse(plot, x.Pos)).Select(x => x.Item)
        : _views.Values.Where(v => Houses.InHouse(plot, v.GlobalPosition)).Select(v => (string)v.GetMeta("item"));

    /// Host: where every piece of one item stands in a level (scarecrows for the crows).
    public IEnumerable<Vector3> Positions(string item, string level) =>
        _pieces.Values.Where(x => x.Item == item && x.Level == level).Select(x => x.Pos);

    // ---------- fruit trees ----------

    /// Host: send one piece to everyone (each shows it only in its level).
    void Send(Piece x) => Rpc(nameof(Placed), x.Id, x.Item, x.Pos, x.Rot, x.Level, x.Day, x.Picked);

    /// Host, mornings: trees look older and may have fruit now.
    void SyncTrees()
    {
        foreach (var x in _pieces.Values.Where(x => FarmBuild.TreeOf(x.Item) != null)) Send(x);
    }

    /// Debug: make every fruit tree days older.
    public void DebugAgeTrees(int days)
    {
        foreach (var x in _pieces.Values.Where(x => FarmBuild.TreeOf(x.Item) != null).ToList()) _pieces[x.Id] = x with { Day = x.Day - days };
        SyncTrees();
    }

    /// The fruit tree next to a spot, if any.
    public int? TreeNear(Vector3 at) => _views.Where(v => v.Value.HasMeta("tree") && (v.Value.GlobalPosition with { Y = at.Y }).DistanceTo(at) < PickRange)
        .OrderBy(v => v.Value.GlobalPosition.DistanceTo(at)).Select(v => (int?)v.Key).FirstOrDefault();

    int FruitOn(Node3D v) => FarmBuild.Fruit(FarmBuild.TreeOf((string)v.GetMeta("item"))!, (int)v.GetMeta("day"), (int)v.GetMeta("picked"), G.Sky.DayCount);

    public string TreePrompt(int id)
    {
        var v = _views[id];
        var t = FarmBuild.TreeOf((string)v.GetMeta("item"))!;
        var age = G.Sky.DayCount - (int)v.GetMeta("day");
        return age < FarmBuild.TreeDays ? L.T("Tree_Growing", ItemDef.Get(t.Sapling)?.Name, age, FarmBuild.TreeDays)
            : FruitOn(v) is var n and > 0 ? L.T("Tree_Pick", n, ItemDef.Get(t.Fruit)?.Name)
            : L.T("Tree_NoFruit", ItemDef.Get(t.Fruit)?.Name, L.Season(t.Season));
    }

    public void RequestPickFruit(int piece) => RpcId(1, nameof(PickFruit), piece);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void PickFruit(int pieceId)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        if (!_pieces.TryGetValue(pieceId, out var x) || FarmBuild.TreeOf(x.Item) is not { } t ||
            G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p || p.GlobalPosition.DistanceTo(x.Pos) > PickRange + 1) return;
        var n = FarmBuild.Fruit(t, x.Day, x.Picked, G.Sky.DayCount);
        if (n <= 0) return;
        _pieces[pieceId] = x = x with { Picked = G.Sky.DayCount };
        G.Loot.AddItem(id, t.Fruit, n);
        Send(x);
        G.Villagers.Did("harvest");
        GD.Print($"picked {t.Fruit} x{n}");
    }

    /// Host: (re)send all furniture, e.g. to a new joiner or after returning to the level with the home.
    public void SyncAll() { foreach (var x in _pieces.Values) Send(x); }

    /// Host: (re)send the furniture of the level a player just arrived in.
    public void SyncTo(long id)
    {
        foreach (var x in _pieces.Values.Where(x => x.Level == G.LevelOf(id))) RpcId(id, nameof(Placed), x.Id, x.Item, x.Pos, x.Rot, x.Level, x.Day, x.Picked);
    }

    /// A teapot within reach, on this screen.
    public int? TeapotNear(Vector3 at) => PieceNear("teapot", at);

    /// A Forecast TV within reach, on this screen (F shows tomorrow's weather).
    public int? TvNear(Vector3 at) => PieceNear("tv", at);

    /// A Little Kitchen within reach, on this screen (F cooks there; it's picked up in decorating mode).
    public int? KitchenNear(Vector3 at) => PieceNear(Recipe.Kitchen, at);

    int? PieceNear(string item, Vector3 at) => _views.Where(v => (string)v.Value.GetMeta("item") == item && v.Value.GlobalPosition.DistanceTo(at) < PickRange)
        .Select(v => (int?)v.Key).FirstOrDefault();

    readonly Dictionary<long, int> _teaDay = new(); // host: the day each player last had a warming cup

    public void RequestTea(int piece) => RpcId(1, nameof(Tea), piece);

    /// Host: a cup of tea from a placed teapot (anyone's, so visiting friends get one too). The first cup a day warms
    /// you: a third of your HP back.
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Tea(int pieceId)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        if (!_pieces.TryGetValue(pieceId, out var x) || x.Item != "teapot" ||
            G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p || p.GlobalPosition.DistanceTo(x.Pos) > PickRange + 1) return;
        if (_teaDay.GetValueOrDefault(id, -1) != G.Sky.DayCount)
        {
            _teaDay[id] = G.Sky.DayCount;
            G.HealPlayer(id, G.MaxHp(id) / 3);
        }
        Rpc(nameof(Sipped), id);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Sipped(long id)
    {
        if (G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p) return;
        p.Say(L.T("Tea_Sip"));
        Fx.Stars(p, Vector3.Up * 1.6f, Colors.White); // a puff of steam
        Audio.PlayAt(p.GlobalPosition, "emote");
    }

    /// Host: a placed bed near the position (its view may only exist on the sleeper's screen).
    public bool BedNear(Vector3 at) => _pieces.Values.Any(x => x.Item.StartsWith("bed_") && (x.Pos with { Y = at.Y }).DistanceTo(at) < Beds.Range);

    /// Everyone: the level changed, so the old views are gone with it.
    public void ClearViews() { foreach (var v in _views.Values) v.QueueFree(); _views.Clear(); }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Placed(int id, string item, Vector3 pos, float rot, string level, int day, int picked)
    {
        if (level != G.World.Current) return;
        if (_views.Remove(id, out var old)) old.QueueFree(); // sent again: a tree grew or was picked
        var tree = FarmBuild.TreeOf(item);
        var v = tree != null ? FarmBuild.Build(item, G.Sky.DayCount - day, FarmBuild.Fruit(tree, day, picked, G.Sky.DayCount)) : Build(item);
        v.Position = pos;
        v.Rotation = new Vector3(0, rot, 0);
        v.SetMeta("item", item);
        v.SetMeta("day", day);
        v.SetMeta("picked", picked);
        if (tree != null) v.SetMeta("tree", true);
        if (item.StartsWith("bed_")) v.AddToGroup("bed");
        if (Resting.IsSeat(item)) v.AddToGroup("seat");
        AddChild(v);
        _views[id] = v;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Removed(int id) { if (_views.Remove(id, out var v)) v.QueueFree(); }

    /// Furniture models from primitives (placeholder art, like the chibis).
    public static Node3D Build(string item)
    {
        if (FarmBuild.Outdoor(item)) return FarmBuild.Build(item, FarmBuild.TreeDays, 0);
        var n = new Node3D();
        var wood = new Color("#c9a27e");
        switch (item)
        {
            case Chest:
                return BuildChest();
            case Recipe.Kitchen: // a little peach stove with two rings, a pan and an oven door
                Toon.Add(n, new BoxMesh { Size = new Vector3(1.0f, 0.85f, 0.6f) }, Toon.Peach, Vector3.Up * 0.425f);
                Toon.Add(n, new BoxMesh { Size = new Vector3(1.04f, 0.06f, 0.64f) }, Toon.Cream, Vector3.Up * 0.88f);
                Toon.Add(n, new BoxMesh { Size = new Vector3(0.6f, 0.4f, 0.04f) }, Toon.Ink.Lightened(0.3f), new Vector3(0, 0.4f, 0.3f), false);
                Toon.Add(n, new BoxMesh { Size = new Vector3(0.4f, 0.05f, 0.05f) }, Toon.Butter, new Vector3(0, 0.66f, 0.32f), false);
                foreach (var x in new[] { -0.25f, 0.25f })
                    Toon.Add(n, new TorusMesh { InnerRadius = 0.1f, OuterRadius = 0.15f, Rings = 16, RingSegments = 6 }, Toon.Ink.Lightened(0.35f), new Vector3(x, 0.92f, 0), false);
                Toon.Add(n, new CylinderMesh { TopRadius = 0.15f, BottomRadius = 0.13f, Height = 0.1f, RadialSegments = 14 }, Toon.Ink.Lightened(0.2f), new Vector3(0.25f, 0.98f, 0));
                Toon.Add(n, new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.02f, Height = 0.3f, RadialSegments = 6 }, wood, new Vector3(0.45f, 1.0f, 0)).Rotation = new Vector3(0, 0, Mathf.Pi / 2);
                break;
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
            case "tv":
                Toon.Add(n, new BoxMesh { Size = new Vector3(0.7f, 0.5f, 0.35f) }, Toon.Lilac, Vector3.Up * 0.35f);
                Toon.Add(n, new BoxMesh { Size = new Vector3(0.56f, 0.36f, 0.02f) }, Toon.Sky.Lightened(0.3f), new Vector3(0, 0.36f, 0.18f), false);
                foreach (var x in new[] { -0.08f, 0.08f }) // rabbit-ear antenna
                    Toon.Add(n, new BoxMesh { Size = new Vector3(0.02f, 0.3f, 0.02f) }, Toon.Ink, new Vector3(x * 2, 0.72f, 0)).Rotation = new Vector3(0, 0, -x * 4);
                Toon.Add(n, new BoxMesh { Size = new Vector3(0.5f, 0.1f, 0.3f) }, wood.Darkened(0.2f), Vector3.Up * 0.05f);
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
