using Godot;

namespace Bytebloom;

/// The town shop: a market stall with a striped awning. F opens today's stock (see Shop).
[Tool, GlobalClass]
public partial class ShopStall : Prop
{
    protected override void Build(Node3D g)
    {
        AddToGroup("shop");
        Toon.Add(g, new BoxMesh { Size = new Vector3(2.4f, 0.9f, 0.9f) }, Wood, Vector3.Up * 0.45f);
        for (var i = 0; i < 5; i++) // plank seams on the counter front
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.02f, 0.86f, 0.02f) }, Wood.Darkened(0.25f),
                new Vector3(-0.96f + i * 0.48f, 0.45f, 0.455f), false);
        Toon.Add(g, new BoxMesh { Size = new Vector3(2.56f, 0.1f, 1.04f) }, Toon.Cream, Vector3.Up * 0.95f);
        foreach (var x in new[] { -1.15f, 1.15f })
            Post(g, 0.06f, 2.25f, new Vector3(x, 0, -0.35f));
        Awning(g, 2.6f, 2.3f, 0.05f, -0.25f, Toon.Pink, Colors.White);
        // goods on the counter: a basket of apples, oranges, a crate of bread
        Toon.Add(g, new CylinderMesh { TopRadius = 0.26f, BottomRadius = 0.2f, Height = 0.16f, RadialSegments = 16 },
            Wood.Lightened(0.2f), new Vector3(-0.55f, 1.08f, 0.1f));
        foreach (var (x, z) in new[] { (-0.65f, 0.05f), (-0.47f, 0.15f), (-0.55f, -0.02f) })
            Toon.Add(g, new SphereMesh { Radius = 0.1f, Height = 0.2f, RadialSegments = 12, Rings = 6 },
                new Color("#ff6f5c"), new Vector3(x, 1.2f, z));
        foreach (var x in new[] { -0.05f, 0.18f })
            Toon.Add(g, new SphereMesh { Radius = 0.12f, Height = 0.24f, RadialSegments = 12, Rings = 6 },
                new Color("#ff9a3c"), new Vector3(x, 1.12f, 0.08f));
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.36f, 0.16f, 0.26f) }, Wood.Lightened(0.1f),
            new Vector3(0.65f, 1.08f, 0.1f));
        foreach (var x in new[] { 0.57f, 0.73f })
            Toon.Add(g, new CapsuleMesh { Radius = 0.06f, Height = 0.24f, RadialSegments = 10, Rings = 3 },
                new Color("#e8b77a"), new Vector3(x, 1.2f, 0.1f)).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
        g.AddChild(new Label3D
        {
            Text = L.T("Sign_Shop"), Position = Vector3.Up * 2.9f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 30, OutlineSize = 8,
            PixelSize = 0.01f, Modulate = Toon.Butter, OutlineModulate = Toon.Ink,
        });
        Solid(g, new BoxShape3D { Size = new Vector3(2.4f, 1, 0.9f) }, Vector3.Up * 0.5f);
    }
}