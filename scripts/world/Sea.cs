using Godot;

namespace Bytebloom;

/// The sea along a level's north side (-Z): water out to the horizon past the Shore line, a foam edge, and a wall
/// so nobody walks in. Fishing works anywhere along the shore: a row of spots (groups "fishing_spot" and "sea") sits
/// just out in the water, close enough together that one is always in FishingSpot.Range from the waterline.
[Tool, GlobalClass]
public partial class Sea : Prop
{
    [Export]
    public float Shore
    {
        get => _shore;
        set
        {
            _shore = value;
            Rebuild();
        }
    }

    float _shore = -10;
    MeshInstance3D? _foam;

    protected override void Build(Node3D g)
    {
        const float far = 90, wide = 200;
        Toon.Add(g, new PlaneMesh { Size = new Vector2(wide, far) }, new Color("#8fd3f0"), new Vector3(0, 0.08f, Shore - far / 2), false);
        Toon.Add(g, new PlaneMesh { Size = new Vector2(wide, 3) }, new Color("#b8ecf5"), new Vector3(0, 0.085f, Shore - 1.5f), false); // shallows
        _foam = Toon.Add(g, new BoxMesh { Size = new Vector3(wide, 0.03f, 0.5f) }, Toon.Cream, new Vector3(0, 0.09f, Shore), false);
        var depth = World.Edge + 2 + Shore;
        Solid(g, new BoxShape3D { Size = new Vector3(World.Edge * 2 + 2, 6, depth) }, new Vector3(0, 3, Shore - depth / 2));
        for (var x = -World.Edge + 2; x <= World.Edge - 2; x += 4)
        {
            var spot = new Node3D { Position = new Vector3(x, -0.08f, Shore - 1.5f) }; // the bobber floats 0.16 above a spot
            spot.AddToGroup("fishing_spot");
            spot.AddToGroup("sea");
            g.AddChild(spot);
        }
    }

    /// The foam washes up and back.
    public override void _Process(double delta)
    {
        if (_foam == null) return;
        var t = Time.GetTicksMsec() / 1000f;
        _foam.Position = _foam.Position with { Z = Shore + 0.35f + Mathf.Sin(t * 0.8f) * 0.35f };
    }
}
