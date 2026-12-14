using Godot;

namespace ByteRPG;

/// Root script of every level in levels/. A level needs an "Environment" (WorldEnvironment), a "Sun"
/// (DirectionalLight3D) and a "Spawn" (Marker3D). Press F6 on a level in the editor to play it solo.
public partial class Level : Node3D
{
    public override void _Ready()
    {
        if (GetTree().CurrentScene != this) return; // loaded inside a game by World: nothing to do
        // run on its own (F6): boot the real game, solo, in this level
        Main.StartLevel = SceneFilePath;
        GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, "res://scenes/Main.tscn");
    }
}
