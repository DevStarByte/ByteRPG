using Godot;

namespace ByteRPG;

/// The town mailbox: everyone's letters arrive here (see Mail).
[Tool, GlobalClass]
public partial class Mailbox : Prop
{
    protected override void Build(Node3D g)
    {
        AddToGroup("mailbox");
        var wood = new Color("#c9a27e");
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.14f, 1f, 0.14f) }, wood, Vector3.Up * 0.5f);
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.5f, 0.4f, 0.7f) }, Toon.Sky, Vector3.Up * 1.15f);
        Toon.Add(g, new CylinderMesh { TopRadius = 0.25f, BottomRadius = 0.25f, Height = 0.7f, RadialSegments = 10 }, Toon.Sky,
            Vector3.Up * 1.35f).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.04f, 0.35f, 0.16f) }, Toon.Pink, new Vector3(0.28f, 1.45f, -0.1f)); // flag
        g.AddChild(new Label3D
        {
            Text = L.T("Sign_Mail"), Position = Vector3.Up * 2.1f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 24, OutlineSize = 8, PixelSize = 0.01f, Modulate = Toon.Sky.Lightened(0.3f), OutlineModulate = Toon.Ink,
        });
        Solid(g, new BoxShape3D { Size = new Vector3(0.5f, 1.6f, 0.7f) }, Vector3.Up * 0.8f);
    }
}
