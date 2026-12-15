using Godot;

namespace ByteRPG;

/// The town's request board: three villager requests a day (see Requests).
[Tool, GlobalClass]
public partial class RequestBoard : Prop
{
    protected override void Build(Node3D g)
    {
        AddToGroup("request_board");
        var wood = new Color("#c9a27e");
        foreach (var x in new[] { -0.8f, 0.8f })
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.12f, 1.8f, 0.12f) }, wood.Darkened(0.2f), new Vector3(x, 0.9f, 0));
        Toon.Add(g, new BoxMesh { Size = new Vector3(1.8f, 1f, 0.1f) }, wood, Vector3.Up * 1.3f);
        Toon.Add(g, new PrismMesh { Size = new Vector3(2.1f, 0.4f, 0.3f) }, Toon.Pink, Vector3.Up * 2f);
        foreach (var (x, y, c) in new[] { (-0.5f, 1.4f, Toon.Cream), (0.05f, 1.25f, Toon.Butter.Lightened(0.4f)), (0.55f, 1.4f, Toon.Mint.Lightened(0.4f)) })
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.4f, 0.45f, 0.02f) }, c, new Vector3(x, y, 0.06f), false);
        g.AddChild(new Label3D
        {
            Text = L.T("Sign_Requests"), Position = Vector3.Up * 2.6f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 24, OutlineSize = 8, PixelSize = 0.01f, Modulate = Toon.Butter, OutlineModulate = Toon.Ink,
        });
        Solid(g, new BoxShape3D { Size = new Vector3(1.8f, 1.8f, 0.3f) }, Vector3.Up * 0.9f);
    }
}
