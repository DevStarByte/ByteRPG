using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Snowball fight minigame: pink team vs blue team for 90 seconds. Every attack throws a snowball;
/// a hit scores a point and bonks (briefly stuns) the other player, no damage. The host runs the round.
public partial class Arena : CanvasLayer
{
    public static float Length = 90; // seconds per round (tests shorten it with --arena-length)
    public const float Bonk = 0.8f, SafeAfterBonk = 1.0f; // short immunity after a bonk so you can always throw back
    static readonly Color[] TeamColors = { new("#ff7fb0"), new("#7fb8ff") };
    static string[] TeamNames => new[] { L.T("Team_Pink"), L.T("Team_Blue") };
    public readonly Dictionary<long, int> Teams = new(); // everyone, during a round
    readonly Dictionary<long, double> _bonkedUntil = new();
    readonly int[] _score = new int[2];
    double _endsAt;
    Label _hud = null!;
    Game G => GetParent<Game>();
    static double Now => Time.GetTicksMsec() / 1000.0;

    public bool Active => Teams.Count > 0;
    public bool InRound(long id) => Teams.ContainsKey(id);
    public bool Bonked(long id) => _bonkedUntil.TryGetValue(id, out var t) && Now < t;
    bool Safe(long id) => _bonkedUntil.TryGetValue(id, out var t) && Now < t + SafeAfterBonk;

    public override void _Ready()
    {
        _hud = Ui.Title("", 14, Colors.White);
        _hud.HorizontalAlignment = HorizontalAlignment.Center;
        AddChild(_hud);
        _hud.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        (_hud.OffsetTop, _hud.OffsetBottom) = (6, 26);
    }

    public static Node3D? SignNear(SceneTree tree, Vector3 at) =>
        tree.GetNodesInGroup("arena_sign").OfType<Node3D>().FirstOrDefault(s =>
            s.IsInsideTree() && s.GlobalPosition.DistanceTo(at) < ArenaSign.Range
        );

    public void RequestStart() => RpcId(1, nameof(StartReq));

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void StartReq()
    {
        if (!Multiplayer.IsServer() || Active) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        var ids = G.PeersIn(G.LevelOf(id)).ToArray(); // everyone in the level of whoever started it plays
        if (ids.Length < 2)
        {
            RpcId(id, nameof(Say), L.Msg("Arena_NeedTwo"));
            return;
        }

        var shuffled = ids.OrderBy(_ => GD.Randi()).ToArray();
        Rpc(nameof(Begin), shuffled, shuffled.Select((_, i) => i % 2).ToArray());
        _endsAt = Now + Length;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Begin(long[] ids, int[] teams)
    {
        Teams.Clear();
        for (var i = 0; i < ids.Length; i++) Teams[ids[i]] = teams[i];
        _score[0] = _score[1] = 0;
        _endsAt = Now + Length;
        foreach (var (id, t) in Teams) Mark(id, t);
        var mine = Teams.GetValueOrDefault(Multiplayer.GetUniqueId());
        G.Chat.Add(L.T("Arena_Start", TeamNames[mine]), TeamColors[mine]);
        Audio.Play("whistle");
        GD.Print("arena: start");
    }

    /// Host: called from attack resolution. Snowballs fly straight; the first opponent in line gets bonked.
    public bool TryHit(long attacker, Vector3 at, Vector3 dir, out Vector3 to)
    {
        to = at + Vector3.Up * 0.6f + dir * 10;
        if (!InRound(attacker) || Bonked(attacker)) return false;
        var team = Teams[attacker];
        var target = G.Players.GetChildren().OfType<Player>()
            .Where(p => Teams.TryGetValue(p.PeerId, out var t) && t != team && !Safe(p.PeerId))
            .Select(p => (p, along: (p.GlobalPosition - at).Dot(dir)))
            .Where(x => x.along > 0 && x.along < 10 && (x.p.GlobalPosition - at - dir * x.along).Length() < 0.8f)
            .OrderBy(x => x.along).Select(x => x.p).FirstOrDefault();
        if (target == null) return true;
        to = target.GlobalPosition + Vector3.Up * 0.8f;
        _score[team]++;
        Rpc(nameof(Hit), target.PeerId, _score[0], _score[1]);
        return true;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Hit(long target, int pink, int blue)
    {
        (_score[0], _score[1]) = (pink, blue);
        _bonkedUntil[target] = Now + Bonk;
        if (G.Players.GetNodeOrNull<Player>(target.ToString()) is { } p)
        {
            Fx.Stars(G, p.GlobalPosition + Vector3.Up * 1.2f, Colors.White);
            Audio.PlayAt(p.GlobalPosition, "snowball");
            p.Chibi.Bump();
        }
    }

    public override void _Process(double delta)
    {
        _hud.Visible = Active;
        if (!Active) return;
        var left = Mathf.Max(0, (int)(_endsAt - Now));
        _hud.Text = L.T("Arena_Score", _score[0], _score[1], left / 60, left % 60);
        if (Multiplayer.IsServer() && Now >= _endsAt) Finish();
    }

    void Finish()
    {
        var winner = _score[0] == _score[1] ? -1 : _score[0] > _score[1] ? 0 : 1;
        foreach (var (id, t) in Teams.Where(x => G.Roster.ContainsKey(x.Key)))
        {
            if (winner == -1) G.Loot.AddItem(id, "berry", 1);
            else if (t == winner)
            {
                G.Loot.AddItem(id, "berry", 3);
                G.Loot.AddItem(id, "goo", 2);
            }
        }

        Rpc(nameof(End), winner, _score[0], _score[1]);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void End(int winner, int pink, int blue)
    {
        var msg = winner == -1
            ? L.T("Arena_Draw", pink, blue)
            : L.T("Arena_Win", TeamNames[winner], Mathf.Max(pink, blue), Mathf.Min(pink, blue));
        G.Chat.Add(msg, winner == -1 ? Toon.Butter : TeamColors[winner]);
        GD.Print($"arena: {msg}");
        foreach (var id in Teams.Keys) Mark(id, -1);
        Audio.Play("fanfare");
        if (winner >= 0)
            foreach (var p in G.Players.GetChildren().OfType<Player>().Where(p => Teams.GetValueOrDefault(p.PeerId, -1) == winner))
                Fx.Stars(G, p.GlobalPosition + Vector3.Up * 1.5f, Toon.Butter);
        Teams.Clear();
    }

    /// A small team-colored ball above the head during a round.
    void Mark(long id, int team)
    {
        if (G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p) return;
        p.GetNodeOrNull("TeamMark")?.QueueFree();
        if (team < 0) return;
        var m = new MeshInstance3D
        {
            Name = "TeamMark",
            Position = Vector3.Up * 2.35f,
            Mesh = new SphereMesh
            {
                Radius = 0.12f,
                Height = 0.24f,
                RadialSegments = 8,
                Rings = 4,
                Material = new StandardMaterial3D
                { 
                    AlbedoColor = TeamColors[team],
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
                }
            },
        };
        p.AddChild(m);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Say(string text) => G.Chat.Add(text, Toon.Ink.Lightened(0.5f));

    /// Host: someone left; their team just plays on without them.
    public void PeerLeft(long id)
    {
        if (Teams.Remove(id) && Teams.Count < 2 && Multiplayer.IsServer()) Finish();
    }
}