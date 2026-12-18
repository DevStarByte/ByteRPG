using Godot;

namespace Bytebloom;

/// A plot a player can claim for their own house. Index must be unique per level (0..7).
/// The house itself is built at runtime by Houses from the saved style.
[Tool, GlobalClass]
public partial class HousePlot : Prop
{
    public const float SignRange = 2.2f;

    [Export(PropertyHint.Range, "0,7,1")]
    public int Index
    {
        get => _index;
        set
        {
            _index = value;
            Rebuild();
        }
    }

    int _index;

    /// Where you stand to claim the plot or open your mailbox (front left of the plot).
    public Vector3 SignPos => ToGlobal(new Vector3(-2.6f, 0, 3.2f));

    public Vector3 DoorPos => ToGlobal(new Vector3(0, 0, 2.2f));

    protected override void Build(Node3D g)
    {
        AddToGroup("house_plot");
        Toon.Add(g, new BoxMesh { Size = new Vector3(7, 0.04f, 7) }, Toon.Grass.Lightened(0.15f), Vector3.Up * 0.02f,
            false);
        for (var i = 0; i < 4; i++) // stepping stones up to the door
            Toon.Add(g, new CylinderMesh { TopRadius = 0.32f, BottomRadius = 0.34f, Height = 0.06f, RadialSegments = 14 },
                Toon.Path.Darkened(0.05f), new Vector3(i % 2 == 0 ? -0.12f : 0.12f, 0.04f, 2.0f + i * 0.65f));
        // mailbox / sign post
        Post(g, 0.05f, 1, new Vector3(-2.6f, 0, 3.2f));
        Toon.Add(g, new CylinderMesh { TopRadius = 0.16f, BottomRadius = 0.16f, Height = 0.45f, RadialSegments = 16 },
            Toon.Sky, new Vector3(-2.6f, 1.12f, 3.2f)).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
    }
}