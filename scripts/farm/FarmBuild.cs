using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Things you build on the farm yourself (item slot "farm"), placed with the decorating mode (B) anywhere on the farm
/// that isn't a field: fences and stone paths to lay it out, a scarecrow that keeps crows off the fields near it,
/// fruit-tree saplings, and one coop, barn and silo (more room in the pen; a silo feeds animals nobody petted).
/// They are Home pieces like furniture (saved, synced, picked up again in decorating mode with right click / X).
/// The same mode decorates outdoors in town and around your own plot in Cozy Lane (see ZoneFor): furniture, outdoor
/// decor (slot "yard": flower beds, hedges, lamps, benches, birdbaths, wood paths), fences and stone paths.
public static class FarmBuild
{
    public const string Level = "res://scenes/levels/Farm.tscn", Town = "res://scenes/levels/Town.tscn", Lane = "res://scenes/levels/Lane.tscn";
    public const float Half = 23; // the buildable square around the farm's center
    public const float TownHalf = 40, PlotHalf = 4.8f; // plots are 7 wide and 10 apart // the town's square; the square around your own plot
    public const float ScarecrowRange = 9; // a field this close to a scarecrow is safe from crows
    public const int TreeDays = 10, MaxFruit = 3;

    /// Buildings you can have only one of.
    public static readonly string[] Buildings = { "coop", "barn", "silo" };

    /// A fruit tree: its sapling item, the fruit it bears and the season it bears it in.
    public record Tree(string Sapling, string Fruit, int Season);

    public static readonly Tree[] Trees =
        { new("cherry_sapling", "cherry", 0), new("peach_sapling", "peach", 1), new("apple_sapling", "apple", 2) };

    public static Tree? TreeOf(string item) => Trees.FirstOrDefault(t => t.Sapling == item);
    public static bool Is(string item) => ItemDef.Get(item)?.Slot == "farm";

    /// Placed outdoors with the decorating mode and only picked up in it (walking past doesn't offer to).
    public static bool Outdoor(string item) => ItemDef.Get(item)?.Slot is "farm" or "yard";

    /// Where outdoor decorating works: the farm, the town, or the square around a plot in Cozy Lane (your own).
    public record Zone(string Kind, Vector3 Center, float Half);

    /// The zone at a spot for this player, or null.
    public static Zone? ZoneFor(Game g, string level, Vector3 at, string name)
    {
        bool In(Vector3 c, float half) => Mathf.Abs(at.X - c.X) <= half && Mathf.Abs(at.Z - c.Z) <= half;
        if (level == Level && In(World.Origin(Level), Half)) return new("farm", World.Origin(Level), Half);
        if (level == Town && In(World.Origin(Town), TownHalf)) return new("town", World.Origin(Town), TownHalf);
        if (level == Lane && g.Houses.OwnedBy(name) is { } mine && Houses.Plots(g.GetTree()).FirstOrDefault(p => p.Index == mine) is { } plot &&
            In(plot.GlobalPosition, PlotHalf))
            return new("plot", plot.GlobalPosition, PlotHalf);
        return null;
    }

    /// The farm takes everything; town and plots take furniture, outdoor decor, fences and stone paths.
    public static bool Fits(Zone z, string item) => ItemDef.Get(item)?.Slot is "furniture" or "yard" ||
                                                    (Is(item) && (z.Kind == "farm" || item is "fence" or "stone_path"));

    /// Host: the owner of the Cozy Lane plot a spot is near, if any (only they decorate around it).
    public static string? PlotOwnerAt(Game g, string level, Vector3 at) =>
        level != Lane ? null : Houses.Plots(g.GetTree()).Where(p => Mathf.Abs(at.X - p.GlobalPosition.X) <= PlotHalf && Mathf.Abs(at.Z - p.GlobalPosition.Z) <= PlotHalf)
            .Select(p => g.Houses.Styles.TryGetValue(p.Index, out var s) ? s.Owner : null).FirstOrDefault(o => o != null);

    /// How much ground a piece takes (pieces may not overlap).
    public static float Radius(string item) => item switch
    {
        "barn" => 2.8f,
        "coop" => 2.2f,
        "silo" => 1.3f,
        _ when TreeOf(item) != null => 0.9f,
        "park_bench" => 0.8f,
        "campfire" => 0.7f,
        "picnic_blanket" => 0.9f,
        _ when ItemDef.Get(item)?.Slot == "furniture" => 0.6f,
        _ => 0.45f,
    };

    /// Fruit hanging on a tree today: it grows TreeDays days, then in its season grows one fruit a day, up to
    /// MaxFruit, counted from the last picking (or the start of the season, or the day it grew up).
    public static int Fruit(Tree t, int planted, int picked, int dayCount)
    {
        var grown = planted + TreeDays;
        if (dayCount < grown || Calendar.Season(dayCount) != t.Season) return 0;
        var seasonStart = dayCount - Calendar.Day(dayCount) + 1;
        return Mathf.Clamp(dayCount - Mathf.Max(picked, Mathf.Max(seasonStart - 1, grown - 1)), 0, MaxFruit);
    }

    /// Host: why this can't go here (a message for the player), or null if it can.
    public static string? Why(Game g, string level, string item, Vector3 pos, IEnumerable<(string Item, Vector3 Pos)> others, string name)
    {
        if (ZoneFor(g, level, pos, name) is not { } zone) return L.Msg("Build_NotHere");
        if (!Fits(zone, item)) return L.Msg("Build_FarmOnly");
        if (item == Home.Snowman && g.Sky.Season != 3) return L.Msg("Snow_Melts");
        var list = others.ToList();
        if (Buildings.Contains(item) && list.Any(p => p.Item == item)) return L.Msg("Build_OnlyOne", L.ItemRef(item));
        if (g.Farm.TilesWithin(pos, Radius(item)) || list.Any(p => (p.Pos with { Y = 0 }).DistanceTo(pos with { Y = 0 }) < (Radius(p.Item) + Radius(item)) * 0.9f)
            || Blocked(g, level, item, pos))
            return L.Msg("Build_NoRoom");
        return null;
    }

    /// Room kept free around the farm's own things, beyond the piece's radius.
    static readonly (string Group, float Clear)[] KeepClear =
    {
        ("maker", 0.8f), ("sell_crate", 1.0f), ("bed", 1.2f), ("fishing_spot", 3.5f), ("villager_house", 3.5f), ("station", 1.0f),
        ("shop", 1.5f), ("museum", 1.5f), ("mailbox", 1.0f), ("request_board", 1.0f), ("project_site", 2.5f), ("festival", 1.5f),
        ("merchant", 1.5f), ("arena_sign", 1.0f),
    };

    /// Something of the farm's own stands there: the cabin, machines, the crate, the pond, the pen, or anything solid
    /// (trees, rocks), found with a box over the piece's ground, lifted off the floor so the ground itself doesn't count.
    static bool Blocked(Game g, string level, string item, Vector3 pos)
    {
        var r = Radius(item);
        foreach (var (group, clear) in KeepClear)
            if (g.GetTree().GetNodesInGroup(group).OfType<Node3D>().Any(n => n.IsInsideTree() &&
                    (n.GlobalPosition with { Y = 0 }).DistanceTo(pos with { Y = 0 }) < clear + r))
                return true;
        // a house plot's sign and door stay reachable, and so do portals
        if (Houses.Plots(g.GetTree()).Any(p => (p.SignPos with { Y = 0 }).DistanceTo(pos with { Y = 0 }) < 1.0f + r ||
                                               (p.DoorPos with { Y = 0 }).DistanceTo(pos with { Y = 0 }) < 1.2f + r) ||
            g.World.LevelNode(level)?.FindChildren("*", "", true, false).OfType<Portal>().Any(p => (p.GlobalPosition with { Y = 0 }).DistanceTo(pos with { Y = 0 }) < 2.0f + r) == true)
            return true;
        if (g.GetTree().GetNodesInGroup("animal_pen").OfType<Node3D>().Any(n => n.IsInsideTree() &&
                Mathf.Abs(n.GlobalPosition.X - pos.X) < AnimalPen.W / 2 + r && Mathf.Abs(n.GlobalPosition.Z - pos.Z) < AnimalPen.D / 2 + r))
            return true;
        var size = r * 1.8f;
        var query = new PhysicsShapeQueryParameters3D
        {
            Shape = new BoxShape3D { Size = new Vector3(size, 1.2f, size) },
            Transform = new Transform3D(Basis.Identity, pos with { Y = 1.0f }),
            CollisionMask = FollowCam.WorldLayer,
        };
        return g.GetViewport().World3D.DirectSpaceState.IntersectShape(query, 1).Count > 0;
    }

    /// The models (placeholder primitives, like everything else). age/fruit only matter for fruit trees.
    public static Node3D Build(string item, int age, int fruit)
    {
        var n = new Node3D();
        var wood = new Color("#c9a27e");
        switch (item)
        {
            case "fence":
                foreach (var x in new[] { -0.45f, 0.45f })
                    Toon.Add(n, new BoxMesh { Size = new Vector3(0.12f, 0.7f, 0.12f) }, wood, new Vector3(x, 0.35f, 0));
                foreach (var y in new[] { 0.3f, 0.55f })
                    Toon.Add(n, new BoxMesh { Size = new Vector3(1.0f, 0.08f, 0.06f) }, wood.Lightened(0.1f), new Vector3(0, y, 0));
                break;
            case "stone_path":
                foreach (var (x, z, r) in new[] { (-0.22f, -0.2f, 0.2f), (0.2f, -0.18f, 0.17f), (-0.15f, 0.22f, 0.17f), (0.22f, 0.2f, 0.2f) })
                    Toon.Add(n, new CylinderMesh { TopRadius = r, BottomRadius = r, Height = 0.04f, RadialSegments = 7 }, Toon.Path.Darkened(0.15f), new Vector3(x, 0.02f, z), false);
                break;
            case "scarecrow":
                Toon.Add(n, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.06f, Height = 1.5f, RadialSegments = 6 }, wood, Vector3.Up * 0.75f);
                Toon.Add(n, new BoxMesh { Size = new Vector3(1.0f, 0.08f, 0.08f) }, wood, Vector3.Up * 1.1f);
                Toon.Add(n, new BoxMesh { Size = new Vector3(0.5f, 0.5f, 0.25f) }, Toon.Sky, Vector3.Up * 1.0f);
                Toon.Add(n, new SphereMesh { Radius = 0.2f, Height = 0.4f, RadialSegments = 10, Rings = 5 }, Toon.Cream.Darkened(0.05f), Vector3.Up * 1.45f);
                Toon.Add(n, new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.32f, Height = 0.18f, RadialSegments = 10 }, Toon.Butter.Darkened(0.1f), Vector3.Up * 1.65f);
                break;
            case "coop":
                Barnlike(n, new Vector3(3, 1.6f, 2.4f), Toon.Cream, Toon.Peach.Darkened(0.1f));
                break;
            case "barn":
                Barnlike(n, new Vector3(4, 2.2f, 3.4f), new Color("#ff9e9e"), Toon.Cream);
                break;
            case "silo":
                Toon.Add(n, new CylinderMesh { TopRadius = 1.0f, BottomRadius = 1.05f, Height = 3.2f, RadialSegments = 14 }, Toon.Lilac.Lightened(0.2f), Vector3.Up * 1.6f);
                Toon.Add(n, new SphereMesh { Radius = 1.05f, Height = 1.2f, RadialSegments = 14, Rings = 6 }, Toon.Sky.Darkened(0.05f), Vector3.Up * 3.2f);
                break;
            case "flower_bed":
                Toon.Add(n, new BoxMesh { Size = new Vector3(0.9f, 0.18f, 0.9f) }, wood.Darkened(0.1f), Vector3.Up * 0.09f);
                Toon.Add(n, new BoxMesh { Size = new Vector3(0.8f, 0.04f, 0.8f) }, new Color("#8a6248"), Vector3.Up * 0.19f, false);
                for (var i = 0; i < 5; i++)
                    Toon.Add(n, new SphereMesh { Radius = 0.11f, Height = 0.18f, RadialSegments = 8, Rings = 4 }, new[] { Toon.Pink, Toon.Butter, Toon.Lilac, Toon.Sky, Toon.Peach }[i],
                        new Vector3(Mathf.Cos(i * 1.26f) * 0.25f, 0.3f, Mathf.Sin(i * 1.26f) * 0.25f));
                break;
            case "hedge":
                Toon.Add(n, new BoxMesh { Size = new Vector3(1.0f, 0.7f, 0.5f) }, Toon.Grass.Darkened(0.25f), Vector3.Up * 0.35f);
                foreach (var x in new[] { -0.3f, 0.3f })
                    Toon.Add(n, new SphereMesh { Radius = 0.3f, Height = 0.5f, RadialSegments = 8, Rings = 4 }, Toon.Grass.Darkened(0.2f), new Vector3(x, 0.72f, 0));
                break;
            case "garden_lamp":
                Toon.Add(n, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.08f, Height = 1.5f, RadialSegments = 8 }, Toon.Ink.Lightened(0.35f), Vector3.Up * 0.75f);
                Toon.Add(n, new SphereMesh { Radius = 0.18f, Height = 0.36f, RadialSegments = 12, Rings = 6 }, Toon.Butter.Lightened(0.2f), Vector3.Up * 1.6f);
                break;
            case "park_bench":
                Toon.Add(n, new BoxMesh { Size = new Vector3(1.5f, 0.08f, 0.5f) }, wood, Vector3.Up * 0.45f);
                Toon.Add(n, new BoxMesh { Size = new Vector3(1.5f, 0.45f, 0.08f) }, wood, new Vector3(0, 0.72f, -0.22f));
                foreach (var x in new[] { -0.65f, 0.65f })
                    Toon.Add(n, new BoxMesh { Size = new Vector3(0.08f, 0.45f, 0.45f) }, Toon.Ink.Lightened(0.35f), new Vector3(x, 0.22f, 0));
                break;
            case "snowman": // the villagers' snowman, with a sky-blue scarf so yours stand out
                Snowman.Model(n, Toon.Sky);
                break;
            case "birdbath":
                Toon.Add(n, new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.22f, Height = 0.7f, RadialSegments = 10 }, Toon.Path.Darkened(0.1f), Vector3.Up * 0.35f);
                Toon.Add(n, new CylinderMesh { TopRadius = 0.45f, BottomRadius = 0.3f, Height = 0.15f, RadialSegments = 14 }, Toon.Path.Darkened(0.1f), Vector3.Up * 0.75f);
                Toon.Add(n, new CylinderMesh { TopRadius = 0.38f, BottomRadius = 0.38f, Height = 0.02f, RadialSegments = 14 }, Toon.Sky, Vector3.Up * 0.83f, false);
                break;
            case "campfire": // a ring of stones, crossed logs, a glowing flame and a few sparks; F roasts a marshmallow
                n.AddToGroup(Hangout.Fire);
                for (var i = 0; i < 7; i++)
                    Toon.Add(n, new SphereMesh { Radius = 0.13f, Height = 0.18f, RadialSegments = 8, Rings = 4 }, Toon.Path.Darkened(0.2f),
                        new Vector3(Mathf.Cos(i * 0.9f) * 0.45f, 0.08f, Mathf.Sin(i * 0.9f) * 0.45f));
                foreach (var a in new[] { 0f, 1.05f, 2.1f })
                    Toon.Add(n, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.05f, Height = 0.6f, RadialSegments = 6 }, wood.Darkened(0.2f), Vector3.Up * 0.12f)
                        .Rotation = new Vector3(Mathf.Pi / 2, a, 0);
                foreach (var (h, r, c) in new[] { (0.55f, 0.2f, new Color("#ff9a3c")), (0.35f, 0.11f, Toon.Butter) })
                    n.AddChild(new MeshInstance3D
                    {
                        Mesh = new CylinderMesh { TopRadius = 0, BottomRadius = r, Height = h, RadialSegments = 8 }, Position = Vector3.Up * (0.15f + h / 2),
                        MaterialOverride = new StandardMaterial3D { AlbedoColor = c, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
                    });
                n.AddChild(new OmniLight3D { LightColor = new Color("#ffb060"), OmniRange = 5, LightEnergy = 1.4f, Position = Vector3.Up * 0.6f });
                n.AddChild(new CpuParticles3D
                {
                    Amount = 8, Lifetime = 1.2, Direction = Vector3.Up, Spread = 15, InitialVelocityMin = 0.6f, InitialVelocityMax = 1.2f,
                    Gravity = new Vector3(0, 0.3f, 0), Position = Vector3.Up * 0.4f,
                    Mesh = new PrismMesh { Size = new Vector3(0.05f, 0.05f, 0.02f), Material = new StandardMaterial3D { AlbedoColor = Toon.Butter, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded } },
                });
                break;
            case "picnic_blanket": // pink and cream checks with a little basket in the corner
                for (var x = 0; x < 4; x++)
                for (var z = 0; z < 4; z++)
                    Toon.Add(n, new BoxMesh { Size = new Vector3(0.4f, 0.03f, 0.4f) }, (x + z) % 2 == 0 ? Toon.Pink : Toon.Cream, new Vector3(-0.6f + x * 0.4f, 0.02f, -0.6f + z * 0.4f), false);
                Toon.Add(n, new CylinderMesh { TopRadius = 0.16f, BottomRadius = 0.13f, Height = 0.18f, RadialSegments = 12 }, wood, new Vector3(0.65f, 0.11f, -0.65f));
                break;
            case "wood_path":
                foreach (var x in new[] { -0.3f, 0f, 0.3f })
                    Toon.Add(n, new BoxMesh { Size = new Vector3(0.26f, 0.04f, 0.9f) }, wood.Lightened(0.05f), new Vector3(x, 0.02f, 0), false);
                break;
            default:
                if (TreeOf(item) is { } t) FruitTree(n, t, age, fruit);
                break;
        }

        return n;
    }

    static void Barnlike(Node3D n, Vector3 size, Color wall, Color roof)
    {
        Toon.Add(n, new BoxMesh { Size = size }, wall, Vector3.Up * size.Y / 2);
        Toon.Add(n, new PrismMesh { Size = new Vector3(size.X + 0.4f, size.Y * 0.6f, size.Z + 0.3f) }, roof, Vector3.Up * (size.Y + size.Y * 0.3f));
        Toon.Add(n, new BoxMesh { Size = new Vector3(size.X * 0.3f, size.Y * 0.6f, 0.08f) }, new Color("#c9a27e").Darkened(0.2f), new Vector3(0, size.Y * 0.3f, size.Z / 2 + 0.02f));
    }

    /// A sapling, then a small tree, then a grown one; its fruit hangs on it when there is some.
    static void FruitTree(Node3D n, Tree t, int age, int fruit)
    {
        var k = Mathf.Clamp(age / (float)TreeDays, 0.15f, 1);
        var leaf = new Color("#7fd6a0");
        Toon.Add(n, new CylinderMesh { TopRadius = 0.06f * k + 0.03f, BottomRadius = 0.1f * k + 0.04f, Height = 1.4f * k, RadialSegments = 6 }, new Color("#b08060"), Vector3.Up * 0.7f * k);
        var crown = 0.75f * k;
        Toon.Add(n, new SphereMesh { Radius = crown, Height = crown * 1.6f, RadialSegments = 10, Rings = 6 }, leaf, Vector3.Up * (1.4f * k + crown * 0.5f));
        var color = ItemDef.Get(t.Fruit)?.Color ?? Toon.Pink;
        for (var i = 0; i < fruit; i++)
            Toon.Add(n, new SphereMesh { Radius = 0.12f, Height = 0.24f, RadialSegments = 8, Rings = 4 }, color,
                new Vector3(Mathf.Cos(i * 2.1f) * crown * 0.85f, 1.4f * k + crown * 0.3f, Mathf.Sin(i * 2.1f) * crown * 0.85f));
    }
}
