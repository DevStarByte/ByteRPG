using Godot;

namespace Bytebloom;

/// Lays out one floor of the Mine from its floor number (see Mine): ore rocks, a few plain boulders, glowing
/// crystals for light and the ladder down. The layout is seeded by the floor, so every peer builds the same
/// floor. It also makes the level tougher the deeper it is. In the editor it shows floor 1.
[Tool, GlobalClass]
public partial class MineFloor : Prop
{
    public const int Rocks = 14;

    protected override void Build(Node3D g)
    {
        var game = GetTree()?.Root.GetNodeOrNull<Game>("Main/Game");
        var floor = Engine.IsEditorHint() || game == null ? 1 : game.Mine.Floor;
        if (GetParent() is Level level && !Engine.IsEditorHint())
        {
            level.Difficulty = 1.2f + 0.15f * floor;
            level.SlimeCount = Mathf.Min(4 + floor / 2, 14);
            level.Title = L.T("Mine_Floor", floor);
        }

        var rng = new RandomNumberGenerator { Seed = (ulong)(floor * 7727 + 3) };
        Vector3 Spot()
        {
            for (var tries = 0; ; tries++)
            {
                var p = new Vector3(rng.RandfRange(-World.Edge + 4, World.Edge - 4), 0, rng.RandfRange(-World.Edge + 4, World.Edge - 6));
                if (p.DistanceTo(new Vector3(0, 0, 20)) > 6 || tries > 20) return p; // keep the arrival point clear
            }
        }

        for (var i = 0; i < Rocks; i++)
        {
            var (item, tier) = Mine.OreFor(floor, rng.Randf());
            var ore = new Node3D { Name = $"Ore{i}", Position = Spot() };
            ore.SetMeta("item", item);
            ore.SetMeta("tier", tier);
            ore.SetMeta("i", i);
            ore.AddToGroup("ore");
            g.AddChild(ore);
            var size = rng.RandfRange(0.8f, 1.1f);
            var stone = new Color("#8f86a8");
            Toon.Add(ore, new SphereMesh { Radius = 0.6f * size, Height = 1.1f * size, RadialSegments = 14, Rings = 7 },
                stone, Vector3.Up * 0.35f * size).Scale = new Vector3(1.2f, 0.8f, 1);
            Toon.Add(ore, new SphereMesh { Radius = 0.28f * size, Height = 0.45f * size, RadialSegments = 10, Rings = 5 },
                stone.Lightened(0.06f), new Vector3(0.62f * size, 0.14f * size, 0.2f * size)); // a pebble leaning on it
            if (item != "stone") // round gem chips in the ore's color
                for (var k = 0; k < 4; k++)
                    Toon.Add(ore, new SphereMesh { Radius = 0.1f, Height = 0.16f, RadialSegments = 8, Rings = 4 },
                        ItemDef.Get(item)!.Color,
                        new Vector3(Mathf.Cos(k * 1.6f) * 0.55f * size, 0.42f * size + k % 2 * 0.15f,
                            Mathf.Sin(k * 1.6f) * 0.42f * size), false);
            Solid(ore, new SphereShape3D { Radius = 0.55f * size }, Vector3.Up * 0.35f * size);
        }

        for (var i = 0; i < 6; i++) // glowing crystals so the floor isn't pitch dark
        {
            var at = Spot();
            var c = new[] { Toon.Lilac, Toon.Sky, Toon.Mint }[i % 3];
            Toon.Add(g, new SphereMesh { Radius = 0.45f, Height = 0.4f, RadialSegments = 12, Rings = 6 },
                new Color("#8f86a8"), at + Vector3.Up * 0.1f); // rock it grows from
            foreach (var (x, h, tilt) in new[] { (0f, 0.9f, 0f), (0.22f, 0.55f, -0.4f), (-0.2f, 0.6f, 0.35f) })
                Toon.Add(g, new PrismMesh { Size = new Vector3(0.3f, h, 0.3f) }, c, at + new Vector3(x, 0.2f + h / 2, 0))
                    .Rotation = new Vector3(0, 0, tilt);
            g.AddChild(new OmniLight3D { Position = at + Vector3.Up * 1.2f, LightColor = c, LightEnergy = 1.2f, OmniRange = 7 });
        }

        // the ladder down, somewhere at the back of the floor
        var ladder = new Node3D { Name = "Ladder", Position = new Vector3(rng.RandfRange(-14, 14), 0, rng.RandfRange(-20, -8)) };
        ladder.AddToGroup("ladder");
        g.AddChild(ladder);
        var wood = new Color("#c9a27e");
        Toon.Add(ladder, new CylinderMesh { TopRadius = 0.9f, BottomRadius = 0.9f, Height = 0.05f, RadialSegments = 24 },
            Toon.Ink, Vector3.Up * 0.03f, false);
        for (var k = 0; k < 10; k++) // stones around the hole
        {
            var a = k * Mathf.Tau / 10;
            Toon.Add(ladder, new SphereMesh { Radius = 0.18f, Height = 0.22f, RadialSegments = 10, Rings = 5 },
                new Color("#8f86a8").Darkened(k % 2 * 0.08f), new Vector3(Mathf.Cos(a) * 1.0f, 0.08f, Mathf.Sin(a) * 1.0f));
        }

        foreach (var x in new[] { -0.35f, 0.35f })
            Post(ladder, 0.05f, 1.6f, new Vector3(x, 0, 0), wood);
        for (var k = 0; k < 4; k++)
            Toon.Add(ladder, new CylinderMesh { TopRadius = 0.035f, BottomRadius = 0.035f, Height = 0.7f, RadialSegments = 8 },
                wood.Darkened(0.15f), new Vector3(0, 0.3f + k * 0.38f, 0)).Rotation = new Vector3(0, 0, Mathf.Pi / 2);
        ladder.AddChild(new Label3D
        {
            Text = L.T("Sign_Ladder"), Position = Vector3.Up * 2.1f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 24, OutlineSize = 8, PixelSize = 0.01f, Modulate = Toon.Butter, OutlineModulate = Toon.Ink,
        });
    }
}
