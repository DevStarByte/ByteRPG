using Godot;

namespace Bytebloom;

/// Crystal cluster decoration (no real light: the toon shader turns light falloff into hard steps).
[Tool, GlobalClass]
public partial class Crystal : Prop
{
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

    Color _tint = Toon.Lilac;

    protected override void Build(Node3D g)
    {
        AddToGroup("crystal");
        Toon.Add(g, new SphereMesh { Radius = 0.45f, Height = 0.4f, RadialSegments = 12, Rings = 6 }, new Color("#8f86a8"),
            Vector3.Up * 0.08f); // rock the cluster grows from
        Toon.Add(g, new PrismMesh { Size = new Vector3(0.16f, 0.3f, 0.16f) }, Tint.Lightened(0.25f),
            new Vector3(0.05f, 0.3f, 0.32f)).Rotation = new Vector3(0.5f, 0, 0); // a small chip in front
        foreach (var (x, z, h, tilt) in new[]
                     { (0f, 0f, 1.1f, 0f), (0.3f, 0.1f, 0.7f, -0.35f), (-0.25f, 0.15f, 0.6f, 0.4f) })
        {
            var c = Toon.Add(g, new PrismMesh { Size = new Vector3(0.3f, h, 0.3f) }, Tint, new Vector3(x, h / 2, z));
            c.Rotation = new Vector3(0, 0, tilt);
        }

        Solid(g, new CylinderShape3D { Radius = 0.35f, Height = 1.2f }, Vector3.Up * 0.6f);
    }
}