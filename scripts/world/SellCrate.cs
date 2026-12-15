using Godot;

namespace ByteRPG;

/// Put things you want to sell in here; they're paid out the next morning (see Shop).
[Tool, GlobalClass]
public partial class SellCrate : Prop
{
    protected override void Build(Node3D g)
    {
        AddToGroup("sell_crate");
        var wood = new Color("#c9a27e");
        Toon.Add(g, new BoxMesh { Size = new Vector3(1.1f, 0.7f, 0.8f) }, wood, Vector3.Up * 0.35f);
        foreach (var y in new[] { 0.2f, 0.5f })
            Toon.Add(g, new BoxMesh { Size = new Vector3(1.14f, 0.08f, 0.84f) }, wood.Darkened(0.2f), Vector3.Up * y,
                false);
        var lid = Toon.Add(g, new BoxMesh { Size = new Vector3(1.15f, 0.08f, 0.85f) }, wood.Lightened(0.1f),
            new Vector3(0, 0.78f, -0.15f));
        lid.Rotation = new Vector3(-0.35f, 0, 0);
        Toon.Add(g, new CylinderMesh { TopRadius = 0.14f, BottomRadius = 0.14f, Height = 0.03f, RadialSegments = 10 },
            Toon.Butter, new Vector3(0, 0.45f, 0.41f)).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
        g.AddChild(new Label3D
        {
            Text = L.T("Sign_SellCrate"), Position = Vector3.Up * 1.5f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 24, OutlineSize = 8,
            PixelSize = 0.01f, Modulate = Toon.Butter, OutlineModulate = Toon.Ink,
        });
        Solid(g, new BoxShape3D { Size = new Vector3(1.1f, 0.8f, 0.8f) }, Vector3.Up * 0.4f);
    }
}