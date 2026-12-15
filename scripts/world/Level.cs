using Godot;

namespace ByteRPG;

/// Root script of every level in levels/. A level needs an "Environment" (WorldEnvironment), a "Sun"
/// (DirectionalLight3D) and a "Spawn" (Marker3D); a "BossSpawn" (Marker3D) adds the King Slime.
/// Press F6 on a level in the editor to play it solo. Tune enemies with the exported values below.
public partial class Level : Node3D
{
    [Export] public string Title = "";
    [Export(PropertyHint.Range, "0.5,5,0.1")] public float Difficulty = 1;  // slime HP, damage and XP multiplier
    [Export(PropertyHint.Range, "0,30,1")] public int SlimeCount = 10;
    [Export] public bool Indoor;                                             // no day/night or weather
    [Export] public string Music = "";                                       // song name (see Audio); empty = from the file name

    public override void _Ready()
    {
        if (GetTree().CurrentScene != this) return; // loaded inside a game by World: nothing to do
        // run on its own (F6): boot the real game, solo, in this level
        Main.StartLevel = SceneFilePath;
        GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, "res://scenes/Main.tscn");
    }
}
