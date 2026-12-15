using Godot;

namespace ByteRPG;

[Tool, GlobalClass]
public partial class TownTree : Prop
{
    [Export]
    public bool Blossom
    {
        get => _blossom;
        set
        {
            _blossom = value;
            Rebuild();
        }
    }

    [Export]
    public bool Snowy
    {
        get => _snowy;
        set
        {
            _snowy = value;
            Rebuild();
        }
    }

    bool _snowy;

    [Export(PropertyHint.Range, "0.5,2,0.05")]
    public float Size
    {
        get => _size;
        set
        {
            _size = value;
            Rebuild();
        }
    }

    bool _blossom;
    float _size = 1;

    /// Set by Sky: 0 spring .. 3 winter; -1 (editor) = the colors set above.
    public static int Season = -1;

    protected override void Build(Node3D g)
    {
        AddToGroup("tree");
        AddToGroup("seasonal");
        var s = Size;
        Toon.Add(g,
            new CylinderMesh { TopRadius = 0.18f * s, BottomRadius = 0.26f * s, Height = 1.4f * s, RadialSegments = 6 },
            new Color("#c9a27e"), Vector3.Up * 0.7f * s);
        var leaf = Snowy || Season == 3
            ? new Color("#f4f8ff")
            :
            Blossom
                ? new Color("#ffc0db")
                :
                Season == 0
                    ? new Color("#9be3a8")
                    :
                    Season == 2
                        ?
                        (Mathf.Abs(Position.X * 7 + Position.Z * 3) % 3 < 1.5f
                            ? new Color("#ffb36b")
                            : new Color("#f28a6b"))
                        : new Color("#7fd6a0");
        // crown in its own node so the camera can hide it when it blocks the view (see FollowCam)
        var crown = new Node3D();
        g.AddChild(crown);
        Toon.Add(crown, new SphereMesh { Radius = 0.95f * s, Height = 1.7f * s, RadialSegments = 7, Rings = 4 }, leaf,
            Vector3.Up * 2.0f * s);
        Toon.Add(crown, new SphereMesh { Radius = 0.6f * s, Height = 1.1f * s, RadialSegments = 7, Rings = 4 },
            leaf.Lightened(0.15f), new Vector3(0.3f, 2.7f, 0.2f) * s);
        Solid(crown, new SphereShape3D { Radius = 1.1f * s }, Vector3.Up * 2.2f * s, FollowCam.CameraLayer);
        Solid(g, new CylinderShape3D { Radius = 0.35f * s, Height = 3 }, Vector3.Up * 1.5f);
    }
}