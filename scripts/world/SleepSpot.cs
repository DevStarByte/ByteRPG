using System.Linq;
using Godot;

namespace ByteRPG;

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
        var wood = new Color("#c9a27e");
        Toon.Add(g, new BoxMesh { Size = new Vector3(1.1f, 0.35f, 2.0f) }, wood, Vector3.Up * 0.2f);
        Toon.Add(g, new BoxMesh { Size = new Vector3(1.0f, 0.14f, 1.4f) }, Blanket, new Vector3(0, 0.43f, 0.25f));
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.8f, 0.16f, 0.4f) }, Colors.White, new Vector3(0, 0.45f, -0.7f));
        Toon.Add(g, new BoxMesh { Size = new Vector3(1.1f, 0.8f, 0.12f) }, wood.Darkened(0.15f),
            new Vector3(0, 0.4f, -1.0f));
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