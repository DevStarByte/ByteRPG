using Godot;

namespace ByteRPG;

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
        for (var i = 0; i <= 12; i++) // fence posts all around, with a gap for the gate in front
        {
            var t = i / 12f;
            foreach (var p in new[]
                     {
                         new Vector3(-W / 2 + t * W, 0, -D / 2), new Vector3(-W / 2 + t * W, 0, D / 2),
                         new Vector3(-W / 2, 0, -D / 2 + t * D), new Vector3(W / 2, 0, -D / 2 + t * D),
                     })
                if (!(Mathf.IsEqualApprox(p.Z, D / 2) && Mathf.Abs(p.X) < 1.2f))
                    Toon.Add(g, new BoxMesh { Size = new Vector3(0.12f, 0.6f, 0.12f) }, wood, p + Vector3.Up * 0.3f, false);
        }

        foreach (var (pos, size) in new[]
                 {
                     (new Vector3(0, 0.45f, -D / 2), new Vector3(W, 0.08f, 0.06f)),
                     (new Vector3(-W / 2, 0.45f, 0), new Vector3(0.06f, 0.08f, D)),
                     (new Vector3(W / 2, 0.45f, 0), new Vector3(0.06f, 0.08f, D)),
                     (new Vector3(-(W / 2 + 1.2f) / 2, 0.45f, D / 2), new Vector3(W / 2 - 1.2f, 0.08f, 0.06f)),
                     (new Vector3((W / 2 + 1.2f) / 2, 0.45f, D / 2), new Vector3(W / 2 - 1.2f, 0.08f, 0.06f)),
                 })
            Toon.Add(g, new BoxMesh { Size = size }, wood, pos, false);
        // a little red coop just behind the back fence, and the gate sign
        var coop = new Vector3(-W / 2 + 1.6f, 0, -D / 2 - 1.1f);
        Toon.Add(g, new BoxMesh { Size = new Vector3(2f, 1.3f, 1.6f) }, new Color("#ff9a8a"), coop + Vector3.Up * 0.65f);
        Toon.Add(g, new PrismMesh { Size = new Vector3(2.3f, 0.7f, 1.8f) }, Toon.Cream, coop + Vector3.Up * 1.65f);
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.6f, 0.7f, 0.05f) }, new Color("#c97a6a"), coop + new Vector3(0.3f, 0.35f, 0.81f), false); // door
        Solid(g, new BoxShape3D { Size = new Vector3(2f, 1.3f, 1.6f) }, coop + Vector3.Up * 0.65f);
        var gate = new Node3D { Name = "Gate", Position = new Vector3(1.8f, 0, D / 2 + 0.4f) };
        gate.AddToGroup("animal_pen_gate");
        g.AddChild(gate);
        Toon.Add(gate, new BoxMesh { Size = new Vector3(0.1f, 1f, 0.1f) }, wood.Darkened(0.2f), Vector3.Up * 0.5f);
        Toon.Add(gate, new BoxMesh { Size = new Vector3(0.8f, 0.5f, 0.06f) }, wood, Vector3.Up * 1.1f);
        gate.AddChild(new Label3D
        {
            Text = L.T("Sign_Pen"), Position = Vector3.Up * 1.8f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 24, OutlineSize = 8, PixelSize = 0.01f, Modulate = Toon.Cream, OutlineModulate = Toon.Ink,
        });
    }
}
