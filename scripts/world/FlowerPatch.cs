using Godot;

namespace ByteRPG;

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
            Toon.Add(g,
                new CylinderMesh { TopRadius = 0.015f, BottomRadius = 0.015f, Height = 0.3f, RadialSegments = 4 },
                Toon.Grass.Darkened(0.25f), at + Vector3.Up * 0.15f, false);
            Toon.Add(g, new SphereMesh { Radius = 0.08f, Height = 0.12f, RadialSegments = 6, Rings = 3 },
                colors[i % colors.Length], at + Vector3.Up * 0.32f, false);
        }
    }
}