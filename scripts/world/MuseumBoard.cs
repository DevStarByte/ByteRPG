using Godot;

namespace ByteRPG;

/// The town's collection board: donate fish, crops and finds (see Villagers). One of each, for the whole world.
[Tool, GlobalClass]
public partial class MuseumBoard : Prop
{
    protected override void Build(Node3D g)
    {
        AddToGroup("museum");
        var wood = new Color("#c9a27e");
        foreach (var x in new[] { -0.9f, 0.9f })
            Toon.Add(g, new CylinderMesh { TopRadius = 0.07f, BottomRadius = 0.07f, Height = 1.9f, RadialSegments = 6 },
                wood.Darkened(0.15f), new Vector3(x, 0.95f, 0));
        Toon.Add(g, new BoxMesh { Size = new Vector3(2.0f, 1.2f, 0.1f) }, wood, Vector3.Up * 1.35f);
        Toon.Add(g, new BoxMesh { Size = new Vector3(1.8f, 1.0f, 0.04f) }, Toon.Cream, new Vector3(0, 1.35f, 0.06f),
            false);
        var colors = new[] { Toon.Sky, Toon.Pink, Toon.Mint, Toon.Butter, Toon.Lilac, Toon.Peach };
        for (var i = 0; i < 6; i++) // pinned "exhibits"
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.36f, 0.3f, 0.02f) }, colors[i],
                new Vector3(-0.55f + i % 3 * 0.55f, 1.55f - i / 3 * 0.42f, 0.09f), false);
        Toon.Add(g, new PrismMesh { Size = new Vector3(2.3f, 0.4f, 0.3f) }, Toon.Lilac, Vector3.Up * 2.15f);
        g.AddChild(new Label3D
        {
            Text = L.T("Museum_Title"), Position = Vector3.Up * 2.75f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 26, OutlineSize = 8,
            PixelSize = 0.01f, Modulate = Toon.Lilac.Lightened(0.3f), OutlineModulate = Toon.Ink,
        });
        Solid(g, new BoxShape3D { Size = new Vector3(2.0f, 2, 0.3f) }, Vector3.Up * 1);
    }
}