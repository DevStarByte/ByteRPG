using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Shake trees, tap rocks, chip crystals. The host checks you're next to it, rolls the result,
/// and lets each spot recover for a while.
public partial class Gathering : Node
{
    public const float Range = 2.0f, Cooldown = 120;
    static readonly (string Group, string Verb)[] Kinds = { ("tree", "Gather_Tree"), ("rock", "Gather_Rock"), ("crystal", "Gather_Crystal"), ("flowers", "Gather_Flowers") };
    readonly Dictionary<string, double> _ready = new(); // host: node path -> time it can be gathered again
    readonly RandomNumberGenerator _rng = new();
    Game G => GetParent<Game>();
    static double Now => Time.GetTicksMsec() / 1000.0;

    /// The nearest gatherable thing and its prompt.
    public (Node3D Node, string Verb)? Near(Vector3 at)
    {
        foreach (var (group, verb) in Kinds)
            if (GetTree().GetNodesInGroup(group).OfType<Node3D>().Where(n => n.IsInsideTree())
                    .OrderBy(n => n.GlobalPosition.DistanceTo(at)).FirstOrDefault(n => (n.GlobalPosition with { Y = at.Y }).DistanceTo(at) < Range) is { } node)
                return (node, verb);
        return null;
    }

    public void Request(Node3D node) => RpcId(1, nameof(Gather), node.GetPath().ToString());

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Gather(string path)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        if (GetNodeOrNull<Node3D>(path) is not { } node || G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p) return;
        if ((node.GlobalPosition with { Y = 0 }).DistanceTo(p.GlobalPosition with { Y = 0 }) > Range + 1) return;
        var group = Kinds.Select(k => k.Group).FirstOrDefault(g => node.IsInGroup(g));
        if (group == null) return;
        if (_ready.TryGetValue(path, out var t) && Now < t) { RpcId(id, nameof(Result), path, ""); return; }
        _ready[path] = Now + Cooldown;
        var r = _rng.Randf();
        var item = group switch
        {
            "tree" => r < 0.55f ? "wood" : r < 0.85f ? "apple" : "",
            "rock" => r < 0.8f ? "stone" : "",
            "flowers" => "flower",
            _ => "crystal",
        };
        if (item != "")
        {
            G.Loot.AddItem(id, item, _rng.Randf() < 0.04f * G.Pets.Skill(id, Skills.Gathering) + (G.Pets.Has(id, "forager") ? 0.2f : 0) ? 2 : 1);
            G.Pets.Count(id, "gather");
        }
        Rpc(nameof(Shake), path);
        RpcId(id, nameof(Result), path, item);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Shake(string path)
    {
        if (GetNodeOrNull<Node3D>(path) is not { } n) return;
        G.NearestPlayer(n.GlobalPosition)?.Chibi.Swing();
        var t = n.CreateTween();
        t.TweenProperty(n, "rotation:z", 0.08f, 0.06);
        t.TweenProperty(n, "rotation:z", -0.06f, 0.08);
        t.TweenProperty(n, "rotation:z", 0f, 0.08);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Result(string path, string item)
    {
        var at = GetNodeOrNull<Node3D>(path)?.GlobalPosition ?? Vector3.Zero;
        if (item == "") { Fx.Number(G, at + Vector3.Up * 2, "...", Toon.Ink.Lightened(0.4f)); return; }
        Fx.Number(G, at + Vector3.Up * 2, $"+{ItemDef.Get(item)?.Name}", Toon.Butter);
        Audio.PlayAt(at, "gather");
        GD.Print($"gathered {item}");
    }
}
