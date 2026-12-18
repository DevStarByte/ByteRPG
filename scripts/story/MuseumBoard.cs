using Godot;

namespace Bytebloom;

/// The town's collection board: donate fish, crops and finds (see Villagers). One of each, for the whole world.
[Tool, GlobalClass]
public partial class MuseumBoard : Prop
{
    protected override void Build(Node3D g)
    {
        AddToGroup("museum");
        foreach (var x in new[] { -0.95f, 0.95f })
            Post(g, 0.08f, 1.95f, new Vector3(x, 0, 0));
        Board(g, new Vector2(1.8f, 1.0f), Vector3.Up * 1.35f, Toon.Cream);
        var colors = new[] { Toon.Sky, Toon.Pink, Toon.Mint, Toon.Butter, Toon.Lilac, Toon.Peach };
        for (var i = 0; i < 6; i++) // pinned "exhibits"
        {
            var at = new Vector3(-0.55f + i % 3 * 0.55f, 1.55f - i / 3 * 0.42f, 0.09f);
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.36f, 0.3f, 0.02f) }, colors[i], at, false);
            Pin(g, at + new Vector3(0, 0.12f, 0.02f), Toon.Ink.Lightened(0.4f));
        }

        Toon.Add(g, new PrismMesh { Size = new Vector3(2.4f, 0.45f, 0.4f) }, Toon.Lilac, Vector3.Up * 2.17f);
        Toon.Add(g, new BoxMesh { Size = new Vector3(2.4f, 0.06f, 0.42f) }, Toon.Cream, Vector3.Up * 1.94f);
        g.AddChild(new Label3D
        {
            Text = L.T("Museum_Title"), Position = Vector3.Up * 2.75f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 26, OutlineSize = 8,
            PixelSize = 0.01f, Modulate = Toon.Lilac.Lightened(0.3f), OutlineModulate = Toon.Ink,
        });
        Solid(g, new BoxShape3D { Size = new Vector3(2.0f, 2, 0.3f) }, Vector3.Up * 1);
    }
}