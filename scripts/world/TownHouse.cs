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
        Toon.Add(g, new BoxMesh { Size = new Vector3(3.6f, 2.4f, 3.2f) }, Wall, new Vector3(0, 1.2f, 0));
        Toon.Add(g, new PrismMesh { Size = new Vector3(4.2f, 1.6f, 3.8f) }, Roof, new Vector3(0, 3.2f, 0));
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.9f, 1.4f, 0.1f) }, Roof.Darkened(0.35f),
            new Vector3(0, 0.7f, 1.62f));
        foreach (var s in new[] { -1, 1 })
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.7f, 0.6f, 0.1f) }, Toon.Sky,
                new Vector3(s * 1.15f, 1.5f, 1.62f));
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.45f, 1.0f, 0.45f) }, Roof.Darkened(0.2f),
            new Vector3(1.0f, 3.9f, -0.6f));
        Solid(g, new BoxShape3D { Size = new Vector3(3.6f, 4, 3.2f) }, Vector3.Up * 2);
    }
}
