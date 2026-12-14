using Godot;

namespace ByteRPG;

public partial class Main : Node3D
{
    public override void _Ready()
    {
        GD.Print("ByteRPG ready");
        AddChild(new World());
        for (var i = 0; i < 3; i++)
            AddChild(new Chibi(Toon.PlayerColors[i * 2]) { Position = World.Spawn + new Vector3((i - 1) * 1.6f, 0, 0), RotationDegrees = new Vector3(0, 180, 0) });
        var cam = new Camera3D { Position = new Vector3(0, 13, 20), Fov = 45 };
        AddChild(cam);
        cam.LookAt(new Vector3(0, 0, -1));
        MaybeScreenshot();
    }

    /// `-- --shot out.png` saves one frame and quits; used to check visuals from the command line.
    async void MaybeScreenshot()
    {
        var args = OS.GetCmdlineUserArgs();
        var i = System.Array.IndexOf(args, "--shot");
        if (i < 0 || i + 1 >= args.Length) return;
        await ToSignal(GetTree().CreateTimer(1.5), SceneTreeTimer.SignalName.Timeout);
        GetViewport().GetTexture().GetImage().SavePng(args[i + 1]);
        GetTree().Quit();
    }
}
