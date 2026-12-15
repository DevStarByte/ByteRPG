using Godot;

namespace ByteRPG;

/// Holds the current level scene (levels/*.tscn, edit them in the Godot editor) and swaps it when the party travels.
public partial class World : Node3D
{
    public const float Edge = 26;
    public static string LevelPath = "res://levels/Town.tscn"; // level a session starts in
    public static Vector3 Spawn = new(0, 0, 6);
    public string Current = "";
    public Level? Level;
    public Vector3? BossSpawn;
    public Godot.Environment Env = null!;
    public DirectionalLight3D Sun = null!;
    Node3D? _scene;

    public override void _Ready() => Load(LevelPath);

    public void Load(string path)
    {
        if (_scene != null)
        {
            RemoveChild(_scene);
            _scene.QueueFree();
        }

        _scene = GD.Load<PackedScene>(path).Instantiate<Node3D>();
        AddChild(_scene);
        Current = path;
        Level = _scene as Level;
        Env = _scene.GetNode<WorldEnvironment>("Environment").Environment;
        Sun = _scene.GetNode<DirectionalLight3D>("Sun");
        Spawn = _scene.GetNodeOrNull<Node3D>("Spawn")?.GlobalPosition ?? Vector3.Zero;
        BossSpawn = _scene.GetNodeOrNull<Node3D>("BossSpawn")?.GlobalPosition;
        Settings.ApplyShadows(GetTree());
        // soft look for every level: gentle glow and softer shadow edges (ambient occlusion follows the Shadows setting)
        Env.GlowEnabled = true;
        Env.GlowIntensity = 0.35f;
        Env.GlowBloom = 0.05f;
        Env.GlowHdrThreshold = 0.9f;
        Sun.ShadowBlur = 2;
        Env.AdjustmentEnabled = true; // richer pastels: a bit more color and contrast than the raw palette
        Env.AdjustmentSaturation = 1.25f;
        Env.AdjustmentContrast = 1.08f;
        Audio.MusicFor(Level, path);
        GD.Print($"level: {path}");
    }
}
