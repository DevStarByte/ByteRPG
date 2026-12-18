using Godot;

namespace Bytebloom;

/// Sign that starts a snowball fight. Press F next to it.
[Tool, GlobalClass]
public partial class ArenaSign : Prop
{
    public const float Range = 2.4f;

    protected override void Build(Node3D g)
    {
        AddToGroup("arena_sign");
        foreach (var x in new[] { -0.65f, 0.65f })
            Post(g, 0.06f, 1.45f, new Vector3(x, 0, 0));
        Board(g, new Vector2(1.5f, 0.62f), new Vector3(0, 1.3f, 0), Toon.Sky);
        g.AddChild(new Label3D
        {
            Text = L.T("Sign_Arena"), Position = new Vector3(0, 1.3f, 0.09f), FontSize = 22, PixelSize = 0.01f,
            Modulate = Toon.Ink, OutlineSize = 0, Font = Ui.Display
        });
        Solid(g, new BoxShape3D { Size = new Vector3(1.6f, 1.6f, 0.3f) }, Vector3.Up * 0.8f);
    }
}