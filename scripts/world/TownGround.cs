using Godot;

namespace ByteRPG;

[Tool, GlobalClass]
public partial class TownGround : Prop
{
    [Export]
    public float Edge
    {
        get => _edge;
        set
        {
            _edge = value;
            Rebuild();
        }
    }

    [Export]
    public Color GroundColor
    {
        get => _color;
        set
        {
            _color = value;
            Rebuild();
        }
    }

    [Export]
    public bool Paths
    {
        get => _paths;
        set
        {
            _paths = value;
            Rebuild();
        }
    }

    float _edge = World.Edge;
    Color _color = Toon.Grass;
    bool _paths = true;

    /// Set by Sky: autumn browns the grass a little, winter covers it in snow; -1 (editor) = GroundColor as set.
    public static int Season = -1;

    protected override void Build(Node3D g)
    {
        AddToGroup("seasonal");
        var season = GetParentOrNull<Level>()?.Indoor == true ? -1 : Season; // caves have no weather
        var ground = season == 2 ? GroundColor.Lerp(new Color("#e3cf8a"), 0.35f) :
            season == 3 ? GroundColor.Lerp(new Color("#f1f5ff"), 0.75f) : GroundColor;
        Toon.Add(g, new PlaneMesh { Size = new Vector2(120, 120) }, ground, Vector3.Zero, false)
            .MaterialOverride = Toon.Ground(ground);
        var floor = new StaticBody3D();
        floor.AddChild(new CollisionShape3D { Shape = new WorldBoundaryShape3D() });
        g.AddChild(floor);
        if (Paths)
        {
            Toon.Add(g, new CylinderMesh { TopRadius = 5, BottomRadius = 5, Height = 0.04f, RadialSegments = 48 },
                Toon.Path, new Vector3(0, 0.02f, 0), false);
            Toon.Add(g, new BoxMesh { Size = new Vector3(2.4f, 0.03f, Edge * 2) }, Toon.Path, new Vector3(0, 0.015f, 0),
                false);
            Toon.Add(g, new BoxMesh { Size = new Vector3(Edge * 2, 0.03f, 2.4f) }, Toon.Path, new Vector3(0, 0.015f, 0),
                false);
        }

        Decorate(g, ground, GetParentOrNull<Level>()?.Indoor == true);

        foreach (var (pos, rotated) in new[]
                 {
                     (new Vector3(Edge, 3, 0), true), (new Vector3(-Edge, 3, 0), true),
                     (new Vector3(0, 3, Edge), false), (new Vector3(0, 3, -Edge), false)
                 })
            Solid(g, new BoxShape3D { Size = rotated ? new Vector3(1, 6, Edge * 2) : new Vector3(Edge * 2, 6, 1) },
                pos);
    }

    /// Looks only, no colliders: soft color patches, grass tufts (pebbles indoors), flowers and a ring of hills
    /// (rock walls indoors) just past the invisible walls. Seeded by the level's name so every player sees the same.
    void Decorate(Node3D g, Color ground, bool indoor)
    {
        var rng = new RandomNumberGenerator { Seed = (uint)GD.Hash(GetParent()?.Name ?? "") };
        var snowy = ground.S < 0.15f && ground.V > 0.85f; // white, not just bright: pale meadow green is bright too
        float R(float a, float b) => rng.RandfRange(a, b);
        bool OnPath(float x, float z) => Paths && (x * x + z * z < 30 || Mathf.Abs(x) < 1.5f || Mathf.Abs(z) < 1.5f);

        for (var i = 0; i < 16; i++)
        {
            var r = R(2.5f, 6);
            Toon.Add(g, new CylinderMesh { TopRadius = r, BottomRadius = r, Height = 0.001f, RadialSegments = 24 },
                i % 2 == 0 ? ground.Lightened(0.07f) : ground.Darkened(0.05f),
                new Vector3(R(-Edge, Edge), 0.004f + i * 0.0003f, R(-Edge, Edge)), false);
        }

        // ground detail, one MultiMesh per color
        var tuft = indoor || snowy
            ? (PrimitiveMesh)new SphereMesh { Radius = 0.14f, Height = 0.12f, RadialSegments = 5, Rings = 2 }
            : new CylinderMesh { TopRadius = 0, BottomRadius = 0.035f, Height = 0.4f, RadialSegments = 3 };
        var dark = ground.Darkened(indoor ? 0.25f : 0.14f);
        Scatter(g, tuft, dark, 260, 5, rng, OnPath);
        Scatter(g, (PrimitiveMesh)tuft.Duplicate(), snowy ? ground.Darkened(0.06f) : ground.Lightened(0.12f), 160, 4,
            rng, OnPath);
        if (!indoor && !snowy && Season != 3)
            foreach (var c in new[] { Toon.Pink, Toon.Butter, Toon.Lilac, Toon.Cream })
                Scatter(g, new SphereMesh { Radius = 0.07f, Height = 0.14f, RadialSegments = 5, Rings = 2 }, c, 30, 1,
                    rng, OnPath, 0.12f);

        // border ring: hills (or rock walls) along all four sides, outside the walls at Edge
        for (var side = 0; side < 4; side++)
        for (var t = -Edge - 6; t <= Edge + 6; t += R(2.5f, 4))
        {
            if (Paths && Mathf.Abs(t) < 2) continue; // leave the town's path ends open
            var size = R(2.5f, 4.5f);
            var off = Edge + size * 0.7f + R(0, 2);
            var pos = side switch
            {
                0 => new Vector3(t, 0, off), 1 => new Vector3(t, 0, -off), 2 => new Vector3(off, 0, t),
                _ => new Vector3(-off, 0, t)
            };
            if (indoor)
                Toon.Add(g, new CylinderMesh
                    {
                        TopRadius = size * 0.5f, BottomRadius = size, Height = size * R(1.2f, 2),
                        RadialSegments = 6
                    }, ground.Darkened(R(0.15f, 0.35f)), pos + Vector3.Up * size * 0.6f)
                    .RotationDegrees = new Vector3(0, R(0, 60), 0);
            else
                Toon.Add(g, new SphereMesh { Radius = size, Height = size * R(1.1f, 1.6f), RadialSegments = 14, Rings = 7 },
                    ground.Darkened(R(0.06f, 0.18f)), pos);
        }
    }

    void Scatter(Node3D g, PrimitiveMesh mesh, Color c, int clusters, int per, RandomNumberGenerator rng,
        System.Func<float, float, bool> skip, float y = 0)
    {
        mesh.Material = Toon.Mat(c, false);
        var mm = new MultiMesh
            { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = clusters * per };
        var n = 0;
        for (var i = 0; i < clusters; i++)
        {
            float x = rng.RandfRange(-Edge, Edge), z = rng.RandfRange(-Edge, Edge);
            if (skip(x, z)) continue;
            for (var j = 0; j < per; j++)
            {
                var basis = new Basis(Vector3.Up, rng.RandfRange(0, Mathf.Tau))
                    .Rotated(Vector3.Right, rng.RandfRange(-0.5f, 0.5f)).Scaled(Vector3.One * rng.RandfRange(0.7f, 1.3f));
                mm.SetInstanceTransform(n++, new Transform3D(basis,
                    new Vector3(x + rng.RandfRange(-0.2f, 0.2f), y + 0.1f, z + rng.RandfRange(-0.2f, 0.2f))));
            }
        }

        mm.VisibleInstanceCount = n;
        g.AddChild(new MultiMeshInstance3D { Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }
}