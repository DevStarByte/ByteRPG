using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ByteRPG;

/// Slimes and attack resolution. The host simulates and decides every hit; peers draw what it broadcasts.
public partial class Slimes : Node3D
{
    public const int BaseCount = 10, BaseHp = 24, BaseContact = 8;
    const float Sight = 7, Speed = 2.2f;

    class S
    {
        public int Id;
        public string Level = "";
        public Vector3 Pos, Goal;
        public float Hp, Max, Size = 1;
        public bool Boss;
        public double Cd, Think, Slam = 4;
    }

    readonly HashSet<string> _bossSpawned = new();
    float Difficulty(string level) => G.World.LevelNode(level)?.Difficulty ?? 1;

    // Scaling per extra player in that level: +35% slime HP, +15% contact damage, +2 slimes.
    int Party(string level) => Mathf.Max(1, G.PeersIn(level).Count());
    public static float HpMult(int party) => 1 + 0.35f * (party - 1);
    public static float DmgMult(int party) => 1 + 0.15f * (party - 1);
    // a level with no slimes is a safe zone (town, farm, lane): it stays empty however big the party is
    int CountFor(string level) => G.World.LevelNode(level)?.SlimeCount is 0 ? 0 : (G.World.LevelNode(level)?.SlimeCount ?? BaseCount) + 2 * (Party(level) - 1);
    readonly Dictionary<int, S> _s = new();
    readonly List<(double T, string Level)> _respawns = new();
    readonly Dictionary<int, SlimeView> _views = new();
    readonly Dictionary<long, double> _lastAttack = new();
    readonly RandomNumberGenerator _rng = new();
    int _next;
    double _sendT;
    Game G => GetParent<Game>();
    static double Now => Time.GetTicksMsec() / 1000.0;

    public override void _Process(double delta)
    {
        if (!Multiplayer.IsServer())
            return;
        _respawns.RemoveAll(r => r.T <= Now);
        foreach (var level in G.World.Loaded.Where(l => G.PeersIn(l).Any()).ToList())
        {
            while (_s.Values.Count(x => !x.Boss && x.Level == level) + _respawns.Count(r => r.Level == level) < CountFor(level))
                Spawn(level);
            if (!_bossSpawned.Contains(level) && G.World.BossSpawnOf(level) is { } b)
                SpawnBoss(b, level);
        }

        var players = G.Players.GetChildren().Cast<Player>().ToList();
        foreach (var s in _s.Values.ToList())
            Think(s, players, delta);
        PetNibbles(players, delta);
        if ((_sendT += delta) < 0.1)
            return;
        _sendT = 0;
        var list = _s.Values.ToArray();
        Rpc(nameof(State), list.Select(s => s.Id).ToArray(), list.Select(s => s.Pos).ToArray(), list.Select(s => s.Hp / s.Max).ToArray(), list.Select(s => s.Size).ToArray());
    }

    void Spawn(string level)
    {
        Vector3 p;
        var (o, spawn) = (World.Origin(level), G.World.SpawnOf(level));
        do { // keep the arrival point clear so players don't land in a pile of slimes
            var a = _rng.RandfRange(0, Mathf.Tau);
            p = o + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * _rng.RandfRange(8, World.Edge - 3);
        } while (p.DistanceTo(spawn) < 10);

        var max = BaseHp * HpMult(Party(level)) * Difficulty(level);
        var s = new S { Id = _next++, Level = level, Pos = p, Goal = p, Hp = max, Max = max };
        _s[s.Id] = s;
    }

    /// The King Slime: big, slow, slams the ground. Spawns once per visit to a level with a BossSpawn.
    void SpawnBoss(Vector3 at, string level)
    {
        _bossSpawned.Add(level);
        var max = 320 * HpMult(Party(level)) * Difficulty(level);
        var s = new S {
            Id = _next++,
            Level = level,
            Pos = at,
            Goal = at,
            Hp = max,
            Max = max,
            Size = 2.6f,
            Boss = true
        };
        _s[s.Id] = s;
        GD.Print("boss spawned");
    }

    /// Debug (host): defeat the boss through the normal damage path.
    public void DebugKillBoss()
    {
        foreach (var b in _s.Values.Where(x => x.Boss).ToList())
            Damage(b, b.Hp + 1);
    }

    /// Host: nobody is in this level any more; its slimes (and boss) start over on the next visit.
    public void ResetLevel(string level)
    {
        foreach (var s in _s.Values.Where(s => s.Level == level).ToList()) _s.Remove(s.Id);
        _respawns.RemoveAll(r => r.Level == level);
        _bossSpawned.Remove(level);
    }

    /// Everyone: I changed level; the new level's slimes come with the next state.
    public void ClearViews()
    {
        foreach (var v in _views.Values)
            v.QueueFree();
        _views.Clear();
    }

    void Think(S s, List<Player> players, double delta)
    {
        s.Cd -= delta;
        var near = players.Where(p => !G.Downed.Contains(p.PeerId)).OrderBy(p => p.GlobalPosition.DistanceSquaredTo(s.Pos)).FirstOrDefault();
        var dist = near == null ? 999 : near.GlobalPosition.DistanceTo(s.Pos);
        if (dist < Sight)
            s.Goal = near!.GlobalPosition;
        else if ((s.Think -= delta) <= 0)
        {
            s.Think = _rng.RandfRange(2, 5);
            s.Goal = s.Pos + new Vector3(_rng.RandfRange(-4, 4), 0, _rng.RandfRange(-4, 4));
        }

        var to = s.Goal - s.Pos;
        var speed = s.Boss ? 1.3f : Speed;
        if (to.Length() > 0.8f * s.Size)
            Move(s, to.Normalized() * speed * (dist < Sight * s.Size ? 1 : 0.5f) * (float)delta);
        var o = World.Origin(s.Level);
        s.Pos = new Vector3(Mathf.Clamp(s.Pos.X, o.X - World.Edge + 1, o.X + World.Edge - 1), 0,
            Mathf.Clamp(s.Pos.Z, -World.Edge + 1, World.Edge - 1));
        if (near != null && dist < 0.95f * s.Size && s.Cd <= 0)
        {
            s.Cd = 1.2;
            G.HurtPlayer(near.PeerId, Mathf.RoundToInt(BaseContact * DmgMult(Party(s.Level)) * Difficulty(s.Level) * (s.Boss ? 2 : 1)));
        }

        if (s.Boss && near != null && dist < 7 && (s.Slam -= delta) <= 0)
        {
            s.Slam = 5;
            Rpc(nameof(SlamFx), s.Pos);
            foreach (var p in players.Where(p => p.GlobalPosition.DistanceTo(s.Pos) < 4 && !G.Downed.Contains(p.PeerId)))
                G.HurtPlayer(p.PeerId, Mathf.RoundToInt(14 * DmgMult(Party(s.Level)) * Difficulty(s.Level)));
        }
    }

    readonly SphereShape3D _probe = new();

    /// Slimes walk around houses, trees and rocks (the world layer): full step, else slide along one axis.
    void Move(S s, Vector3 step)
    {
        if (Blocked(s.Pos, s.Size)) // spawned inside something: let it walk out
        {
            s.Pos += step;
            return;
        }

        foreach (var t in new[] { step, new Vector3(step.X, 0, 0), new Vector3(0, 0, step.Z) })
            if (!Blocked(s.Pos + t, s.Size))
            {
                s.Pos += t;
                return;
            }

        s.Think = 0; // stuck on a wander goal: pick a new one
    }

    bool Blocked(Vector3 at, float size)
    {
        _probe.Radius = 0.4f * size;
        var q = new PhysicsShapeQueryParameters3D
        {
            Shape = _probe,
            Transform = new Transform3D(Basis.Identity, at + Vector3.Up * (_probe.Radius + 0.1f)), // clear of the floor
            CollisionMask = FollowCam.WorldLayer
        };
        return GetWorld3D().DirectSpaceState.IntersectShape(q, 1).Count > 0;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered)]
    void State(int[] ids, Vector3[] pos, float[] hp, float[] size)
    {
        foreach (var gone in _views.Keys.Except(ids).ToList())
        {
            _views[gone].QueueFree();
            _views.Remove(gone);
        }

        for (var i = 0; i < ids.Length; i++)
        {
            if (G.World.At(pos[i]) != G.World.Current) continue; // a friend's fight in another level
            if (!_views.TryGetValue(ids[i], out var v))
            {
                v = _views[ids[i]] = new SlimeView(ids[i], size[i]) { Position = pos[i] };
                AddChild(v);
            }

            v.Target = pos[i];
            v.HpFrac = hp[i];
        }
    }

    public Vector3? NearestSlime(Vector3 from) =>
        _views.Values.OrderBy(v => v.Target.DistanceSquaredTo(from)).Select(v => (Vector3?)v.Target).FirstOrDefault();

    double _petT;

    /// Host: every 1.5s each pet nibbles the nearest slime within 3m of its owner.
    void PetNibbles(List<Player> players, double delta)
    {
        if ((_petT += delta) < 1.5) return;
        _petT = 0;
        foreach (var p in players.Where(p => p.Look.Pet != 0))
        {
            var s = _s.Values.Where(s => s.Pos.DistanceTo(p.GlobalPosition) < 3).OrderBy(s => s.Pos.DistanceTo(p.GlobalPosition)).FirstOrDefault();
            if (s == null) continue;
            GD.Print($"pet nibble by {p.PlayerName}");
            Damage(s, 2 * G.DamageMult(p.PeerId), p.PeerId);
        }
    }

    /// Local player pressed attack: ask the host to resolve it.
    public void RequestAttack(Vector3 dir) => RpcId(1, nameof(Attack), dir);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Attack(Vector3 dir)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        var p = G.Players.GetNodeOrNull<Player>(id.ToString());
        dir.Y = 0;
        if (p == null || dir.LengthSquared() < 0.01f || G.Downed.Contains(id)) return;
        if (G.Arena.InRound(id)) // during a snowball fight every attack is a snowball
        {
            if (G.Arena.TryHit(id, p.GlobalPosition, dir.Normalized(), out var snowTo))
                Rpc(nameof(AttackFx), id, p.GlobalPosition + Vector3.Up * 0.6f, snowTo);
            return;
        }

        var cls = p.Look.ClassDef;
        var dmg = cls.Damage * G.DamageMult(id);
        if (_lastAttack.TryGetValue(id, out var last) && Now - last < cls.Cooldown * 0.8) // spam guard
            return;
        _lastAttack[id] = Now;
        dir = dir.Normalized();
        var at = p.GlobalPosition;
        var from = at + Vector3.Up * 0.6f;
        var to = from + dir * cls.Range;
        if (p.Look.Class == 0)
        {
            foreach (var s in _s.Values.ToList())
            {
                var d = s.Pos - at;
                if (d.Length() < cls.Range + (s.Size - 1) * 0.5f && (d.Length() < 0.5f || d.Normalized().Dot(dir) > 0.2f))
                    Damage(s, dmg, id);
            }

            to = from + dir * 1.2f;
        }
        else
        {
            var best = _s.Values
                .Select(s => (s, along: (s.Pos - at).Dot(dir)))
                .Where(x => x.along > 0 && x.along < cls.Range && (x.s.Pos - at - dir * x.along).Length() < 0.8f * x.s.Size)
                .OrderBy(x => x.along).Select(x => x.s).FirstOrDefault();
            if (best != null)
            {
                to = best.Pos + Vector3.Up * 0.35f;
                if (p.Look.Class == 1)
                    foreach (var s in _s.Values.Where(s => s != best && s.Pos.DistanceTo(best.Pos) < 1.6f).ToList())
                        Damage(s, dmg / 2, id);
                Damage(best, dmg, id);
            }

            if (p.Look.Class == 3)
                foreach (var friend in G.Players.GetChildren().Cast<Player>().Where(f => f.GlobalPosition.DistanceTo(at) < 5))
                    G.HealPlayer(friend.PeerId, 12);
        }

        G.Duel.TryHit(id, at, dir, cls, dmg, p.Look.Class == 0);
        Rpc(nameof(AttackFx), id, from, to);
    }

    public const int XpPerSlime = 10;

    /// by: who hit it, so a pop counts toward their pets (0 = nobody, e.g. debug).
    void Damage(S s, float dmg, long by = 0)
    {
        if (!_s.ContainsKey(s.Id))
            return;
        s.Hp -= dmg;
        Rpc(nameof(HitFx), s.Id, s.Pos, Mathf.RoundToInt(dmg), s.Hp <= 0);
        if (s.Hp > 0)
            return;
        _s.Remove(s.Id);
        GD.Print($"popped slime {s.Id}");
        G.Villagers.Did("slime");
        G.Story.OnPop();
        if (by != 0)
            G.Pets.Count(by, "slime");
        G.GiveXp(s.Pos, s.Boss ? 150 : Mathf.RoundToInt(XpPerSlime * Difficulty(s.Level)));
        G.Loot.RollDrops(s.Pos);
        if (!s.Boss)
        {
            _respawns.Add((Now + 8, s.Level));
            return;
        }

        G.Loot.DropItem("blade", s.Pos);
        G.Loot.DropItem("heart", s.Pos);
        for (var i = 0; i < 3; i++)
            G.Loot.DropItem("berry", s.Pos);
        G.Story.Set("boss_down", 1);
        Rpc(nameof(BossDown), s.Pos);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void HitFx(int id, Vector3 pos, int dmg, bool popped)
    {
        Fx.Number(this, pos + Vector3.Up * 0.9f, dmg.ToString(), Colors.White);
        Audio.PlayAt(pos, "hit");
        if (_views.TryGetValue(id, out var v))
            v.Hit();
        if (!popped)
            return;
        Fx.Stars(this, pos + Vector3.Up * 0.4f, Toon.Butter);
        Audio.PlayAt(pos, "pop");
        if (_views.Remove(id, out var dead))
            dead.QueueFree();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SlamFx(Vector3 pos)
    {
        Fx.Ring(this, pos, Toon.Pink, 4);
        Audio.PlayAt(pos, "slam");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void BossDown(Vector3 pos)
    {
        for (var i = 0; i < 4; i++)
            Fx.Stars(this, pos + new Vector3(i - 1.5f, 1, 0), Toon.Butter);
        G.Chat.Add(L.T("Game_KingDefeated"), Toon.Butter);
        Audio.Play("fanfare");
        GD.Print("boss defeated");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void AttackFx(long id, Vector3 from, Vector3 to)
    {
        var p = G.Players.GetNodeOrNull<Player>(id.ToString());
        if (p == null)
            return;
        p.Chibi.Swing();
        if (G.Arena.InRound(id))
        {
            Fx.Shot(this, from, to, Colors.White, 0.13f);
            Audio.PlayAt(from, "throw");
            return;
        }

        Audio.PlayAt(from, p.Look.Class switch {
            1 => "zap",
            2 => "bow",
            3 => "heal", 
            _ => "swing" 
        });
        switch (p.Look.Class)
        {
            case 1: 
                Fx.Shot(this, from, to, Toon.Lilac.Darkened(0.1f), 0.14f); break;
            case 2: 
                Fx.Shot(this, from, to, new Color("#c9a27e"), 0.07f); break;
            case 3:
                Fx.Shot(this, from, to, new Color("#ff8fb8"), 0.1f);
                Fx.Ring(this, p.GlobalPosition, Toon.Mint, 5);
                break;
        }
    }
}