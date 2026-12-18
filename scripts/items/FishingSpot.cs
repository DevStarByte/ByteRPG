using System.Linq;
using Godot;

namespace Bytebloom;

/// A little pond. Stand at the edge and press F to fish.
[Tool, GlobalClass]
public partial class FishingSpot : Prop
{
    public const float Range = 3.2f, WaterRadius = 1.6f;

    /// Summer: the pond lets you in (no collider), and anyone inside it swims. Every peer works it out from positions.
    public static bool InWater(SceneTree tree, Vector3 at) => TownTree.Season == 1 &&
        tree.GetNodesInGroup("fishing_spot").OfType<Node3D>().Any(p => p.IsVisibleInTree() &&
            (p.GlobalPosition with { Y = 0 }).DistanceTo(at with { Y = 0 }) < WaterRadius - 0.25f);

    protected override void Build(Node3D g)
    {
        AddToGroup("fishing_spot");
        Toon.Add(g, new CylinderMesh { TopRadius = 1.9f, BottomRadius = 1.9f, Height = 0.12f, RadialSegments = 32 }, Toon.Cream, new Vector3(0, 0.06f, 0));
        Toon.Add(g, new CylinderMesh { TopRadius = 1.6f, BottomRadius = 1.6f, Height = 0.05f, RadialSegments = 32 }, new Color("#8fc8ff"), new Vector3(0, 0.13f, 0), false);
        foreach (var (x, z) in new[] { (0.6f, -0.4f), (-0.5f, 0.5f) }) // lily pads
            Toon.Add(g, new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.22f, Height = 0.02f, RadialSegments = 12 }, new Color("#7fd6a0"), new Vector3(x, 0.17f, z), false);
        AddToGroup("seasonal"); // the boat and swimming come and go with summer
        if (TownTree.Season == 1) Boat(g);
        else Solid(g, new CylinderShape3D { Radius = WaterRadius, Height = 1 }, Vector3.Up * 0.5f);
    }

    /// Summer: a little rowboat by the edge; F next to it sits you in it (Resting), and friends see you afloat.
    static void Boat(Node3D g)
    {
        // a body (no shape, so nothing to bump) keeps the boat when assets/props/FishingSpot.glb replaces the built meshes
        var boat = new StaticBody3D { Position = new Vector3(0.85f, 0.12f, 0), CollisionLayer = 0, CollisionMask = 0 };
        g.AddChild(boat);
        Toon.Add(boat, new CylinderMesh { TopRadius = 0.34f, BottomRadius = 0.22f, Height = 0.24f, RadialSegments = 16 }, Wood, Vector3.Up * 0.1f)
            .Scale = new Vector3(1, 1, 1.9f);
        Toon.Add(boat, new CylinderMesh { TopRadius = 0.28f, BottomRadius = 0.28f, Height = 0.02f, RadialSegments = 16 }, Wood.Darkened(0.3f),
            Vector3.Up * 0.215f, false).Scale = new Vector3(1, 1, 1.9f);
        Toon.Add(boat, new BoxMesh { Size = new Vector3(0.6f, 0.05f, 0.16f) }, Wood.Lightened(0.1f), new Vector3(0, 0.24f, 0.12f));
        foreach (var s in new[] { -1, 1 }) // oars resting on the sides
            Toon.Add(boat, new BoxMesh { Size = new Vector3(0.05f, 0.04f, 0.8f) }, Wood.Darkened(0.15f), new Vector3(s * 0.36f, 0.24f, 0))
                .Rotation = new Vector3(0, s * 0.3f, 0);
        var seat = new Node3D { Position = new Vector3(0, 0, 0.12f) };
        seat.SetMeta("height", 0.2f);
        seat.AddToGroup("seat");
        boat.AddChild(seat);
    }
}
