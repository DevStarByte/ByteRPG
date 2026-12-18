using Godot;

namespace Bytebloom;

/// A town project's spot (see Projects): a roped-off building site with a sign until the town finishes it, then
/// the finished piece: a flower garden, a wishing well, a market stall, lamp posts down the farm path, or the statue.
[Tool, GlobalClass]
public partial class ProjectSite : PopUpProp
{
    string _project = "garden";

    [Export(PropertyHint.Enum, "garden,well,market,lamps,statue,greenhouse,belltower")]
    public string Project
    {
        get => _project;
        set
        {
            _project = value;
            Rebuild();
        }
    }

    protected override bool ShowNow(Game g) => Projects.Built(g.Story.Vars, Project);

    static readonly Color Wood = new("#c9a27e");

    protected override void Build(Node3D g)
    {
        AddToGroup("project_site");
        if (!Shown)
        {
            Site(g);
            return;
        }

        switch (Project)
        {
            case "garden": Garden(g); break;
            case "well": Well(g); break;
            case "market": Market(g); break;
            case "lamps": Lamps(g); break;
            case "statue": Statue(g); break;
            case "greenhouse": Greenhouse(g); break;
            case "belltower": BellTower(g); break;
        }
    }

    /// Four stakes with bunting rope, a plank pile and the sign.
    void Site(Node3D g)
    {
        var corners = new[] { new Vector3(-1.3f, 0, -1.3f), new Vector3(1.3f, 0, -1.3f), new Vector3(1.3f, 0, 1.3f), new Vector3(-1.3f, 0, 1.3f) };
        for (var i = 0; i < 4; i++)
        {
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.1f, 0.8f, 0.1f) }, Wood.Darkened(0.2f), corners[i] + Vector3.Up * 0.4f);
            var a = corners[i];
            var b = corners[(i + 1) % 4];
            var rope = Toon.Add(g, new BoxMesh { Size = new Vector3(a.DistanceTo(b), 0.03f, 0.03f) }, Toon.Peach,
                (a + b) / 2 + Vector3.Up * 0.65f, false);
            rope.Rotation = new Vector3(0, -Mathf.Atan2(b.Z - a.Z, b.X - a.X), 0);
        }

        for (var i = 0; i < 3; i++) // plank pile
            Toon.Add(g, new BoxMesh { Size = new Vector3(1.1f, 0.1f, 0.25f) }, Wood.Lightened(0.05f * i),
                new Vector3(0.2f, 0.05f + i * 0.1f, -0.2f + i * 0.08f)).Rotation = new Vector3(0, 0.2f * i, 0);
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.08f, 1.1f, 0.08f) }, Wood.Darkened(0.2f), new Vector3(-0.6f, 0.55f, 1.0f));
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.8f, 0.5f, 0.06f) }, Toon.Cream, new Vector3(-0.6f, 1.05f, 1.04f));
        g.AddChild(Sign(L.T("Project_Sign", L.T($"Project_{Project}")), 1.8f, Toon.Peach));
    }

    void Garden(Node3D g)
    {
        var colors = new[] { Toon.Pink, Toon.Butter, Toon.Lilac, Toon.Sky, Toon.Peach };
        foreach (var x in new[] { -1.1f, 1.1f })
        {
            Toon.Add(g, new BoxMesh { Size = new Vector3(1.4f, 0.3f, 2.4f) }, Wood, new Vector3(x, 0.15f, 0));
            Toon.Add(g, new BoxMesh { Size = new Vector3(1.25f, 0.05f, 2.25f) }, new Color("#8a6a55"), new Vector3(x, 0.31f, 0), false);
            for (var i = 0; i < 8; i++)
            {
                var p = new Vector3(x - 0.35f + i % 2 * 0.7f, 0.45f, -0.9f + i / 2 * 0.6f);
                Toon.Add(g, new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.02f, Height = 0.3f, RadialSegments = 4 }, Toon.Grass.Darkened(0.2f), p, false);
                Toon.Add(g, new SphereMesh { Radius = 0.14f, Height = 0.22f, RadialSegments = 6, Rings = 3 }, colors[(i + (x > 0 ? 2 : 0)) % 5], p + Vector3.Up * 0.17f);
            }
        }

        Toon.Add(g, new BoxMesh { Size = new Vector3(0.5f, 0.08f, 1.4f) }, Wood.Lightened(0.1f), new Vector3(0, 0.45f, 0)); // bench
        foreach (var z in new[] { -0.55f, 0.55f })
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.4f, 0.42f, 0.08f) }, Wood.Darkened(0.2f), new Vector3(0, 0.21f, z));
        Solid(g, new BoxShape3D { Size = new Vector3(3.6f, 0.6f, 2.4f) }, Vector3.Up * 0.3f);
    }

    void Well(Node3D g)
    {
        Toon.Add(g, new CylinderMesh { TopRadius = 0.9f, BottomRadius = 1f, Height = 0.8f, RadialSegments = 12 }, new Color("#c8c0d8"), Vector3.Up * 0.4f);
        Toon.Add(g, new CylinderMesh { TopRadius = 0.72f, BottomRadius = 0.72f, Height = 0.05f, RadialSegments = 12 }, new Color("#8fc8ff"), Vector3.Up * 0.7f, false);
        foreach (var x in new[] { -0.8f, 0.8f })
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.12f, 1.6f, 0.12f) }, Wood.Darkened(0.15f), new Vector3(x, 1.4f, 0));
        Toon.Add(g, new PrismMesh { Size = new Vector3(2.1f, 0.6f, 1.2f) }, Toon.Lilac, Vector3.Up * 2.45f);
        Toon.Add(g, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.05f, Height = 1.6f, RadialSegments = 6 }, Wood, Vector3.Up * 1.9f).Rotation = new Vector3(0, 0, Mathf.Pi / 2);
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.25f, 0.25f, 0.25f) }, Wood.Lightened(0.1f), Vector3.Up * 1.5f); // bucket
        g.AddChild(Sign("✦", 3.1f, Toon.Butter));
        Solid(g, new CylinderShape3D { Radius = 1f, Height = 1 }, Vector3.Up * 0.5f);
    }

    void Market(Node3D g)
    {
        Toon.Add(g, new BoxMesh { Size = new Vector3(2.4f, 0.9f, 1f) }, Wood, Vector3.Up * 0.45f);
        foreach (var (x, c) in new[] { (-0.8f, Toon.Cream), (-0.25f, Toon.Peach), (0.3f, new Color("#ff8a8a")), (0.85f, Toon.Butter) }) // goods
            Toon.Add(g, new SphereMesh { Radius = 0.17f, Height = 0.3f, RadialSegments = 8, Rings = 4 }, c, new Vector3(x, 1.05f, 0.15f));
        foreach (var x in new[] { -1.15f, 1.15f })
            Toon.Add(g, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.05f, Height = 2.3f, RadialSegments = 6 }, Wood.Darkened(0.15f), new Vector3(x, 1.15f, -0.45f));
        for (var i = 0; i < 6; i++)
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.42f, 0.08f, 1.4f) }, i % 2 == 0 ? Toon.Mint : Toon.Cream,
                new Vector3(-1.05f + i * 0.42f, 2.35f, -0.1f)).Rotation = new Vector3(0.25f, 0, 0);
        Solid(g, new BoxShape3D { Size = new Vector3(2.4f, 1, 1f) }, Vector3.Up * 0.5f);
    }

    /// Six lamp posts in two rows down the path, two steps apart; warm lights.
    void Lamps(Node3D g)
    {
        foreach (var x in new[] { 0f, -3.4f })
        foreach (var z in new[] { -6f, 0f, 6f })
        {
            var at = new Vector3(x, 0, z);
            Toon.Add(g, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.09f, Height = 2.4f, RadialSegments = 6 }, Toon.Ink.Lightened(0.25f), at + Vector3.Up * 1.2f);
            Toon.Add(g, new SphereMesh { Radius = 0.22f, Height = 0.4f, RadialSegments = 8, Rings = 4 }, Toon.Butter.Lightened(0.3f), at + Vector3.Up * 2.5f, false);
            Toon.Add(g, new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.3f, Height = 0.15f, RadialSegments = 6 }, Toon.Ink.Lightened(0.25f), at + Vector3.Up * 2.75f);
            g.AddChild(new OmniLight3D { Position = at + Vector3.Up * 2.4f, LightColor = new Color("#ffd9a0"), LightEnergy = 1.6f, OmniRange = 5.5f });
            Solid(g, new CylinderShape3D { Radius = 0.12f, Height = 2.4f }, at + Vector3.Up * 1.2f);
        }
    }

    /// An open wooden frame under a pale glass roof (the toon shader has no see-through), green rows inside.
    void Greenhouse(Node3D g)
    {
        Toon.Add(g, new BoxMesh { Size = new Vector3(3.2f, 0.2f, 2.4f) }, Wood, Vector3.Up * 0.1f);
        Toon.Add(g, new PrismMesh { Size = new Vector3(3.3f, 0.8f, 2.5f) }, new Color("#cfeeff"), Vector3.Up * 2.1f);
        foreach (var x in new[] { -1.5f, 0f, 1.5f })
        foreach (var z in new[] { -1.1f, 1.1f })
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.08f, 1.6f, 0.08f) }, Wood.Darkened(0.15f), new Vector3(x, 0.9f, z));
        foreach (var z in new[] { -0.5f, 0.5f }) // planted rows
        for (var i = 0; i < 5; i++)
            Toon.Add(g, new SphereMesh { Radius = 0.16f, Height = 0.26f, RadialSegments = 6, Rings = 3 },
                i % 2 == 0 ? Toon.Grass.Darkened(0.1f) : Toon.Pink, new Vector3(-1.1f + i * 0.55f, 0.35f, z));
        Solid(g, new BoxShape3D { Size = new Vector3(3.2f, 2f, 2.4f) }, Vector3.Up * 1f);
    }

    /// A tall stone tower with an open top and a golden bell.
    void BellTower(Node3D g)
    {
        var stone = new Color("#d8d0e8");
        Toon.Add(g, new BoxMesh { Size = new Vector3(1.6f, 3f, 1.6f) }, stone, Vector3.Up * 1.5f);
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.5f, 0.9f, 0.06f) }, Wood.Darkened(0.2f), new Vector3(0, 0.45f, 0.81f)); // door
        foreach (var x in new[] { -0.7f, 0.7f })
        foreach (var z in new[] { -0.7f, 0.7f })
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.2f, 1.2f, 0.2f) }, stone, new Vector3(x, 3.6f, z));
        Toon.Add(g, new PrismMesh { Size = new Vector3(1.9f, 0.9f, 1.9f) }, Toon.Pink, Vector3.Up * 4.65f);
        Toon.Add(g, new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.38f, Height = 0.6f, RadialSegments = 10 }, Toon.Butter.Darkened(0.05f), Vector3.Up * 3.6f);
        Toon.Add(g, new SphereMesh { Radius = 0.08f, Height = 0.16f, RadialSegments = 6, Rings = 3 }, Toon.Butter.Darkened(0.2f), Vector3.Up * 3.25f);
        Solid(g, new BoxShape3D { Size = new Vector3(1.6f, 3f, 1.6f) }, Vector3.Up * 1.5f);
    }

    void Statue(Node3D g)
    {
        Toon.Add(g, new CylinderMesh { TopRadius = 1.1f, BottomRadius = 1.3f, Height = 0.5f, RadialSegments = 8 }, new Color("#c8c0d8"), Vector3.Up * 0.25f);
        Toon.Add(g, new BoxMesh { Size = new Vector3(1f, 1f, 1f) }, new Color("#d8d0e8"), Vector3.Up * 1f);
        var gold = Toon.Butter.Darkened(0.05f);
        Toon.Add(g, new SphereMesh { Radius = 0.45f, Height = 0.8f, RadialSegments = 10, Rings = 5 }, gold, Vector3.Up * 1.9f); // body
        Toon.Add(g, new SphereMesh { Radius = 0.55f, Height = 1f, RadialSegments = 12, Rings = 6 }, gold, Vector3.Up * 2.75f); // big chibi head
        foreach (var x in new[] { -0.35f, 0.35f }) // round ears
            Toon.Add(g, new SphereMesh { Radius = 0.18f, Height = 0.36f, RadialSegments = 8, Rings = 4 }, gold, new Vector3(x, 3.25f, 0));
        Toon.Add(g, new PrismMesh { Size = new Vector3(0.5f, 0.35f, 0.08f) }, Toon.Pink, new Vector3(0, 3.55f, 0)); // little crown
        g.AddChild(Sign(L.T("Project_statue"), 4.2f, Toon.Butter));
        Solid(g, new CylinderShape3D { Radius = 1.2f, Height = 2 }, Vector3.Up * 1);
    }
}
