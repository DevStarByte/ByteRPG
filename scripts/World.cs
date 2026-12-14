using Godot;

namespace ByteRPG;

/// Loads the town scene (scenes/Town.tscn, edit it in the Godot editor) and exposes the pieces the game needs.
public partial class World : Node3D
{
    public const float Edge = 26;
    public static Vector3 Spawn = new(0, 0, 6);
    public Godot.Environment Env = null!;
    public DirectionalLight3D Sun = null!;

    public override void _Ready()
    {
        var town = GD.Load<PackedScene>("res://scenes/Town.tscn").Instantiate<Node3D>();
        AddChild(town);
        Env = town.GetNode<WorldEnvironment>("Environment").Environment;
        Sun = town.GetNode<DirectionalLight3D>("Sun");
        if (town.GetNodeOrNull<Node3D>("Spawn") is { } spawn) Spawn = spawn.GlobalPosition;
    }
}
