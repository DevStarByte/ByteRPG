using Godot;

namespace Bytebloom;

[Tool, GlobalClass]
public partial class TownFountain : Prop
{
    protected override void Build(Node3D g)
    {
        void Cyl(float r, float h, Color c, Vector3 pos) =>
            Toon.Add(g, new CylinderMesh { TopRadius = r, BottomRadius = r, Height = h, RadialSegments = 32 }, c,
                pos + Vector3.Up * h / 2);

        Cyl(1.8f, 0.5f, Toon.Cream, Vector3.Zero);
        Toon.Add(g, new CylinderMesh { TopRadius = 1.55f, BottomRadius = 1.55f, Height = 0.05f, RadialSegments = 32 },
            Toon.Sky, new Vector3(0, 0.5f, 0), false);
        Cyl(0.25f, 1.4f, Toon.Cream, new Vector3(0, 0.5f, 0));
        Cyl(0.7f, 0.2f, Toon.Cream, new Vector3(0, 1.7f, 0));
        Toon.Add(g, new SphereMesh { Radius = 0.35f, Height = 0.7f, RadialSegments = 10, Rings = 5 }, Toon.Sky,
            new Vector3(0, 2.05f, 0));
        g.AddChild(new CpuParticles3D // water spray from the top
        {
            Amount = 40, Lifetime = 1.0, Position = Vector3.Up * 2.3f, Direction = Vector3.Up, Spread = 35,
            InitialVelocityMin = 1.6f, InitialVelocityMax = 2.4f,
            Gravity = new Vector3(0, -6, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Mesh = new SphereMesh
            {
                Radius = 0.05f, Height = 0.1f, RadialSegments = 6, Rings = 3,
                Material = new StandardMaterial3D
                    { AlbedoColor = new Color("#cfe9ff"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }
            },
        });
        Audio.LoopAt(g, "fountain", -12);
        Solid(g, new CylinderShape3D { Radius = 1.8f, Height = 2.5f }, Vector3.Up * 1.25f);
    }
}