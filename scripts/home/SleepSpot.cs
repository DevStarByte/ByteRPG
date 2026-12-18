using System.Linq;
using Godot;

namespace Bytebloom;

/// A bed anyone can sleep in (the farm cabin, the inn). Placed bed furniture works too: Home tags those "bed".
[Tool, GlobalClass]
public partial class SleepSpot : Prop
{
    [Export]
    public Color Blanket
    {
        get => _blanket;
        set
        {
            _blanket = value;
            Rebuild();
        }
    }

    Color _blanket = Toon.Lilac;

    protected override void Build(Node3D g)
    {
        AddToGroup("bed");
        Toon.Add(g, new BoxMesh { Size = new Vector3(1.1f, 0.3f, 2.0f) }, Wood, Vector3.Up * 0.25f);
        foreach (var x in new[] { -0.5f, 0.5f }) // little round feet
        foreach (var z in new[] { -0.9f, 0.9f })
            Toon.Add(g, new CylinderMesh { TopRadius = 0.07f, BottomRadius = 0.06f, Height = 0.12f, RadialSegments = 10 },
                Wood.Darkened(0.2f), new Vector3(x, 0.06f, z));
        Toon.Add(g, new BoxMesh { Size = new Vector3(1.02f, 0.12f, 1.9f) }, Colors.White, new Vector3(0, 0.44f, 0)); // mattress
        Toon.Add(g, new BoxMesh { Size = new Vector3(1.06f, 0.1f, 1.35f) }, Blanket, new Vector3(0, 0.5f, 0.28f));
        Toon.Add(g, new BoxMesh { Size = new Vector3(1.06f, 0.11f, 0.12f) }, Blanket.Lightened(0.3f),
            new Vector3(0, 0.51f, -0.4f)); // folded edge
        Toon.Add(g, new CapsuleMesh { Radius = 0.12f, Height = 0.75f, RadialSegments = 12, Rings = 4 }, Colors.White,
            new Vector3(0, 0.58f, -0.72f)).Rotation = new Vector3(0, 0, Mathf.Pi / 2); // pillow
        // headboard with a rounded top
        Toon.Add(g, new BoxMesh { Size = new Vector3(1.1f, 0.6f, 0.12f) }, Wood.Darkened(0.15f), new Vector3(0, 0.5f, -1.0f));
        Toon.Add(g, new CylinderMesh { TopRadius = 0.55f, BottomRadius = 0.55f, Height = 0.12f, RadialSegments = 20 },
            Wood.Darkened(0.15f), new Vector3(0, 0.8f, -1.0f)).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
        Solid(g, new BoxShape3D { Size = new Vector3(1.1f, 0.6f, 2.0f) }, Vector3.Up * 0.3f);
    }
}

public static class Beds
{
    public const float Range = 2.0f;

    /// Going to bed is for the evening: from 6 pm until the morning.
    public static bool Bedtime(double time) => time >= 0.75 || time < Calendar.Morning;

    public static Node3D? Near(SceneTree tree, Vector3 at) => tree.GetNodesInGroup("bed").OfType<Node3D>()
        .Where(b => b.IsInsideTree() && !b.IsQueuedForDeletion() &&
                    (b.GlobalPosition with { Y = at.Y }).DistanceTo(at) < Range)
        .OrderBy(b => b.GlobalPosition.DistanceTo(at)).FirstOrDefault();
}