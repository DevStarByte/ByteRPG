using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ByteRPG;

/// Friendly 1v1 duels, opt-in only: G next to a friend challenges, G from them accepts.
/// During a duel the two can hit each other; at 1 HP you lose (never downed) and both heal to full.
public partial class Duel : Node
{
    public const float AskRange = 3.5f, MaxApart = 25, TimeLimit = 60;
    long _a, _b; // everyone: current duelists (0 = none)
    double _until; // host: time limit
    readonly System.Collections.Generic.Dictionary<long, long> _invites = new(); // host: target -> challenger
    Game G => GetParent<Game>();
    static double Now => Time.GetTicksMsec() / 1000.0;

    public bool InDuel(long id) => id != 0 && (id == _a || id == _b);
    public long Opponent(long id) => id == _a ? _b : id == _b ? _a : 0;

    public override void _UnhandledInput(InputEvent e)
    {
        if (!e.IsActionPressed("duel") || Chat.Typing) return;
        var me = G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());
        var other = me == null
            ? null
            : G.Players.GetChildren().OfType<Player>()
                .Where(p => p != me && p.GlobalPosition.DistanceTo(me.GlobalPosition) < AskRange)
                .OrderBy(p => p.GlobalPosition.DistanceTo(me.GlobalPosition))
                .FirstOrDefault();
        if (other == null)
        {
            G.Chat.Add(L.T("Duel_NoFriend"), Toon.Ink.Lightened(0.5f));
            return;
        }

        RequestDuel(other.PeerId);
        GetViewport().SetInputAsHandled();
    }

    public void RequestDuel(long target) => RpcId(1, nameof(Ask), target);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Ask(long target)
    {
        if (!Multiplayer.IsServer() || _a != 0) return;
        long from = Multiplayer.GetRemoteSenderId();
        if (from == 0) from = 1;
        if (from == target || !G.Roster.ContainsKey(target) || G.Downed.Contains(from) || G.Downed.Contains(target))
            return;
        if (_invites.TryGetValue(from, out var c) && c == target) // they challenged me first: accept
        {
            _invites.Remove(from);
            _until = Now + TimeLimit;
            Rpc(nameof(SetDuel), target, from);
            return;
        }

        _invites[target] = from;
        Rpc(nameof(Say), L.Msg("Duel_Challenge", G.Roster[from].Name, G.Roster[target].Name));
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Say(string text) => G.Chat.Add(text, Toon.Peach);

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SetDuel(long a, long b)
    {
        (_a, _b) = (a, b);
        if (a == 0) return;
        G.Chat.Add(L.T("Duel_Start", G.Roster.GetValueOrDefault(a).Name, G.Roster.GetValueOrDefault(b).Name), Toon.Peach);
        Audio.Play("whistle");
        GD.Print("duel start");
    }

    /// Host: called from attack resolution. True if the attack hit the attacker's duel opponent.
    public bool TryHit(long attacker, Vector3 at, Vector3 dir, ClassDef cls, float dmg, bool melee)
    {
        var target = Opponent(attacker);
        if (target == 0 || G.Players.GetNodeOrNull<Player>(target.ToString()) is not { } t) return false;
        var d = t.GlobalPosition - at;
        d.Y = 0;
        var along = d.Dot(dir);
        var hit = melee
            ? d.Length() < cls.Range && (d.Length() < 0.5f || d.Normalized().Dot(dir) > 0.2f)
            : along > 0 && along < cls.Range && (d - dir * along).Length() < 0.8f;
        if (!hit) return false;
        var hp = G.Hp.GetValueOrDefault(target);
        var amount = Mathf.Min(Mathf.RoundToInt(dmg), hp - 1);
        if (amount > 0) G.HurtPlayer(target, amount);
        if (hp - amount <= 1) End(attacker);
        return true;
    }

    public override void _Process(double delta)
    {
        if (!Multiplayer.IsServer() || _a == 0) return;
        var pa = G.Players.GetNodeOrNull<Player>(_a.ToString());
        var pb = G.Players.GetNodeOrNull<Player>(_b.ToString());
        if (pa == null || pb == null || pa.GlobalPosition.DistanceTo(pb.GlobalPosition) > MaxApart || Now > _until) End(0);
    }

    /// Host: winner 0 = no winner (time up, too far, someone left).
    void End(long winner)
    {
        var (a, b) = (_a, _b);
        Rpc(nameof(SetDuel), 0L, 0L);
        foreach (var id in new[] { a, b }.Where(G.Hp.ContainsKey)) G.HealPlayer(id, 9999);
        var name = G.Roster.TryGetValue(winner, out var r) ? r.Name : "";
        Rpc(nameof(Say), winner == 0 ? L.Msg("Duel_Draw") : L.Msg("Duel_Wins", name));
        GD.Print(winner == 0 ? "duel draw" : $"duel won by {name}");
    }

    public void PeerLeft(long id)
    {
        _invites.Remove(id);
        if (InDuel(id))
            End(Opponent(id));
    }
}