using Godot;

namespace ByteRPG;

public partial class Main : Node3D
{
    public override void _Ready()
    {
        GD.Print("ByteRPG ready");
        AddEnvironment();
        Toon.Add(this, new PlaneMesh { Size = new Vector2(40, 40) }, Toon.Grass, Vector3.Zero, false);
        for (var i = 0; i < 3; i++)
            AddChild(new Chibi(Toon.PlayerColors[i * 2]) { Position = new Vector3((i - 1) * 1.6f, 0, 0), RotationDegrees = new Vector3(0, 180 + (i - 1) * 20, 0) });
        var cam = new Camera3D { Position = new Vector3(0, 2.6f, 4.5f), Fov = 40 };
        AddChild(cam);
        cam.LookAt(new Vector3(0, 0.8f, 0));
        MaybeScreenshot();
    }

    void AddEnvironment()
    {
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color("#cfe8ff"),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color("#b9a8e0"),
            AmbientLightEnergy = 0.55f,
        };
        AddChild(new WorldEnvironment { Environment = env });
        var sun = new DirectionalLight3D { ShadowEnabled = true, LightColor = new Color("#fff4e0"), LightEnergy = 1.1f };
        AddChild(sun);
        sun.RotationDegrees = new Vector3(-50, -35, 0);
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
