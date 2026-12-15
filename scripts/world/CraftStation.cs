using Godot;

namespace ByteRPG;

/// Cooking pot ("pot"), workbench ("bench") or anvil ("anvil"). Press F next to it to see its recipes.
[Tool, GlobalClass]
public partial class CraftStation : Prop
{
    public const float Range = 2.4f;

    [Export(PropertyHint.Enum, "pot,bench,anvil")]
    public string Kind
    {
        get => _kind;
        set
        {
            _kind = value;
            Rebuild();
        }
    }

    string _kind = "pot";
    public string Title => L.T(Kind switch { "pot" => "Station_Pot", "anvil" => "Station_Anvil", _ => "Station_Bench" });

    protected override void Build(Node3D g)
    {
        AddToGroup("station");
        var wood = new Color("#c9a27e");
        if (Kind == "pot")
        {
            Toon.Add(g,
                new CylinderMesh { TopRadius = 0.55f, BottomRadius = 0.42f, Height = 0.6f, RadialSegments = 12 },
                Toon.Ink.Lightened(0.25f), Vector3.Up * 0.45f);
            Toon.Add(g,
                new CylinderMesh { TopRadius = 0.48f, BottomRadius = 0.48f, Height = 0.04f, RadialSegments = 12 },
                Toon.Mint, Vector3.Up * 0.74f, false);
            foreach (var x in new[] { -0.3f, 0.3f })
                Toon.Add(g,
                    new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.05f, Height = 0.3f, RadialSegments = 5 },
                    wood, new Vector3(x, 0.1f, 0));
        }
        else if (Kind == "anvil")
        {
            var iron = new Color("#8f8aa8");
            Toon.Add(g, new CylinderMesh { TopRadius = 0.32f, BottomRadius = 0.4f, Height = 0.5f, RadialSegments = 8 },
                wood.Darkened(0.2f), Vector3.Up * 0.25f); // stump
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.9f, 0.3f, 0.4f) }, iron, Vector3.Up * 0.65f);
            Toon.Add(g, new PrismMesh { Size = new Vector3(0.4f, 0.3f, 0.36f) }, iron,
                new Vector3(0.6f, 0.68f, 0)).Rotation = new Vector3(0, 0, -Mathf.Pi / 2); // horn
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.12f, 0.12f, 0.4f) }, wood, new Vector3(-0.2f, 0.86f, 0.1f));
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.22f, 0.14f, 0.14f) }, Toon.Butter,
                new Vector3(-0.2f, 0.86f, -0.12f)); // hammer head
        }
        else
        {
            Toon.Add(g, new BoxMesh { Size = new Vector3(1.4f, 0.12f, 0.8f) }, wood, Vector3.Up * 0.75f);
            foreach (var (x, z) in new[] { (-0.6f, -0.3f), (0.6f, -0.3f), (-0.6f, 0.3f), (0.6f, 0.3f) })
                Toon.Add(g, new BoxMesh { Size = new Vector3(0.1f, 0.7f, 0.1f) }, wood.Darkened(0.2f),
                    new Vector3(x, 0.35f, z));
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.3f, 0.1f, 0.15f) }, Toon.Sky,
                new Vector3(-0.3f, 0.86f, 0)); // tools
            Toon.Add(g, new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.08f, Height = 0.2f, RadialSegments = 6 },
                Toon.Pink, new Vector3(0.35f, 0.9f, 0.1f));
        }

        Solid(g, new BoxShape3D { Size = new Vector3(1.2f, 1, 0.9f) }, Vector3.Up * 0.5f);
    }
}