using Godot;

namespace ByteRPG;

/// The town shop: a market stall with a striped awning. F opens today's stock (see Shop).
[Tool, GlobalClass]
public partial class ShopStall : Prop
{
    protected override void Build(Node3D g)
    {
        AddToGroup("shop");
        var wood = new Color("#c9a27e");
        Toon.Add(g, new BoxMesh { Size = new Vector3(2.4f, 0.9f, 0.9f) }, wood, Vector3.Up * 0.45f);
        Toon.Add(g, new BoxMesh { Size = new Vector3(2.5f, 0.08f, 1.0f) }, Toon.Cream, Vector3.Up * 0.94f);
        foreach (var x in new[] { -1.15f, 1.15f })
            Toon.Add(g, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.06f, Height = 2.3f, RadialSegments = 6 },
                wood.Darkened(0.15f), new Vector3(x, 1.15f, -0.35f));
        for (var i = 0; i < 6; i++) // striped awning
        {
            var m = Toon.Add(g, new BoxMesh { Size = new Vector3(0.42f, 0.06f, 1.3f) },
                i % 2 == 0 ? Toon.Pink : Colors.White, new Vector3(-1.05f + i * 0.42f, 2.3f, 0.05f));
            m.Rotation = new Vector3(-0.25f, 0, 0);
        }

        // goods on the counter
        Toon.Add(g, new SphereMesh { Radius = 0.12f, Height = 0.24f, RadialSegments = 10, Rings = 5 },
            new Color("#ff6f5c"), new Vector3(-0.6f, 1.08f, 0.1f));
        Toon.Add(g, new SphereMesh { Radius = 0.14f, Height = 0.28f, RadialSegments = 10, Rings = 5 },
            new Color("#ff9a3c"), new Vector3(-0.25f, 1.1f, 0.05f));
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.3f, 0.2f, 0.2f) }, new Color("#c9a27e").Lightened(0.2f),
            new Vector3(0.45f, 1.08f, 0.1f));
        g.AddChild(new Label3D
        {
            Text = L.T("Sign_Shop"), Position = Vector3.Up * 2.9f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 30, OutlineSize = 8,
            PixelSize = 0.01f, Modulate = Toon.Butter, OutlineModulate = Toon.Ink,
        });
        Solid(g, new BoxShape3D { Size = new Vector3(2.4f, 1, 0.9f) }, Vector3.Up * 0.5f);
    }
}