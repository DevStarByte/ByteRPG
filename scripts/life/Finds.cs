using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Little things lying around the world that you pick up with F: bugs (need a net), sparkly dig spots (need a
/// shovel, new every morning), shells on the beach and glowing things in Lantern Vale (new every morning), painted eggs on the spring festival and one-time lost items (see Events).
/// The host owns them all, in every level, and sends each player the ones in the level they are in.
public partial class Finds : Node
{
    public const float Reach = 1.4f, BugsPerLevel = 5;

    public record Find(int Id, string Kind, string Item, string Level, Vector3 Pos);

    /// Bugs: item, seasons (bit 0 = spring .. bit 3 = winter), when (0 any, 1 day, 2 night).
    public static readonly (string Item, int Seasons, int When)[] Bugs =
    {
        ("butterfly", 0b0011, 1), ("ladybug", 0b0111, 1), ("firefly", 0b0010, 2), ("beetle", 0b0010, 1),
        ("dragonfly", 0b0110, 1), ("cricket", 0b0100, 2), ("moth", 0b0111, 2), ("frost_moth", 0b1000, 0),
    };

    public static readonly string[] Fossils = { "fossil_shell", "fossil_leaf", "fossil_claw", "fossil_egg", "fossil_skull" };

    public const string Beach = "res://scenes/levels/Beach.tscn", Valley = "res://scenes/levels/Valley.tscn";

    /// What lies about in a level each morning, picked up with F (kind "shell"); the last of each list is rare.
    public static readonly Dictionary<string, string[]> Daily = new()
    {
        [Beach] = new[] { "seashell", "conch", "starfish", "sand_dollar", "coral", "pearl" },
        [Valley] = new[] { "moonpetal", "glowcap", "starmoss", "moonstone" },
    };

    public static readonly string[] DigLevels =
        { "res://scenes/levels/Town.tscn", "res://scenes/levels/Meadow.tscn", "res://scenes/levels/Forest.tscn", "res://scenes/levels/Farm.tscn", Beach, Valley };

    readonly Dictionary<int, Find> _all = new(); // host: every level
    readonly Dictionary<int, Find> _here = new(); // everyone: the current level
    readonly Dictionary<int, Node3D> _views = new(); // everyone
    readonly HashSet<string> _made = new(); // host: "day|level|kind" already spawned
    readonly RandomNumberGenerator _rng = new();
    readonly SphereShape3D _probe = new() { Radius = 0.6f };
    int _next;
    double _bugT;
    Game G => GetParent<Game>();
    long Me => Multiplayer.GetUniqueId();

    public override void _Ready()
    {
        if (!Multiplayer.IsServer()) return;
        GetTree().CreateTimer(0.5).Timeout += () =>
        {
            if (IsInstanceValid(this)) OnLevel(G.World.Current); // the first level
        };
        G.Sky.DayStarted += _ =>
        {
            foreach (var f in _all.Values.Where(f => f.Kind is "dig" or "egg" or "shell").ToList()) _all.Remove(f.Id);
            _made.Clear();
            foreach (var level in G.World.Loaded.ToList()) OnLevel(level);
        };
    }

    static bool Fits((string Item, int Seasons, int When) b, int season, double time) =>
        (b.Seasons >> season & 1) == 1 && (b.When == 0 || (b.When == 2) == (time < 0.25 || time > 0.8));

    // ---------- spawning (host) ----------

    /// Host: a level was loaded (or a new day began): today's dig spots, fresh bugs, festival eggs, lost items.
    public void OnLevel(string level)
    {
        if (G.World.LevelNode(level) is { Indoor: false } && DigLevels.Contains(level) && _made.Add($"{G.Sky.DayCount}|{level}|dig"))
            for (var i = 0; i < 3; i++) Add("dig", "", level);
        if (Daily.TryGetValue(level, out var daily) && _made.Add($"{G.Sky.DayCount}|{level}|shell"))
            for (var i = 0; i < 6; i++) Add("shell", _rng.Randf() < 0.05f ? daily[^1] : daily[_rng.RandiRange(0, daily.Length - 2)], level);
        foreach (var f in _all.Values.Where(f => f.Kind == "bug" && !G.World.Has(f.Level)).ToList()) _all.Remove(f.Id); // they flew off
        TopUpBugs();
        G.Festivals.OnLevel(level);
        G.Events.OnLevel(level);
        Push();
    }

    /// Host: put something at a free random spot in a level.
    public void Add(string kind, string item, string level)
    {
        var f = new Find(_next++, kind, item, level, FreeSpot(level));
        _all[f.Id] = f;
    }

    public bool AnyIn(string level, string kind, string item = "") =>
        _all.Values.Any(f => f.Level == level && f.Kind == kind && (item == "" || f.Item == item));

    public bool Made(string key) => !_made.Add(key);

    /// A random spot in a level that isn't inside a house, tree or rock, away from where players arrive.
    Vector3 FreeSpot(string level)
    {
        var space = G.GetWorld3D().DirectSpaceState;
        var (o, spawn) = (World.Origin(level), G.World.SpawnOf(level));
        var p = o;
        for (var tries = 0; tries < 30; tries++)
        {
            p = o + new Vector3(_rng.RandfRange(-World.Edge + 4, World.Edge - 4), 0, _rng.RandfRange(-World.Edge + 4, World.Edge - 4));
            if (p.DistanceTo(spawn) < 5) continue;
            var q = new PhysicsShapeQueryParameters3D
            {
                Shape = _probe, Transform = new Transform3D(Basis.Identity, p + Vector3.Up * 0.8f),
                CollisionMask = FollowCam.WorldLayer
            };
            if (space.IntersectShape(q, 1).Count == 0) break;
        }

        return p;
    }

    /// Host: keep a few bugs that fit the season and time of day flying around the outdoor levels players are in.
    void TopUpBugs()
    {
        foreach (var f in _all.Values.Where(f => f.Kind == "bug" && !Fits(Bugs.First(b => b.Item == f.Item), G.Sky.Season, G.Sky.Time)).ToList())
            _all.Remove(f.Id);
        var fit = Bugs.Where(b => Fits(b, G.Sky.Season, G.Sky.Time)).ToList();
        foreach (var level in G.World.Loaded.Where(l => G.World.LevelNode(l) is { Indoor: false }).ToList())
            while (fit.Count > 0 && _all.Values.Count(f => f.Kind == "bug" && f.Level == level) < BugsPerLevel)
                Add("bug", fit[_rng.RandiRange(0, fit.Count - 1)].Item, level);
    }

    public override void _Process(double delta)
    {
        foreach (var (id, v) in _views) Animate(id, v);
        if (!Multiplayer.IsServer() || (_bugT += delta) < 30) return;
        _bugT = 0;
        var before = _all.Count(f => f.Value.Kind == "bug");
        TopUpBugs();
        if (_all.Count(f => f.Value.Kind == "bug") != before) Push();
    }

    // ---------- picking up ----------

    /// Everyone: the finds in the current level (debug bots).
    public IEnumerable<Find> Here => _here.Values;

    public Find? Near(Vector3 at) => _here.Values
        .Where(f => (f.Pos with { Y = at.Y }).DistanceTo(at) < Reach)
        .OrderBy(f => (f.Pos with { Y = at.Y }).DistanceTo(at)).FirstOrDefault();

    public string Prompt(Find f) => f.Kind switch
    {
        "bug" => G.Loot.Count(Me, "net") > 0 ? L.T("Prompt_Catch", ItemDef.Get(f.Item)?.Name) : L.T("Find_NeedNet"),
        "dig" => G.Loot.Count(Me, "shovel") > 0 ? L.T("Prompt_Dig") : L.T("Find_NeedShovel"),
        _ => L.T("Prompt_PickUpItem", ItemDef.Get(f.Item)?.Name),
    };

    public void Request(Find f) => RpcId(1, nameof(Take), f.Id);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Take(int findId)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        if (!_all.TryGetValue(findId, out var f) || f.Level != G.LevelOf(id) ||
            G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p ||
            (f.Pos with { Y = 0 }).DistanceTo(p.GlobalPosition with { Y = 0 }) > Reach + 1) return;
        if (f.Kind == "bug" && G.Loot.Count(id, "net") <= 0 || f.Kind == "dig" && G.Loot.Count(id, "shovel") <= 0) return;
        if (f.Kind == "bug" && _rng.Randf() < 0.15f) // it got away: it lands somewhere else
        {
            _all[f.Id] = f with { Pos = FreeSpot(f.Level) };
            RpcId(id, nameof(Result), f.Pos, "", 0);
            Push();
            return;
        }

        _all.Remove(f.Id);
        var (item, n) = f.Kind == "dig" ? Dig() : (f.Item, 1);
        G.Loot.AddItem(id, item, n);
        if (f.Kind is "bug" or "dig") G.Pets.Count(id, f.Kind);
        if (f.Kind == "lost") G.Events.Found(item);
        RpcId(id, nameof(Result), f.Pos, item, n);
        Push();
        GD.Print($"found {f.Kind} {item} x{n} by {id}");
    }

    /// Host: what a dig spot hides.
    (string, int) Dig()
    {
        var r = _rng.Randf();
        if (r < 0.35f) return (Fossils[_rng.RandiRange(0, Fossils.Length - 1)], 1);
        if (r < 0.6f) return ("coin", _rng.RandiRange(2, 8) * 10);
        if (r < 0.75f && Crop.All.Where(c => c.Season == G.Sky.Season).ToList() is { Count: > 0 } crops)
            return (crops[_rng.RandiRange(0, crops.Count - 1)].Seeds, 2);
        if (r < 0.9f) return (_rng.Randf() < 0.5f ? "copper_ore" : "stone", 2);
        return ("boot", 1);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Result(Vector3 at, string item, int n)
    {
        if (item == "")
        {
            G.Chat.Add(L.T("Find_GotAway"), Toon.Ink.Lightened(0.5f));
            return;
        }

        Fx.Stars(G, at + Vector3.Up * 0.5f, Toon.Butter);
        G.NearestPlayer(at)?.Chibi.Hop();
        Fx.Number(G, at + Vector3.Up * 1.6f, n > 1 ? $"+{ItemDef.Get(item)?.Name} x{n}" : $"+{ItemDef.Get(item)?.Name}", Toon.Butter);
        Audio.PlayAt(at, item == "coin" ? "coins" : "catch");
    }

    // ---------- sync and views ----------

    /// Host: send each player the finds in the level they are in (after changes, level loads and joins).
    public void Push()
    {
        foreach (var id in G.Roster.Keys)
        {
            var here = _all.Values.Where(f => f.Level == G.LevelOf(id)).ToList();
            RpcId(id, nameof(SetFinds), here.Select(f => f.Id).ToArray(), here.Select(f => f.Kind).ToArray(),
                here.Select(f => f.Item).ToArray(), here.Select(f => f.Pos).ToArray());
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SetFinds(int[] ids, string[] kinds, string[] items, Vector3[] pos)
    {
        _here.Clear();
        for (var i = 0; i < ids.Length; i++) _here[ids[i]] = new Find(ids[i], kinds[i], items[i], "", pos[i]);
        foreach (var gone in _views.Keys.Except(ids).ToList())
        {
            _views[gone].QueueFree();
            _views.Remove(gone);
        }

        foreach (var f in _here.Values)
        {
            if (_views.TryGetValue(f.Id, out var old))
            {
                old.SetMeta("home", f.Pos); // a bug that got away flutters off to its new spot
                continue;
            }

            var v = Build(f);
            v.SetMeta("home", f.Pos);
            v.Position = f.Pos;
            G.World.AddChild(v);
            _views[f.Id] = v;
        }
    }

    /// Level changed: the old level's views go away (the host sends the new level's next).
    public void ClearViews()
    {
        foreach (var v in _views.Values) v.QueueFree();
        _views.Clear();
        _here.Clear();
    }

    static Node3D Build(Find f)
    {
        var v = new Node3D();
        v.SetMeta("kind", f.Kind);
        var c = ItemDef.Get(f.Item)?.Color ?? Toon.Butter;
        switch (f.Kind)
        {
            case "bug":
                Toon.Add(v, new SphereMesh { Radius = 0.06f, Height = 0.16f, RadialSegments = 6, Rings = 3 }, Toon.Ink, Vector3.Zero);
                foreach (var s in new[] { -1, 1 })
                    Toon.Add(v, new SphereMesh { Radius = 0.1f, Height = 0.03f, RadialSegments = 8, Rings = 2 }, c,
                        new Vector3(s * 0.09f, 0.02f, 0), false).Name = s < 0 ? "WingL" : "WingR";
                if (f.Item is "firefly" or "moth") v.AddChild(new OmniLight3D { LightColor = c, LightEnergy = 0.6f, OmniRange = 1.5f });
                break;
            case "dig": // a little mound with a sparkle above it
                Toon.Add(v, new SphereMesh { Radius = 0.35f, Height = 0.25f, RadialSegments = 8, Rings = 3 }, new Color("#c9a27e"), Vector3.Up * 0.02f, false);
                Toon.Add(v, new PrismMesh { Size = new Vector3(0.16f, 0.2f, 0.04f) }, Toon.Butter.Lightened(0.3f), Vector3.Up * 0.5f, false).Name = "Sparkle";
                break;
            case "shell": // flat on the ground, a glint now and then; valley finds glow a little
                if (f.Item is "moonpetal" or "glowcap" or "moonstone") v.AddChild(new OmniLight3D { LightColor = c, LightEnergy = 0.5f, OmniRange = 1.4f, Position = Vector3.Up * 0.3f });
                Toon.Add(v, new SphereMesh { Radius = 0.16f, Height = 0.1f, RadialSegments = 10, Rings = 4 }, c, Vector3.Up * 0.04f)
                    .Scale = new Vector3(1, 1, f.Item is "starfish" or "sand_dollar" ? 1 : 0.7f);
                Toon.Add(v, new PrismMesh { Size = new Vector3(0.1f, 0.14f, 0.03f) }, Toon.Cream, Vector3.Up * 0.35f, false).Name = "Sparkle";
                break;
            case "egg":
                Toon.Add(v, new SphereMesh { Radius = 0.14f, Height = 0.36f, RadialSegments = 8, Rings = 4 },
                    new[] { Toon.Mint, Toon.Pink, Toon.Sky, Toon.Butter }[f.Id % 4], Vector3.Up * 0.18f);
                break;
            default: // a lost thing, glinting
                Toon.Add(v, new BoxMesh { Size = new Vector3(0.3f, 0.2f, 0.3f) }, c, Vector3.Up * 0.12f);
                Toon.Add(v, new PrismMesh { Size = new Vector3(0.14f, 0.18f, 0.04f) }, Toon.Butter.Lightened(0.3f), Vector3.Up * 0.5f, false).Name = "Sparkle";
                break;
        }

        return v;
    }

    /// Bugs flutter around their spot; sparkles turn.
    static void Animate(int id, Node3D v)
    {
        var t = Time.GetTicksMsec() / 1000f + id * 1.7f;
        if ((string)v.GetMeta("kind") == "bug")
        {
            var home = (Vector3)v.GetMeta("home");
            var target = home + new Vector3(Mathf.Sin(t * 0.9f) * 0.8f, 0.8f + Mathf.Sin(t * 2.3f) * 0.25f, Mathf.Cos(t * 0.7f) * 0.8f);
            v.Position = v.Position.Lerp(target, 0.05f);
            foreach (var w in new[] { "WingL", "WingR" })
                if (v.GetNodeOrNull<Node3D>(w) is { } wing) wing.Rotation = new Vector3(0, 0, Mathf.Sin(t * 30) * 0.6f * (w == "WingL" ? 1 : -1));
        }
        else if (v.GetNodeOrNull<Node3D>("Sparkle") is { } s) s.Rotation = new Vector3(0, t * 2, 0);
    }
}
