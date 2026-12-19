using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Holds the level scenes (scenes/levels/*.tscn, edit them in the Godot editor). Players can each be in a different level:
/// every level has its own spot in space (Origin), Gap apart, so levels never touch. A client loads only the level
/// it is in; the host keeps every level a player is in loaded (hidden unless it is the host's own) and runs them all.
public partial class World : Node3D
{
    public const float Edge = 26, Gap = 1000;
    public static string LevelPath = "res://scenes/levels/Town.tscn"; // level a session starts in

    // Town stays at the origin, so house rooms and old saves keep their positions
    static readonly string[] Slots =
    {
        "res://scenes/levels/Town.tscn", "res://scenes/levels/Farm.tscn", "res://scenes/levels/Lane.tscn", "res://scenes/levels/Meadow.tscn",
        "res://scenes/levels/Forest.tscn", "res://scenes/levels/Cave.tscn", "res://scenes/levels/Mine.tscn", "res://scenes/levels/Snowfield.tscn",
        Finds.Beach, Finds.Valley,
    };

    /// Where a level sits in space. Levels not in Slots get a spot from their name, the same on every peer.
    public static Vector3 Origin(string path)
    {
        var i = System.Array.IndexOf(Slots, path);
        if (i < 0) i = Slots.Length + path.Aggregate(0, (h, c) => (h * 31 + c) & 0xffff) % 64;
        return new Vector3(i * Gap, 0, 0);
    }

    /// My own level (the local player's): what this screen shows.
    public string Current = "";
    public Level? Level;
    public Vector3 Spawn;
    public Vector3? BossSpawn;
    public Godot.Environment Env = null!;
    public DirectionalLight3D Sun = null!;
    readonly Dictionary<string, Node3D> _loaded = new();
    readonly WorldEnvironment _env = new() { Name = "Environment" };

    public IEnumerable<string> Loaded => _loaded.Keys;
    public bool Has(string path) => _loaded.ContainsKey(path);
    public Level? LevelNode(string path) => _loaded.GetValueOrDefault(path) as Level;

    /// The loaded level a position is in ("" if none here).
    public string At(Vector3 pos) => _loaded.Keys.FirstOrDefault(k => Mathf.Abs(pos.X - Origin(k).X) < Gap / 2) ?? "";

    public Vector3 SpawnOf(string path) => _loaded.GetValueOrDefault(path)?.GetNodeOrNull<Node3D>("Spawn")?.GlobalPosition ?? Origin(path);
    public Vector3? BossSpawnOf(string path) => _loaded.GetValueOrDefault(path)?.GetNodeOrNull<Node3D>("BossSpawn")?.GlobalPosition;

    public override void _Ready()
    {
        AddChild(_env);
        Load(LevelPath);
    }

    /// Load a level if it isn't yet (hidden unless it is mine). True if it was just loaded.
    public bool Ensure(string path)
    {
        if (_loaded.ContainsKey(path)) return false;
        var s = GD.Load<PackedScene>(path).Instantiate<Node3D>();
        s.Position = Origin(path);
        s.Visible = path == Current;
        // one WorldEnvironment for the whole game (ours); each level's Environment is kept for when it's shown
        var we = s.GetNode<WorldEnvironment>("Environment");
        var env = we.Environment;
        s.SetMeta("env", env);
        s.RemoveChild(we);
        we.Free();
        // soft look for every level: gentle glow and softer shadow edges (ambient occlusion follows the Shadows setting)
        env.GlowEnabled = true;
        env.GlowIntensity = 0.35f;
        env.GlowBloom = 0.05f;
        env.GlowHdrThreshold = 0.9f;
        env.AdjustmentEnabled = true; // richer pastels: a bit more color and contrast than the raw palette
        env.AdjustmentSaturation = 1.25f;
        env.AdjustmentContrast = 1.08f;
        s.GetNode<DirectionalLight3D>("Sun").ShadowBlur = 2;
        _loaded[path] = s; // before AddChild, so its nodes' _Ready already know which level they are in (At)
        AddChild(s);
        Settings.ApplyShadows(GetTree());
        GD.Print($"level loaded: {path}");
        return true;
    }

    /// Host: nobody is in this level any more (force: even my own, which Load brings back right away).
    public void Unload(string path, bool force = false)
    {
        if (path == Current && !force || !_loaded.Remove(path, out var s)) return;
        RemoveChild(s);
        s.QueueFree();
        GD.Print($"level unloaded: {path}");
    }

    /// Everyone: my player is now in this level. Clients keep only it; the host keeps the others its players are in.
    public void Load(string path)
    {
        Ensure(path);
        Current = path;
        if (!Multiplayer.IsServer())
            foreach (var other in _loaded.Keys.Where(k => k != path).ToList()) Unload(other);
        foreach (var (k, n) in _loaded) n.Visible = k == path; // hidden levels' suns and lamps are off too
        var s = _loaded[path];
        Level = s as Level;
        Env = (Godot.Environment)s.GetMeta("env");
        _env.Environment = Env;
        Sun = s.GetNode<DirectionalLight3D>("Sun");
        Spawn = SpawnOf(path);
        BossSpawn = BossSpawnOf(path);
        Audio.MusicFor(Level, path);
        GD.Print($"level: {path}");
    }
}
