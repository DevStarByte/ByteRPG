using Godot;

namespace ByteRPG;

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
        var m = Toon.Add(g,
            new SphereMesh { Radius = 0.7f * Size, Height = 1.4f * Size, RadialSegments = 6, Rings = 3 }, Tint,
            Vector3.Up * 0.3f * Size);
        m.Scale = new Vector3(1.2f, 0.75f, 1);
        Solid(g, new SphereShape3D { Radius = 0.7f * Size }, Vector3.Up * 0.3f * Size);
    }
}