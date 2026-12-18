using Godot;

namespace Bytebloom;

/// A fenced pen on the farm where the farm animals live (see Animals). The fence is low and has a wide gate,
/// so you can walk in to pet them; the sign at the gate opens the pen menu.
[Tool, GlobalClass]
public partial class AnimalPen : Prop
{
    public const float W = 9, D = 6;

    protected override void Build(Node3D g)
    {
        AddToGroup("animal_pen");
        var wood = new Color("#e8d3b5");
        for (var i = 0; i <= 12; i++) // round fence posts all around, with a gap for the gate in front
        {
            var t = i / 12f;
            foreach (var p in new[]
                     {
                         new Vector3(-W / 2 + t * W, 0, -D / 2), new Vector3(-W / 2 + t * W, 0, D / 2),
                         new Vector3(-W / 2, 0, -D / 2 + t * D), new Vector3(W / 2, 0, -D / 2 + t * D),
                     })
                if (!(Mathf.IsEqualApprox(p.Z, D / 2) && Mathf.Abs(p.X) < 1.2f))
                    Post(g, 0.06f, 0.6f, p, wood);
        }

        foreach (var y in new[] { 0.28f, 0.48f }) // two rails
        foreach (var (pos, size) in new[]
                 {
                     (new Vector3(0, y, -D / 2), new Vector3(W, 0.06f, 0.05f)),
                     (new Vector3(-W / 2, y, 0), new Vector3(0.05f, 0.06f, D)),
                     (new Vector3(W / 2, y, 0), new Vector3(0.05f, 0.06f, D)),
                     (new Vector3(-(W / 2 + 1.2f) / 2, y, D / 2), new Vector3(W / 2 - 1.2f, 0.06f, 0.05f)),
                     (new Vector3((W / 2 + 1.2f) / 2, y, D / 2), new Vector3(W / 2 - 1.2f, 0.06f, 0.05f)),
                 })
            Toon.Add(g, new BoxMesh { Size = size }, wood.Darkened(0.05f), pos, false);
        // a little red coop just behind the back fence: eaves, a round window and a ramp
        var coop = new Vector3(-W / 2 + 1.6f, 0, -D / 2 - 1.1f);
        var red = new Color("#ff9a8a");
        Toon.Add(g, new BoxMesh { Size = new Vector3(2f, 1.3f, 1.6f) }, red, coop + Vector3.Up * 0.65f);
        Toon.Add(g, new PrismMesh { Size = new Vector3(2.5f, 0.75f, 2.0f) }, Toon.Cream, coop + Vector3.Up * 1.67f);
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.6f, 0.7f, 0.05f) }, new Color("#c97a6a"),
            coop + new Vector3(0.3f, 0.35f, 0.81f), false); // door
        Toon.Add(g, new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.2f, Height = 0.05f, RadialSegments = 18 },
            Toon.Cream, coop + new Vector3(-0.5f, 0.85f, 0.81f), false).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
        Toon.Add(g, new CylinderMesh { TopRadius = 0.14f, BottomRadius = 0.14f, Height = 0.06f, RadialSegments = 18 },
            Toon.Sky, coop + new Vector3(-0.5f, 0.85f, 0.82f), false).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.5f, 0.05f, 0.7f) }, wood,
            coop + new Vector3(0.3f, 0.16f, 1.1f)).Rotation = new Vector3(0.4f, 0, 0); // ramp
        Solid(g, new BoxShape3D { Size = new Vector3(2f, 1.3f, 1.6f) }, coop + Vector3.Up * 0.65f);
        var gate = new Node3D { Name = "Gate", Position = new Vector3(1.8f, 0, D / 2 + 0.4f) };
        gate.AddToGroup("animal_pen_gate");
        g.AddChild(gate);
        Post(gate, 0.05f, 1f, Vector3.Zero, wood.Darkened(0.2f));
        Board(gate, new Vector2(0.72f, 0.42f), Vector3.Up * 1.1f, wood);
        gate.AddChild(new Label3D
        {
            Text = L.T("Sign_Pen"), Position = Vector3.Up * 1.8f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 24, OutlineSize = 8, PixelSize = 0.01f, Modulate = Toon.Cream, OutlineModulate = Toon.Ink,
        });
    }
}
