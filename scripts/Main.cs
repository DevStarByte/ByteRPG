using Godot;

namespace ByteRPG;

public partial class Main : Node3D
{
    public override void _Ready()
    {
        GD.Print("ByteRPG ready");
        Inputs.Setup();
        AddChild(new World());
        var cam = new FollowCam();
        var player = new Player { Position = World.Spawn, Cam = cam };
        AddChild(player);
        AddChild(cam);
        cam.Target = player;
        cam.GlobalPosition = player.GlobalPosition;
        DebugArgs(player);
    }

    /// Debug flags after `--`: `--walk` holds forward, `--shot out.png` saves a frame after 1.5s and quits.
    async void DebugArgs(Player player)
    {
        var args = OS.GetCmdlineUserArgs();
        if (System.Array.IndexOf(args, "--walk") >= 0) Input.ActionPress("move_forward");
        var i = System.Array.IndexOf(args, "--shot");
        if (i < 0 || i + 1 >= args.Length) return;
        var start = player.GlobalPosition;
        await ToSignal(GetTree().CreateTimer(1.5), SceneTreeTimer.SignalName.Timeout);
        GD.Print($"moved {start} -> {player.GlobalPosition}");
        GetViewport().GetTexture().GetImage().SavePng(args[i + 1]);
        GetTree().Quit();
    }
}
