using Godot;

namespace Bytebloom;

/// The town's request board: three villager requests a day (see Requests).
[Tool, GlobalClass]
public partial class RequestBoard : Prop
{
    protected override void Build(Node3D g)
    {
        AddToGroup("request_board");
        foreach (var x in new[] { -0.85f, 0.85f })
            Post(g, 0.07f, 1.85f, new Vector3(x, 0, 0));
        Board(g, new Vector2(1.6f, 0.85f), Vector3.Up * 1.3f, Wood.Lightened(0.15f));
        Toon.Add(g, new PrismMesh { Size = new Vector3(2.2f, 0.4f, 0.4f) }, Toon.Pink, Vector3.Up * 2.05f);
        Toon.Add(g, new BoxMesh { Size = new Vector3(2.2f, 0.06f, 0.42f) }, Toon.Cream, Vector3.Up * 1.84f);
        foreach (var (x, y, c, pin) in new[]
                 {
                     (-0.5f, 1.35f, Toon.Cream, Toon.Pink), (0.05f, 1.22f, Toon.Butter.Lightened(0.4f), Toon.Sky),
                     (0.55f, 1.38f, Toon.Mint.Lightened(0.4f), Toon.Butter)
                 })
        {
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.4f, 0.45f, 0.02f) }, c, new Vector3(x, y, 0.09f), false)
                .Rotation = new Vector3(0, 0, x * 0.08f);
            Pin(g, new Vector3(x, y + 0.17f, 0.11f), pin);
        }

        g.AddChild(new Label3D
        {
            Text = L.T("Sign_Requests"), Position = Vector3.Up * 2.6f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 24, OutlineSize = 8, PixelSize = 0.01f, Modulate = Toon.Butter, OutlineModulate = Toon.Ink,
        });
        Solid(g, new BoxShape3D { Size = new Vector3(1.8f, 1.8f, 0.3f) }, Vector3.Up * 0.9f);
    }
}
