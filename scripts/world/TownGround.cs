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
        Toon.Add(g, new PlaneMesh { Size = new Vector2(120, 120) }, ground, Vector3.Zero, false);
        var floor = new StaticBody3D();
        floor.AddChild(new CollisionShape3D { Shape = new WorldBoundaryShape3D() });
        g.AddChild(floor);
        if (Paths)
        {
            Toon.Add(g, new CylinderMesh { TopRadius = 5, BottomRadius = 5, Height = 0.04f, RadialSegments = 16 },
                Toon.Path, new Vector3(0, 0.02f, 0), false);
            Toon.Add(g, new BoxMesh { Size = new Vector3(2.4f, 0.03f, Edge * 2) }, Toon.Path, new Vector3(0, 0.015f, 0),
                false);
            Toon.Add(g, new BoxMesh { Size = new Vector3(Edge * 2, 0.03f, 2.4f) }, Toon.Path, new Vector3(0, 0.015f, 0),
                false);
        }

        foreach (var (pos, rotated) in new[]
                 {
                     (new Vector3(Edge, 3, 0), true), (new Vector3(-Edge, 3, 0), true),
                     (new Vector3(0, 3, Edge), false), (new Vector3(0, 3, -Edge), false)
                 })
            Solid(g, new BoxShape3D { Size = rotated ? new Vector3(1, 6, Edge * 2) : new Vector3(Edge * 2, 6, 1) },
                pos);
    }
}