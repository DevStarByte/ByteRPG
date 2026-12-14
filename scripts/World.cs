using Godot;

namespace ByteRPG;

/// The starting town, built from primitives. Fixed seed so every co-op peer builds the identical layout.
public partial class World : Node3D
{
    public const float Edge = 26;
    public static readonly Vector3 Spawn = new(0, 0, 6);
    public Godot.Environment Env = null!;
    public DirectionalLight3D Sun = null!;

    public override void _Ready()
    {
        var rng = new RandomNumberGenerator { Seed = 1234 };
        AddEnvironment();
        Ground();
        Fountain();
        House(new Vector3(-9, 0, -8), 30, Toon.Cream, Toon.Pink);
        House(new Vector3(0, 0, -12), 0, Toon.Peach, Toon.Sky);
        House(new Vector3(9, 0, -8), -30, Toon.Lilac, Toon.Mint);
        House(new Vector3(-11, 0, 5), 80, Toon.Butter, Toon.Lilac);
        House(new Vector3(11, 0, 5), -80, Toon.Mint, Toon.Peach);
        for (var i = 0; i < 40; i++)
        {
            // ring of trees around the town, keeping the plaza and paths clear
            var a = rng.RandfRange(0, Mathf.Tau);
            var r = rng.RandfRange(15, Edge - 1);
            var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            if (Mathf.Abs(p.X) < 2.5f || Mathf.Abs(p.Z) < 2.5f) continue;
            Tree(p, rng.Randf() < 0.3f, rng.RandfRange(0.8f, 1.3f));
        }
        foreach (var (pos, rot) in new[] { (new Vector3(Edge, 0, 0), 90f), (new Vector3(-Edge, 0, 0), 90f), (new Vector3(0, 0, Edge), 0f), (new Vector3(0, 0, -Edge), 0f) })
            Solid(new BoxShape3D { Size = new Vector3(Edge * 2, 6, 1) }, pos + Vector3.Up * 3, rot);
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
            FogEnabled = true,
            FogLightColor = new Color("#e6f0ff"),
            FogDensity = 0.004f,
        };
        AddChild(new WorldEnvironment { Environment = Env = env });
        var sun = Sun = new DirectionalLight3D { ShadowEnabled = true, LightColor = new Color("#fff4e0"), LightEnergy = 1.1f, DirectionalShadowMaxDistance = 40 };
        AddChild(sun);
        sun.RotationDegrees = new Vector3(-50, -35, 0);
    }

    void Ground()
    {
        Toon.Add(this, new PlaneMesh { Size = new Vector2(120, 120) }, Toon.Grass, Vector3.Zero, false);
        var body = new StaticBody3D();
        body.AddChild(new CollisionShape3D { Shape = new WorldBoundaryShape3D() });
        AddChild(body);
        Toon.Add(this, new CylinderMesh { TopRadius = 5, BottomRadius = 5, Height = 0.04f, RadialSegments = 16 }, Toon.Path, new Vector3(0, 0.02f, 0), false);
        Toon.Add(this, new BoxMesh { Size = new Vector3(2.4f, 0.03f, Edge * 2) }, Toon.Path, new Vector3(0, 0.015f, 0), false);
        Toon.Add(this, new BoxMesh { Size = new Vector3(Edge * 2, 0.03f, 2.4f) }, Toon.Path, new Vector3(0, 0.015f, 0), false);
    }

    void Fountain()
    {
        Cyl(1.8f, 0.5f, Toon.Cream, Vector3.Zero, true);
        Toon.Add(this, new CylinderMesh { TopRadius = 1.55f, BottomRadius = 1.55f, Height = 0.05f, RadialSegments = 14 }, Toon.Sky, new Vector3(0, 0.5f, 0), false);
        Cyl(0.25f, 1.4f, Toon.Cream, new Vector3(0, 0.5f, 0), false);
        Cyl(0.7f, 0.2f, Toon.Cream, new Vector3(0, 1.7f, 0), false);
        Toon.Add(this, new SphereMesh { Radius = 0.35f, Height = 0.7f, RadialSegments = 10, Rings = 5 }, Toon.Sky, new Vector3(0, 2.05f, 0));
    }

    /// Cylinder standing on y=pos.y; solid=true adds a collider.
    void Cyl(float r, float h, Color c, Vector3 pos, bool solid)
    {
        Toon.Add(this, new CylinderMesh { TopRadius = r, BottomRadius = r, Height = h, RadialSegments = 14 }, c, pos + Vector3.Up * h / 2);
        if (solid) Solid(new CylinderShape3D { Radius = r, Height = h + 2 }, pos + Vector3.Up * (h + 2) / 2, 0);
    }

    void House(Vector3 pos, float rotY, Color wall, Color roof)
    {
        var h = new Node3D { Position = pos, RotationDegrees = new Vector3(0, rotY, 0) };
        AddChild(h);
        Toon.Add(h, new BoxMesh { Size = new Vector3(3.6f, 2.4f, 3.2f) }, wall, new Vector3(0, 1.2f, 0));
        Toon.Add(h, new PrismMesh { Size = new Vector3(4.2f, 1.6f, 3.8f) }, roof, new Vector3(0, 3.2f, 0));
        Toon.Add(h, new BoxMesh { Size = new Vector3(0.9f, 1.4f, 0.1f) }, roof.Darkened(0.35f), new Vector3(0, 0.7f, 1.62f));
        foreach (var s in new[] { -1, 1 })
            Toon.Add(h, new BoxMesh { Size = new Vector3(0.7f, 0.6f, 0.1f) }, Toon.Sky, new Vector3(s * 1.15f, 1.5f, 1.62f));
        Toon.Add(h, new BoxMesh { Size = new Vector3(0.45f, 1.0f, 0.45f) }, roof.Darkened(0.2f), new Vector3(1.0f, 3.9f, -0.6f));
        var body = new StaticBody3D();
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(3.6f, 4, 3.2f) }, Position = Vector3.Up * 2 });
        h.AddChild(body);
    }

    void Tree(Vector3 pos, bool blossom, float s)
    {
        Toon.Add(this, new CylinderMesh { TopRadius = 0.18f * s, BottomRadius = 0.26f * s, Height = 1.4f * s, RadialSegments = 6 }, new Color("#c9a27e"), pos + Vector3.Up * 0.7f * s);
        var leaf = blossom ? new Color("#ffc0db") : new Color("#7fd6a0");
        // crown in its own node so the camera can hide it when it blocks the view
        var crown = new Node3D { Position = pos };
        AddChild(crown);
        Toon.Add(crown, new SphereMesh { Radius = 0.95f * s, Height = 1.7f * s, RadialSegments = 7, Rings = 4 }, leaf, Vector3.Up * 2.0f * s);
        Toon.Add(crown, new SphereMesh { Radius = 0.6f * s, Height = 1.1f * s, RadialSegments = 7, Rings = 4 }, leaf.Lightened(0.15f), new Vector3(0.3f, 2.7f, 0.2f) * s);
        var sensor = new StaticBody3D { Position = Vector3.Up * 2.2f * s, CollisionLayer = FollowCam.CameraLayer, CollisionMask = 0 };
        sensor.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 1.1f * s } });
        crown.AddChild(sensor);
        Solid(new CylinderShape3D { Radius = 0.35f * s, Height = 3 }, pos + Vector3.Up * 1.5f, 0);
    }

    void Solid(Shape3D shape, Vector3 pos, float rotY, uint layer = FollowCam.WorldLayer)
    {
        var body = new StaticBody3D { Position = pos, RotationDegrees = new Vector3(0, rotY, 0), CollisionLayer = layer, CollisionMask = 0 };
        body.AddChild(new CollisionShape3D { Shape = shape });
        AddChild(body);
    }
}
