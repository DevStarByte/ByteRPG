using Godot;

namespace Bytebloom;

/// The town mailbox: everyone's letters arrive here (see Mail).
[Tool, GlobalClass]
public partial class Mailbox : Prop
{
    protected override void Build(Node3D g)
    {
        AddToGroup("mailbox");
        Toon.Add(g, new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.26f, Height = 0.12f, RadialSegments = 14 },
            new Color("#c8bfd6"), Vector3.Up * 0.06f); // stone foot
        Post(g, 0.07f, 0.95f, Vector3.Up * 0.1f);
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.5f, 0.25f, 0.7f) }, Toon.Sky, Vector3.Up * 1.2f);
        Toon.Add(g, new CylinderMesh { TopRadius = 0.25f, BottomRadius = 0.25f, Height = 0.7f, RadialSegments = 20 },
            Toon.Sky, Vector3.Up * 1.32f).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
        Toon.Add(g, new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.2f, Height = 0.02f, RadialSegments = 20 },
            Toon.Sky.Darkened(0.2f), new Vector3(0, 1.28f, 0.36f), false).Rotation = new Vector3(Mathf.Pi / 2, 0, 0); // door
        Toon.Add(g, new SphereMesh { Radius = 0.04f, Height = 0.08f, RadialSegments = 8, Rings = 4 }, Toon.Butter,
            new Vector3(0, 1.3f, 0.38f), false); // knob
        Toon.Add(g, new CylinderMesh { TopRadius = 0.015f, BottomRadius = 0.015f, Height = 0.4f, RadialSegments = 6 },
            Toon.Ink.Lightened(0.3f), new Vector3(0.28f, 1.45f, -0.1f), false);
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.03f, 0.16f, 0.22f) }, Toon.Pink, new Vector3(0.28f, 1.58f, -0.2f)); // flag
        g.AddChild(new Label3D
        {
            Text = L.T("Sign_Mail"), Position = Vector3.Up * 2.1f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 24, OutlineSize = 8, PixelSize = 0.01f, Modulate = Toon.Sky.Lightened(0.3f), OutlineModulate = Toon.Ink,
        });
        Solid(g, new BoxShape3D { Size = new Vector3(0.5f, 1.6f, 0.7f) }, Vector3.Up * 0.8f);
    }
}
