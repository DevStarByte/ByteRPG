using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ByteRPG;

/// Fishing: cast, wait for the host to say a fish bites, press F again in time. The host checks the timing and rolls the catch.
public partial class Fishing : Node
{
    public const double Window = 1.1; // seconds to react after a bite
    readonly Dictionary<long, double> _bites = new(); // host: when each player's fish bites
    readonly RandomNumberGenerator _rng = new();
    public bool Waiting, Biting;
    Game G => GetParent<Game>();
    static double Now => Time.GetTicksMsec() / 1000.0;

    public static Node3D? NearestSpot(SceneTree tree, Vector3 from) =>
        tree.GetNodesInGroup("fishing_spot").OfType<Node3D>().Where(s => s.IsInsideTree() && s.GlobalPosition.DistanceTo(from) < FishingSpot.Range).FirstOrDefault();

    /// Local: F pressed while fishing or next to a pond.
    public void Press()
    {
        if (Biting) RpcId(1, nameof(Reel));
        else if (!Waiting) { Waiting = true; Audio.Play("splash", -4); RpcId(1, nameof(Cast)); }
    }

    long Sender() { var id = Multiplayer.GetRemoteSenderId(); return id == 0 ? 1 : id; }
    Player? P(long id) => G.Players.GetNodeOrNull<Player>(id.ToString());

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Cast()
    {
        if (!Multiplayer.IsServer()) return;
        var id = Sender();
        if (P(id) is not { } p || NearestSpot(GetTree(), p.GlobalPosition) == null) { RpcId(id, nameof(Result), ""); return; }
        var at = Now + _rng.RandfRange(1.5f, 4f);
        _bites[id] = at;
        GetTree().CreateTimer(at - Now).Timeout += () => { if (_bites.GetValueOrDefault(id) == at && G.Roster.ContainsKey(id)) RpcId(id, nameof(Bite)); };
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Bite()
    {
        Biting = true;
        if (P(Multiplayer.GetUniqueId()) is { } p) Fx.Number(G, p.GlobalPosition + Vector3.Up * 2, "!", Toon.Butter);
        Audio.Play("bite");
        GetTree().CreateTimer(Window + 0.3).Timeout += () => { if (Biting) { Biting = Waiting = false; G.Chat.Add("It got away...", Toon.Ink.Lightened(0.5f)); } };
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Reel()
    {
        if (!Multiplayer.IsServer()) return;
        var id = Sender();
        var ok = _bites.Remove(id, out var at) && Now >= at && Now <= at + Window && P(id) is { } p && NearestSpot(GetTree(), p.GlobalPosition) != null;
        var r = _rng.Randf();
        var item = !ok ? "" : r < 0.1f ? "golden_fish" : r < 0.22f ? "boot" : "fish";
        if (item != "") G.Loot.AddItem(id, item, 1);
        RpcId(id, nameof(Result), item);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Result(string item)
    {
        Waiting = Biting = false;
        if (item == "") return;
        G.Chat.Add($"You caught: {ItemDef.Get(item)?.Name}!", Toon.Sky);
        Audio.Play("catch");
        GD.Print($"caught {item}");
    }
}
