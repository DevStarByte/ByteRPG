using Godot;

namespace Bytebloom;

/// A leaning palm tree for the beach: a ringed trunk curving up to a tuft of drooping leaves and two coconuts.
[Tool, GlobalClass]
public partial class Palm : Prop
{
    protected override void Build(Node3D g)
    {
        var top = Vector3.Zero;
        for (var i = 0; i < 7; i++) // trunk rings, each leaning a little further over
        {
            top += new Vector3(0.06f * i * 0.35f, 0.5f, 0);
            Toon.Add(g, new CylinderMesh { TopRadius = 0.16f, BottomRadius = 0.2f, Height = 0.5f, RadialSegments = 10 },
                i % 2 == 0 ? Wood : Wood.Darkened(0.1f), top - Vector3.Up * 0.25f).Rotation = new Vector3(0, 0, -0.05f * i);
        }

        for (var k = 0; k < 6; k++)
        {
            var a = k * Mathf.Tau / 6;
            var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            var leaf = Toon.Add(g, new BoxMesh { Size = new Vector3(1.5f, 0.05f, 0.42f) }, Toon.Grass.Darkened(0.12f + k % 2 * 0.06f),
                top + dir * 0.7f - Vector3.Up * 0.15f);
            leaf.Rotation = new Vector3(0, -a, -0.45f); // points out along dir and droops at the tip
        }

        foreach (var x in new[] { -0.14f, 0.14f })
            Toon.Add(g, new SphereMesh { Radius = 0.13f, Height = 0.26f, RadialSegments = 10, Rings = 5 }, new Color("#a0754f"),
                top + new Vector3(x, -0.2f, 0.08f));
        Solid(g, new CylinderShape3D { Radius = 0.3f, Height = 3 }, Vector3.Up * 1.5f);
    }
}
