using Godot;

namespace ByteRPG;

[Tool, GlobalClass]
public partial class TownHouse : Prop
{
    [Export]
    public Color Wall
    {
        get => _wall;
        set
        {
            _wall = value;
            Rebuild();
        }
    }

    [Export]
    public Color Roof
    {
        get => _roof;
        set
        {
            _roof = value;
            Rebuild();
        }
    }

    Color _wall = Toon.Cream, _roof = Toon.Pink;

    protected override void Build(Node3D g)
    {
        var trim = Toon.Cream;
        var stone = new Color("#c8bfd6");
        Toon.Add(g, new BoxMesh { Size = new Vector3(3.8f, 0.35f, 3.4f) }, stone, new Vector3(0, 0.17f, 0)); // base
        Toon.Add(g, new BoxMesh { Size = new Vector3(3.6f, 2.3f, 3.2f) }, Wall, new Vector3(0, 1.5f, 0));
        // roof with overhanging eaves and a cream trim line under it
        Toon.Add(g, new BoxMesh { Size = new Vector3(3.8f, 0.12f, 3.4f) }, trim, new Vector3(0, 2.7f, 0));
        Toon.Add(g, new PrismMesh { Size = new Vector3(4.6f, 1.7f, 4.0f) }, Roof, new Vector3(0, 3.6f, 0));
        // arched door with a step
        var door = Roof.Darkened(0.35f);
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.9f, 1.15f, 0.1f) }, door, new Vector3(0, 0.92f, 1.62f));
        Toon.Add(g, new CylinderMesh { TopRadius = 0.45f, BottomRadius = 0.45f, Height = 0.1f, RadialSegments = 14 }, door,
            new Vector3(0, 1.5f, 1.62f)).RotationDegrees = new Vector3(90, 0, 0);
        Toon.Add(g, new BoxMesh { Size = new Vector3(1.3f, 0.12f, 0.5f) }, stone, new Vector3(0, 0.06f, 1.85f));
        // framed windows with a flower box each
        foreach (var x in new[] { -1.15f, 1.15f })
        {
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.82f, 0.72f, 0.08f) }, trim, new Vector3(x, 1.75f, 1.61f));
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.66f, 0.56f, 0.1f) }, Toon.Sky, new Vector3(x, 1.75f, 1.63f));
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.85f, 0.18f, 0.22f) }, Roof.Darkened(0.2f),
                new Vector3(x, 1.3f, 1.72f));
            for (var i = -1; i <= 1; i++)
                Toon.Add(g, new SphereMesh { Radius = 0.1f, Height = 0.2f, RadialSegments = 8, Rings = 4 },
                    i == 0 ? Toon.Butter : Toon.Pink, new Vector3(x + i * 0.25f, 1.45f, 1.74f));
        }

        // chimney with a cap
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.45f, 1.0f, 0.45f) }, stone, new Vector3(1.0f, 4.2f, -0.6f));
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.6f, 0.12f, 0.6f) }, stone.Darkened(0.15f),
            new Vector3(1.0f, 4.75f, -0.6f));
        Solid(g, new BoxShape3D { Size = new Vector3(3.6f, 4, 3.2f) }, Vector3.Up * 2);
    }
}
