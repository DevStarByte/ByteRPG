using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Storage chests: a placed "chest" piece keeps items (Piece.Stash, saved with the furniture). In someone's house only
/// the owner and their spouse open it; anywhere else (the shared home) everyone does. F opens it in the list window.
public partial class Home
{
    public const string Chest = "chest";

    int? _openChest;                                 // this screen: the chest in the list window
    Dictionary<string, int> _openStash = new();      // this screen: what's in it, as the host last sent it

    public bool IsChest(int piece) => _views.TryGetValue(piece, out var v) && (string)v.GetMeta("item") == Chest;

    /// Host: the player is next to the chest and may use it.
    bool MayOpen(long id, Piece x) =>
        x.Item == Chest && G.Players.GetNodeOrNull<Player>(id.ToString()) is { } p && p.GlobalPosition.DistanceTo(x.Pos) < PickRange + 1
        && (G.Houses.InsideRoom(x.Pos) is not { } room || (G.Roster.TryGetValue(id, out var r) && G.Houses.OwnedBy(r.Name) == room));

    public void OpenChest(int piece)
    {
        _openChest = piece;
        _openStash = new();
        RpcId(1, nameof(AskStash), piece);
        G.List.Open("chest", ItemDef.Get(Chest)?.Name ?? "", Ui.Mint, ChestRows,
            () => _openChest is { } c && _views.TryGetValue(c, out var v) && G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString()) is { } me
                  && v.GlobalPosition.DistanceTo(me.GlobalPosition) < PickRange + 1);
    }

    List<ListUi.Row> ChestRows()
    {
        var rows = new List<ListUi.Row> { new(L.T("Chest_Inside"), Color: Toon.Mint.Darkened(0.45f)) };
        if (_openChest is not { } c) return rows;
        if (_openStash.Count == 0) rows.Add(new(L.T("Chest_Empty"), Color: Toon.Ink.Lightened(0.4f)));
        foreach (var (item, n) in _openStash.OrderBy(s => ItemDef.Get(s.Key)?.Name))
            rows.Add(new($"{ItemDef.Get(item)?.Name} x{n}", L.T("Chest_Take"), () => RequestMove(c, item, -n)));
        rows.Add(new(L.T("Chest_Bag"), Color: Toon.Sky.Darkened(0.45f)));
        var bag = G.Loot.Bags.GetValueOrDefault(Multiplayer.GetUniqueId()) ?? new();
        foreach (var (item, n) in bag.Where(b => b.Key != "coin").OrderBy(b => ItemDef.Get(b.Key)?.Name))
            rows.Add(new($"{ItemDef.Get(item)?.Name} x{n}", L.T("Chest_Store"), () => RequestMove(c, item, n)));
        return rows;
    }

    public void RequestMove(int piece, string item, int n) => RpcId(1, nameof(MoveStash), piece, item, n);

    /// This screen: what the open chest holds (the bot logs it).
    public string OpenStashText => string.Join(", ", _openStash.OrderBy(s => s.Key).Select(s => $"{s.Key} {s.Value}"));

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void AskStash(int pieceId)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        if (!_pieces.TryGetValue(pieceId, out var x) || x.Item != Chest) return;
        if (!MayOpen(id, x))
        {
            RpcId(id, nameof(Note), L.Msg("Chest_NotYours"));
            return;
        }
        SendStash(x, id);
    }

    /// Host: n > 0 puts n of the item from the bag in the chest, n < 0 takes -n out.
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void MoveStash(int pieceId, string item, int n)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        if (n == 0 || item == "coin" || ItemDef.Get(item) == null || !_pieces.TryGetValue(pieceId, out var x) || !MayOpen(id, x)) return;
        var stash = x.Stash ??= new();
        if (n > 0 ? G.Loot.Count(id, item) < n : stash.GetValueOrDefault(item) < -n) return; // stale window: do nothing
        stash[item] = stash.GetValueOrDefault(item) + n;
        if (stash[item] <= 0) stash.Remove(item);
        G.Loot.AddItem(id, item, -n);
        GD.Print($"chest {(n > 0 ? "stored" : "took")} {item} x{System.Math.Abs(n)}");
        SendStash(x, null);
    }

    /// Host: the chest's contents to one player, or to everyone (two spouses can have it open at once).
    void SendStash(Piece x, long? to)
    {
        var s = x.Stash ?? new();
        if (to is { } t) RpcId(t, nameof(GotStash), x.Id, s.Keys.ToArray(), s.Values.ToArray());
        else Rpc(nameof(GotStash), x.Id, s.Keys.ToArray(), s.Values.ToArray());
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void GotStash(int pieceId, string[] items, int[] counts)
    {
        if (pieceId != _openChest) return;
        _openStash = items.Zip(counts).ToDictionary(p => p.First, p => p.Second);
        if (G.List.Id == "chest") G.List.Refresh();
    }

    /// Host: a chest that's picked up empties into the bag of whoever picked it up, so nothing is ever lost.
    void EmptyInto(Piece x, long id)
    {
        foreach (var (item, n) in x.Stash ?? new()) G.Loot.AddItem(id, item, n);
        x.Stash?.Clear();
    }

    /// Model: a little wooden chest with a pink band and a butter clasp.
    static Node3D BuildChest()
    {
        var n = new Node3D();
        var wood = new Color("#c9a27e");
        Toon.Add(n, new BoxMesh { Size = new Vector3(0.9f, 0.5f, 0.55f) }, wood, Vector3.Up * 0.25f);
        Toon.Add(n, new CylinderMesh { TopRadius = 0.28f, BottomRadius = 0.28f, Height = 0.9f, RadialSegments = 16 }, wood.Darkened(0.1f), Vector3.Up * 0.5f)
            .Rotation = new Vector3(0, 0, Mathf.Pi / 2);
        Toon.Add(n, new BoxMesh { Size = new Vector3(0.1f, 0.82f, 0.6f) }, Toon.Pink, new Vector3(-0.28f, 0.4f, 0), false);
        Toon.Add(n, new BoxMesh { Size = new Vector3(0.1f, 0.82f, 0.6f) }, Toon.Pink, new Vector3(0.28f, 0.4f, 0), false);
        Toon.Add(n, new BoxMesh { Size = new Vector3(0.14f, 0.16f, 0.05f) }, Toon.Butter, new Vector3(0, 0.48f, 0.29f), false);
        return n;
    }
}
