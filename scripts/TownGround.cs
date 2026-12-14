using Godot;

namespace ByteRPG;

[Tool, GlobalClass]
public partial class TownGround : Prop
{
    [Export] public float Edge { get => _edge; set { _edge = value; Rebuild(); } }
    float _edge = World.Edge;

    protected override void Build(Node3D g)
    {
        Toon.Add(g, new PlaneMesh { Size = new Vector2(120, 120) }, Toon.Grass, Vector3.Zero, false);
        var floor = new StaticBody3D();
        floor.AddChild(new CollisionShape3D { Shape = new WorldBoundaryShape3D() });
        g.AddChild(floor);
        Toon.Add(g, new CylinderMesh { TopRadius = 5, BottomRadius = 5, Height = 0.04f, RadialSegments = 16 }, Toon.Path, new Vector3(0, 0.02f, 0), false);
        Toon.Add(g, new BoxMesh { Size = new Vector3(2.4f, 0.03f, Edge * 2) }, Toon.Path, new Vector3(0, 0.015f, 0), false);
        Toon.Add(g, new BoxMesh { Size = new Vector3(Edge * 2, 0.03f, 2.4f) }, Toon.Path, new Vector3(0, 0.015f, 0), false);
        foreach (var (pos, rotated) in new[] { (new Vector3(Edge, 3, 0), true), (new Vector3(-Edge, 3, 0), true), (new Vector3(0, 3, Edge), false), (new Vector3(0, 3, -Edge), false) })
            Solid(g, new BoxShape3D { Size = rotated ? new Vector3(1, 6, Edge * 2) : new Vector3(Edge * 2, 6, 1) }, pos);
    }
}
