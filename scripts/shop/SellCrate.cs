using Godot;

namespace Bytebloom;

/// Put things you want to sell in here; they're paid out the next morning (see Shop).
[Tool, GlobalClass]
public partial class SellCrate : Prop
{
    protected override void Build(Node3D g)
    {
        AddToGroup("sell_crate");
        Toon.Add(g, new BoxMesh { Size = new Vector3(1.1f, 0.7f, 0.8f) }, Wood, Vector3.Up * 0.35f);
        for (var i = 0; i < 4; i++) // plank seams on the front
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.02f, 0.66f, 0.02f) }, Wood.Darkened(0.25f),
                new Vector3(-0.42f + i * 0.28f, 0.35f, 0.405f), false);
        foreach (var x in new[] { -0.55f, 0.55f }) // corner battens
        foreach (var z in new[] { -0.4f, 0.4f })
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.1f, 0.72f, 0.1f) }, Wood.Darkened(0.2f),
                new Vector3(x, 0.36f, z));
        var lid = Toon.Add(g, new BoxMesh { Size = new Vector3(1.18f, 0.08f, 0.88f) }, Wood.Lightened(0.1f),
            new Vector3(0, 0.78f, -0.15f));
        lid.Rotation = new Vector3(-0.35f, 0, 0);
        Toon.Add(g, new CylinderMesh { TopRadius = 0.14f, BottomRadius = 0.14f, Height = 0.03f, RadialSegments = 20 },
            Toon.Butter, new Vector3(0, 0.45f, 0.42f)).Rotation = new Vector3(Mathf.Pi / 2, 0, 0); // coin badge
        Toon.Add(g, new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.08f, Height = 0.035f, RadialSegments = 16 },
            Toon.Butter.Darkened(0.15f), new Vector3(0, 0.45f, 0.43f), false).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
        g.AddChild(new Label3D
        {
            Text = L.T("Sign_SellCrate"), Position = Vector3.Up * 1.5f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 24, OutlineSize = 8,
            PixelSize = 0.01f, Modulate = Toon.Butter, OutlineModulate = Toon.Ink,
        });
        Solid(g, new BoxShape3D { Size = new Vector3(1.1f, 0.8f, 0.8f) }, Vector3.Up * 0.4f);
    }
}