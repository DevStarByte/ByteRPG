using Godot;

namespace ByteRPG;

/// The festival tent with bunting; it only stands in town on festival days (see Festivals).
[Tool, GlobalClass]
public partial class FestivalBooth : PopUpProp
{
    protected override bool ShowNow(Game g) => Festivals.Today(g.Sky.DayCount);

    protected override void Build(Node3D g)
    {
        RemoveFromGroup("festival");
        if (!Shown) return;
        AddToGroup("festival");
        var season = Game(this) is { } game ? game.Sky.Season : 0;
        var stripe = Calendar.SeasonColors[season];
        var wood = new Color("#c9a27e");
        Toon.Add(g, new BoxMesh { Size = new Vector3(2.4f, 0.9f, 0.9f) }, wood, Vector3.Up * 0.45f);
        Toon.Add(g, new BoxMesh { Size = new Vector3(2.5f, 0.08f, 1f) }, Toon.Cream, Vector3.Up * 0.94f, false);
        foreach (var x in new[] { -1.15f, 1.15f })
            Toon.Add(g, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.05f, Height = 2.2f, RadialSegments = 6 }, wood, new Vector3(x, 1.1f, -0.4f));
        for (var i = 0; i < 6; i++) // striped roof
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.42f, 0.08f, 1.3f) }, i % 2 == 0 ? stripe : Toon.Cream,
                new Vector3(-1.05f + i * 0.42f, 2.25f, -0.1f)).Rotation = new Vector3(0.25f, 0, 0);
        for (var i = 0; i < 9; i++) // bunting between two poles
        {
            var x = -4 + i;
            Toon.Add(g, new PrismMesh { Size = new Vector3(0.35f, 0.4f, 0.03f) },
                new[] { Toon.Pink, Toon.Butter, Toon.Mint, Toon.Sky }[i % 4],
                new Vector3(x, 2.9f - 0.15f * Mathf.Cos((x / 4f) * Mathf.Pi / 2), 0.4f), false).Rotation = new Vector3(0, 0, Mathf.Pi);
        }
        foreach (var x in new[] { -4.4f, 4.4f })
            Toon.Add(g, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.06f, Height = 3.2f, RadialSegments = 6 }, wood, new Vector3(x, 1.6f, 0.4f));
        g.AddChild(Sign(L.T("Festival_" + season), 3.4f, Toon.Butter));
        Solid(g, new BoxShape3D { Size = new Vector3(2.4f, 1, 0.9f) }, Vector3.Up * 0.5f);
    }
}
