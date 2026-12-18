using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Hanging out together: a campfire (outdoor decor) to roast marshmallows at, a picnic blanket (a seat) where food
/// you eat feeds the friends on it too, and fireworks to set off from the bag outdoors. The host decides.
public partial class Hangout : Node
{
    public const string Fire = "campfire", Blanket = "picnic_blanket", Mallow = "marshmallow", Toasted = "toasted_marshmallow", Rocket = "firework";
    public const float FireRange = 2.2f, PicnicRange = 2.5f;
    readonly Dictionary<long, double> _roastCd = new(); // host
    Game G => GetParent<Game>();

    /// A campfire within reach, on this screen (FarmBuild.Build puts the model in the group).
    public static Node3D? FireNear(SceneTree tree, Vector3 at) => tree.GetNodesInGroup(Fire).OfType<Node3D>()
        .FirstOrDefault(n => n.IsInsideTree() && (n.GlobalPosition with { Y = at.Y }).DistanceTo(at) < FireRange);

    Vector3? PieceNear(long id, string item, float range) => G.Players.GetNodeOrNull<Player>(id.ToString()) is { } p
        ? G.Home.Positions(item, G.LevelOf(id)).Cast<Vector3?>().FirstOrDefault(x => (x!.Value with { Y = 0 }).DistanceTo(p.GlobalPosition with { Y = 0 }) < range)
        : null;

    // ---------- campfire ----------

    public void RequestRoast() => RpcId(1, nameof(Roast));

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Roast()
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        var now = Time.GetTicksMsec() / 1000.0;
        if (now < _roastCd.GetValueOrDefault(id) || PieceNear(id, Fire, FireRange + 1) == null) return;
        if (G.Loot.Count(id, Mallow) <= 0)
        {
            RpcId(id, nameof(Note), L.Msg("Campfire_NeedMallow"));
            return;
        }

        _roastCd[id] = now + 1.5;
        G.Loot.AddItem(id, Mallow, -1);
        Rpc(nameof(Roasting), id);
        GetTree().CreateTimer(1.2).Timeout += () =>
        {
            if (IsInstanceValid(this) && G.Roster.ContainsKey(id)) G.Loot.AddItem(id, Toasted, 1);
        };
        GD.Print($"roasted a marshmallow: {G.Roster[id].Name}");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Roasting(long id)
    {
        if (G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p) return;
        p.Say(L.T("Campfire_Roast"));
        Fx.Stars(G, p.GlobalPosition + Vector3.Up * 1.2f, Toon.Peach);
        Audio.PlayAt(p.GlobalPosition, "roast");
    }

    // ---------- picnic ----------

    /// Host, from Loot.Use after someone ate: the friends on the same picnic blanket, who get a share.
    public List<long> Picnic(long id, string item)
    {
        if (PieceNear(id, Blanket, PicnicRange) is not { } at) return new();
        var friends = G.Players.GetChildren().OfType<Player>().Where(o => o.PeerId != id && G.LevelOf(o.PeerId) == G.LevelOf(id) &&
            (o.GlobalPosition with { Y = 0 }).DistanceTo(at with { Y = 0 }) < PicnicRange).Select(o => o.PeerId).ToList();
        if (friends.Count > 0)
        {
            Rpc(nameof(Shared), G.Roster[id].Name, item, friends.Count);
            GD.Print($"picnic: {G.Roster[id].Name} shared {item} with {friends.Count}");
        }

        return friends;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Shared(string who, string item, int n) => G.Chat.Add(L.T("Picnic_Shared", who, ItemDef.Get(item)?.Name, n), Toon.Peach.Darkened(0.1f));

    // ---------- fireworks ----------

    /// Host, from Loot.Use: set one off where the player stands, if they're outdoors.
    public bool Launch(long id)
    {
        if (G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p || G.World.LevelNode(G.LevelOf(id)) is not { Indoor: false } ||
            G.Houses.InsideRoom(p.GlobalPosition) != null) return false;
        G.Loot.AddItem(id, Rocket, -1);
        Rpc(nameof(Launched), p.GlobalPosition, (int)(GD.Randi() % 5));
        GD.Print($"firework by {G.Roster[id].Name}");
        return true;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Launched(Vector3 at, int color)
    {
        if (G.World.At(at) != G.World.Current) return; // someone in another level
        var c = new[] { Toon.Pink, Toon.Butter, Toon.Sky, Toon.Mint, Toon.Lilac }[Mathf.Clamp(color, 0, 4)];
        Audio.PlayAt(at, "throw");
        GetTree().CreateTimer(0.8).Timeout += () =>
        {
            if (!IsInstanceValid(this)) return;
            Fx.Firework(G, at + Vector3.Up * 10, c);
            Audio.PlayAt(at + Vector3.Up * 10, "firework");
        };
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Note(string text) => G.Chat.Add(text, Toon.Ink.Lightened(0.5f));
}
