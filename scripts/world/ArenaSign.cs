using Godot;

namespace ByteRPG;

/// Sign that starts a snowball fight. Press F next to it.
[Tool, GlobalClass]
public partial class ArenaSign : Prop
{
    public const float Range = 2.4f;

    protected override void Build(Node3D g)
    {
        AddToGroup("arena_sign");
        var wood = new Color("#c9a27e");
        foreach (var x in new[] { -0.6f, 0.6f })
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.1f, 1.4f, 0.1f) }, wood, new Vector3(x, 0.7f, 0));
        Toon.Add(g, new BoxMesh { Size = new Vector3(1.6f, 0.7f, 0.1f) }, Toon.Sky, new Vector3(0, 1.3f, 0));
        g.AddChild(new Label3D
        {
            Text = L.T("Sign_Arena"), Position = new Vector3(0, 1.3f, 0.07f), FontSize = 22, PixelSize = 0.01f,
            Modulate = Toon.Ink, OutlineSize = 0, Font = Ui.Display
        });
        Solid(g, new BoxShape3D { Size = new Vector3(1.6f, 1.6f, 0.3f) }, Vector3.Up * 0.8f);
    }
}