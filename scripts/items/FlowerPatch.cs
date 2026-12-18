using Godot;

namespace Bytebloom;

/// A little patch of flowers. F picks a Flower (gathering, recovers after a while).
[Tool, GlobalClass]
public partial class FlowerPatch : Prop
{
    protected override void Build(Node3D g)
    {
        AddToGroup("flowers");
        var colors = new[] { Toon.Pink, Toon.Butter, Toon.Lilac, Colors.White };
        for (var i = 0; i < 7; i++)
        {
            var a = i * 2.4f;
            var at = new Vector3(Mathf.Cos(a) * 0.35f * (i % 3), 0, Mathf.Sin(a) * 0.35f * (i % 3));
            var c = colors[i % colors.Length];
            Toon.Add(g,
                new CylinderMesh { TopRadius = 0.015f, BottomRadius = 0.015f, Height = 0.3f, RadialSegments = 6 },
                Toon.Grass.Darkened(0.25f), at + Vector3.Up * 0.15f, false);
            Toon.Add(g, new SphereMesh { Radius = 0.06f, Height = 0.06f, RadialSegments = 8, Rings = 3 },
                Toon.Grass.Darkened(0.15f), at + new Vector3(0.05f, 0.1f, 0), false).Scale = new Vector3(1, 1, 0.5f); // leaf
            for (var p = 0; p < 5; p++) // five round petals around a yellow middle
            {
                var pa = p * Mathf.Tau / 5 + a;
                Toon.Add(g, new SphereMesh { Radius = 0.045f, Height = 0.05f, RadialSegments = 8, Rings = 4 }, c,
                    at + new Vector3(Mathf.Cos(pa) * 0.055f, 0.32f, Mathf.Sin(pa) * 0.055f), false);
            }

            Toon.Add(g, new SphereMesh { Radius = 0.03f, Height = 0.05f, RadialSegments = 8, Rings = 4 },
                c == Toon.Butter ? Toon.Peach : Toon.Butter, at + Vector3.Up * 0.335f, false);
        }
    }
}