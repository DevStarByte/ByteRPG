using Godot;

namespace ByteRPG;

public partial class Main : Node3D
{
    public override void _Ready()
    {
        GD.Print("ByteRPG ready");
        AddEnvironment();
        Toon.Add(this, new PlaneMesh { Size = new Vector2(40, 40) }, Toon.Grass, Vector3.Zero, false);
        Toon.Add(this, new SphereMesh { Radius = 1, Height = 2 }, Toon.Pink, new Vector3(0, 1, 0));
        Toon.Add(this, new BoxMesh { Size = Vector3.One * 1.4f }, Toon.Sky, new Vector3(2.5f, 0.7f, -1));
        Toon.Add(this, new CylinderMesh { TopRadius = 0.6f, BottomRadius = 0.6f, Height = 1.6f }, Toon.Butter, new Vector3(-2.5f, 0.8f, -0.5f));
        var cam = new Camera3D { Position = new Vector3(0, 5, 8), Fov = 45 };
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
