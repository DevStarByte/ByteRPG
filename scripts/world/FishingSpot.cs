using Godot;

namespace ByteRPG;

/// A little pond. Stand at the edge and press F to fish.
[Tool, GlobalClass]
public partial class FishingSpot : Prop
{
    public const float Range = 3.2f;

    protected override void Build(Node3D g)
    {
        AddToGroup("fishing_spot");
        Toon.Add(g, new CylinderMesh { TopRadius = 1.9f, BottomRadius = 1.9f, Height = 0.12f, RadialSegments = 32 }, Toon.Cream, new Vector3(0, 0.06f, 0));
        Toon.Add(g, new CylinderMesh { TopRadius = 1.6f, BottomRadius = 1.6f, Height = 0.05f, RadialSegments = 32 }, new Color("#8fc8ff"), new Vector3(0, 0.13f, 0), false);
        foreach (var (x, z) in new[] { (0.6f, -0.4f), (-0.5f, 0.5f) }) // lily pads
            Toon.Add(g, new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.22f, Height = 0.02f, RadialSegments = 12 }, new Color("#7fd6a0"), new Vector3(x, 0.17f, z), false);
        Solid(g, new CylinderShape3D { Radius = 1.6f, Height = 1 }, Vector3.Up * 0.5f);
    }
}
