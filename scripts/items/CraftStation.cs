using Godot;

namespace Bytebloom;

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
    public string Title => L.T(Kind switch { "pot" => "Station_Pot", Recipe.Kitchen => "Station_Kitchen", "anvil" => "Station_Anvil", _ => "Station_Bench" });

    protected override void Build(Node3D g)
    {
        AddToGroup("station");
        var wood = new Color("#c9a27e");
        if (Kind == "pot")
        {
            for (var i = 0; i < 8; i++) // fire ring
            {
                var a = i * Mathf.Tau / 8;
                Toon.Add(g, new SphereMesh { Radius = 0.14f, Height = 0.18f, RadialSegments = 10, Rings = 5 },
                    new Color("#c8bfd6").Darkened(i % 2 * 0.08f), new Vector3(Mathf.Cos(a) * 0.62f, 0.07f, Mathf.Sin(a) * 0.62f));
            }

            foreach (var r in new[] { 0.5f, -0.5f }) // crossed firewood
                Toon.Add(g, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.05f, Height = 0.8f, RadialSegments = 8 },
                    wood.Darkened(0.2f), Vector3.Up * 0.08f).Rotation = new Vector3(Mathf.Pi / 2, r, 0);
            Toon.Add(g,
                new CylinderMesh { TopRadius = 0.55f, BottomRadius = 0.42f, Height = 0.6f, RadialSegments = 20 },
                Toon.Ink.Lightened(0.25f), Vector3.Up * 0.45f);
            Toon.Add(g, new TorusMesh { InnerRadius = 0.5f, OuterRadius = 0.6f, Rings = 24, RingSegments = 8 },
                Toon.Ink.Lightened(0.32f), Vector3.Up * 0.75f); // rolled rim
            Toon.Add(g,
                new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 0.04f, RadialSegments = 20 },
                Toon.Mint, Vector3.Up * 0.72f, false);
            foreach (var (x, z) in new[] { (0.15f, 0.1f), (-0.2f, -0.05f), (0.05f, -0.22f) }) // bubbles
                Toon.Add(g, new SphereMesh { Radius = 0.05f, Height = 0.06f, RadialSegments = 8, Rings = 4 },
                    Toon.Mint.Lightened(0.35f), new Vector3(x, 0.75f, z), false);
        }
        else if (Kind == "anvil")
        {
            var iron = new Color("#8f8aa8");
            Toon.Add(g, new CylinderMesh { TopRadius = 0.32f, BottomRadius = 0.4f, Height = 0.5f, RadialSegments = 16 },
                wood.Darkened(0.2f), Vector3.Up * 0.25f); // stump
            Toon.Add(g, new CylinderMesh { TopRadius = 0.3f, BottomRadius = 0.3f, Height = 0.02f, RadialSegments = 16 },
                wood.Lightened(0.15f), Vector3.Up * 0.505f, false); // cut face
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.9f, 0.3f, 0.4f) }, iron, Vector3.Up * 0.65f);
            Toon.Add(g, new PrismMesh { Size = new Vector3(0.4f, 0.3f, 0.36f) }, iron,
                new Vector3(0.6f, 0.68f, 0)).Rotation = new Vector3(0, 0, -Mathf.Pi / 2); // horn
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.12f, 0.12f, 0.4f) }, wood, new Vector3(-0.2f, 0.86f, 0.1f));
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.22f, 0.14f, 0.14f) }, Toon.Butter,
                new Vector3(-0.2f, 0.86f, -0.12f)); // hammer head
        }
        else
        {
            Toon.Add(g, new BoxMesh { Size = new Vector3(1.5f, 0.12f, 0.85f) }, wood, Vector3.Up * 0.75f);
            for (var i = 0; i < 3; i++) // top planks
                Toon.Add(g, new BoxMesh { Size = new Vector3(1.5f, 0.125f, 0.015f) }, wood.Darkened(0.15f),
                    new Vector3(0, 0.75f, -0.21f + i * 0.21f), false);
            foreach (var (x, z) in new[] { (-0.62f, -0.32f), (0.62f, -0.32f), (-0.62f, 0.32f), (0.62f, 0.32f) })
                Toon.Add(g, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.05f, Height = 0.7f, RadialSegments = 10 },
                    wood.Darkened(0.2f), new Vector3(x, 0.35f, z));
            Toon.Add(g, new BoxMesh { Size = new Vector3(1.24f, 0.05f, 0.64f) }, wood.Darkened(0.1f), Vector3.Up * 0.2f); // shelf
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.3f, 0.08f, 0.15f) }, Toon.Sky,
                new Vector3(-0.3f, 0.85f, 0)); // tools
            Toon.Add(g, new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.02f, Height = 0.35f, RadialSegments = 6 },
                wood.Darkened(0.3f), new Vector3(-0.3f, 0.84f, 0.15f)).Rotation = new Vector3(Mathf.Pi / 2, 0.3f, 0);
            Toon.Add(g, new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.08f, Height = 0.2f, RadialSegments = 14 },
                Toon.Pink, new Vector3(0.35f, 0.91f, 0.1f));
            Toon.Add(g, new SphereMesh { Radius = 0.12f, Height = 0.2f, RadialSegments = 12, Rings = 6 },
                Toon.Lilac, new Vector3(0.62f, 0.9f, -0.2f)); // ball of yarn
        }

        Solid(g, new BoxShape3D { Size = new Vector3(1.2f, 1, 0.9f) }, Vector3.Up * 0.5f);
    }
}