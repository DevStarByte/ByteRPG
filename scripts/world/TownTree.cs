using Godot;

namespace Bytebloom;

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
        var bark = new Color("#c9a27e");
        Toon.Add(g,
            new CylinderMesh { TopRadius = 0.16f * s, BottomRadius = 0.24f * s, Height = 1.5f * s, RadialSegments = 10 },
            bark, Vector3.Up * 0.75f * s);
        Toon.Add(g, // root flare
            new CylinderMesh { TopRadius = 0.22f * s, BottomRadius = 0.4f * s, Height = 0.25f * s, RadialSegments = 10 },
            bark.Darkened(0.08f), Vector3.Up * 0.12f * s);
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
        // fluffy canopy: a big blob with smaller ones around and on top, a little different for every tree
        var rng = new RandomNumberGenerator { Seed = (uint)GD.Hash(Position.Snapped(Vector3.One * 0.1f)) };
        Blob(crown, 0.95f * s, leaf, Vector3.Up * 2.0f * s);
        var n = rng.RandiRange(3, 4);
        for (var i = 0; i < n; i++)
        {
            var a = Mathf.Tau * i / n + rng.RandfRange(-0.4f, 0.4f);
            Blob(crown, rng.RandfRange(0.5f, 0.65f) * s, leaf.Lightened(rng.RandfRange(0, 0.08f)),
                new Vector3(Mathf.Cos(a) * 0.65f, rng.RandfRange(1.75f, 2.2f), Mathf.Sin(a) * 0.65f) * s);
        }

        Blob(crown, 0.55f * s, leaf.Lightened(0.15f), new Vector3(0.15f, 2.75f, 0.1f) * s);
        Solid(crown, new SphereShape3D { Radius = 1.1f * s }, Vector3.Up * 2.2f * s, FollowCam.CameraLayer);
        Solid(g, new CylinderShape3D { Radius = 0.35f * s, Height = 3 }, Vector3.Up * 1.5f);
    }

    static void Blob(Node3D parent, float r, Color c, Vector3 pos) =>
        Toon.Add(parent, new SphereMesh { Radius = r, Height = r * 1.8f, RadialSegments = 12, Rings = 6 }, c, pos);
}