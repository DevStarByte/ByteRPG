using Godot;

namespace Bytebloom;

[Tool, GlobalClass]
public partial class Rock : Prop
{
    [Export(PropertyHint.Range, "0.3,4,0.05")]
    public float Size
    {
        get => _size;
        set
        {
            _size = value;
            Rebuild();
        }
    }

    [Export]
    public Color Tint
    {
        get => _tint;
        set
        {
            _tint = value;
            Rebuild();
        }
    }

    float _size = 1;
    Color _tint = new("#b8b0c8");

    protected override void Build(Node3D g)
    {
        AddToGroup("rock");
        // a smooth main stone with one or two smaller pebbles leaning on it
        var rng = new RandomNumberGenerator { Seed = (uint)GD.Hash(Position.Snapped(Vector3.One * 0.1f)) };
        Toon.Add(g, new SphereMesh { Radius = 0.7f * Size, Height = 1.4f * Size, RadialSegments = 12, Rings = 6 }, Tint,
            Vector3.Up * 0.3f * Size).Scale = new Vector3(1.2f, 0.75f, 1);
        var n = rng.RandiRange(1, 2);
        for (var i = 0; i < n; i++)
        {
            var a = rng.RandfRange(0, Mathf.Tau);
            var r = rng.RandfRange(0.3f, 0.42f) * Size;
            Toon.Add(g, new SphereMesh { Radius = r, Height = r * 1.6f, RadialSegments = 10, Rings = 5 },
                Tint.Lightened(rng.RandfRange(-0.06f, 0.08f)),
                new Vector3(Mathf.Cos(a) * 0.75f * Size, 0.15f * Size, Mathf.Sin(a) * 0.65f * Size));
        }

        Solid(g, new SphereShape3D { Radius = 0.7f * Size }, Vector3.Up * 0.3f * Size);
    }
}