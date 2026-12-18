using Godot;

namespace Bytebloom;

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
        Toon.Add(g, new BoxMesh { Size = new Vector3(2.4f, 0.9f, 0.9f) }, Wood, Vector3.Up * 0.45f);
        Toon.Add(g, new BoxMesh { Size = new Vector3(2.56f, 0.1f, 1.04f) }, Toon.Cream, Vector3.Up * 0.95f, false);
        foreach (var x in new[] { -1.15f, 1.15f })
            Post(g, 0.05f, 2.15f, new Vector3(x, 0, -0.4f));
        Awning(g, 2.6f, 2.25f, -0.1f, 0.25f, stripe, Toon.Cream);
        for (var i = 0; i < 9; i++) // bunting between two poles
        {
            var x = -4 + i;
            Toon.Add(g, new PrismMesh { Size = new Vector3(0.35f, 0.4f, 0.03f) },
                new[] { Toon.Pink, Toon.Butter, Toon.Mint, Toon.Sky }[i % 4],
                new Vector3(x, 2.9f - 0.15f * Mathf.Cos((x / 4f) * Mathf.Pi / 2), 0.4f), false).Rotation =
                new Vector3(0, 0, Mathf.Pi);
        }

        foreach (var x in new[] { -4.4f, 4.4f })
            Post(g, 0.06f, 3.15f, new Vector3(x, 0, 0.4f));
        g.AddChild(Sign(L.T("Festival_" + season), 3.4f, Toon.Butter));
        Solid(g, new BoxShape3D { Size = new Vector3(2.4f, 1, 0.9f) }, Vector3.Up * 0.5f);
    }
}
