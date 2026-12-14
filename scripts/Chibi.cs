using Godot;

namespace ByteRPG;

/// Placeholder chibi built from low-poly primitives. Faces -Z. Swap for a real model later by replacing Build().
public partial class Chibi : Node3D
{
    public Color BodyColor = Toon.Pink;
    public bool Walking;
    Node3D _rig = null!;
    double _t;

    public Chibi() { }
    public Chibi(Color c) => BodyColor = c;

    public override void _Ready() => Build();

    static SphereMesh Ball(float r) => new() { Radius = r, Height = r * 2, RadialSegments = 12, Rings = 6 };

    void Build()
    {
        _rig = new Node3D();
        AddChild(_rig);
        var c = BodyColor;
        // body, feet, arms
        Toon.Add(_rig, new CapsuleMesh { Radius = 0.26f, Height = 0.7f, RadialSegments = 10, Rings = 2 }, c, new Vector3(0, 0.42f, 0));
        foreach (var s in new[] { -1, 1 })
        {
            Toon.Add(_rig, Ball(0.12f), Toon.Ink.Lightened(0.35f), new Vector3(s * 0.12f, 0.08f, -0.04f));
            Toon.Add(_rig, Ball(0.1f), c, new Vector3(s * 0.3f, 0.45f, 0));
        }
        // head with round ears
        var head = new Node3D { Position = new Vector3(0, 1.02f, 0) };
        _rig.AddChild(head);
        Toon.Add(head, Ball(0.44f), c, Vector3.Zero);
        foreach (var s in new[] { -1, 1 })
        {
            Toon.Add(head, Ball(0.14f), c, new Vector3(s * 0.28f, 0.34f, 0.02f));
            Toon.Add(head, Ball(0.08f), Toon.Pink.Darkened(0.05f), new Vector3(s * 0.28f, 0.35f, -0.07f), false);
            var eye = Toon.Add(head, Ball(0.075f), Toon.Ink, new Vector3(s * 0.16f, -0.02f, -0.39f), false);
            eye.Scale = new Vector3(1, 1.3f, 0.5f);
            Toon.Add(head, Ball(0.025f), Colors.White, new Vector3(s * 0.16f + 0.02f, 0.02f, -0.43f), false);
            var cheek = Toon.Add(head, Ball(0.06f), new Color("#ff8fb8"), new Vector3(s * 0.27f, -0.14f, -0.33f), false);
            cheek.Scale = new Vector3(1.2f, 0.6f, 0.4f);
        }
    }

    public override void _Process(double delta)
    {
        // little hop while walking, gentle breathing while idle
        _t += delta * (Walking ? 12 : 2.5);
        _rig.Position = new Vector3(0, Walking ? Mathf.Abs(Mathf.Sin((float)_t)) * 0.12f : 0, 0);
        _rig.Scale = new Vector3(1, 1 + Mathf.Sin((float)_t) * (Walking ? 0.0f : 0.02f), 1);
    }
}
