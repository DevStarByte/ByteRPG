using Godot;

namespace ByteRPG;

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
        Toon.Add(g, new BoxMesh { Size = new Vector3(1.2f, 0.05f, 2.6f) }, Toon.Path, new Vector3(0, 0.03f, 3),
            false); // little front path
        // mailbox / sign post
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.08f, 1, 0.08f) }, new Color("#c9a27e"),
            new Vector3(-2.6f, 0.5f, 3.2f));
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.45f, 0.32f, 0.3f) }, Toon.Sky, new Vector3(-2.6f, 1.1f, 3.2f));
    }
}