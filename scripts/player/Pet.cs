using Godot;

namespace ByteRPG;

/// A little companion that hops after its player. Purely visual on every peer; its nibble damage is done by the host in Slimes.
public partial class Pet : Node3D
{
    public static readonly string[] Names = { "None", "Chick", "Mini slime", "Puff" };
    public Player? Owner_;   // null = menu preview: stand still beside the chibi
    public Look Look;
    Node3D _body = null!;
    double _t;

    public override void _Ready()
    {
        _body = new Node3D();
        AddChild(_body);
        var look = Owner_?.Look ?? Look;
        SphereMesh Ball(float r) => new() { Radius = r, Height = r * 2, RadialSegments = 10, Rings = 5 };
        var c = look.Pet switch { 1 => Toon.Butter, 2 => Toon.Mint, _ => Toon.Cream };
        var body = Toon.Add(_body, Ball(0.22f), c, new Vector3(0, 0.22f, 0));
        if (look.Pet == 2) body.Scale = new Vector3(1.2f, 0.75f, 1.2f);
        foreach (var s in new[] { -1, 1 })
        {
            Toon.Add(_body, Ball(0.03f), Toon.Ink, new Vector3(s * 0.08f, 0.27f, -0.19f), false);
            if (look.Pet == 1) Toon.Add(_body, Ball(0.07f), c.Darkened(0.1f), new Vector3(s * 0.21f, 0.2f, 0)).Scale = new Vector3(0.5f, 1, 1.2f);
            if (look.Pet == 3) Toon.Add(_body, Ball(0.07f), c, new Vector3(s * 0.12f, 0.42f, 0));
        }
        if (look.Pet == 1) Toon.Add(_body, new CylinderMesh { TopRadius = 0, BottomRadius = 0.045f, Height = 0.09f, RadialSegments = 4 }, new Color("#ffad5c"), new Vector3(0, 0.22f, -0.23f), false).Rotation = new Vector3(-Mathf.Pi / 2, 0, 0);
        // dressed up: a tiny bow in the owner's outfit color
        foreach (var s in new[] { -1, 1 })
            Toon.Add(_body, Ball(0.045f), look.AccentColor, new Vector3(0.08f + s * 0.05f, 0.42f, 0), false).Scale = new Vector3(1.2f, 0.8f, 0.6f);
        if (Owner_ != null) GlobalPosition = Owner_.GlobalPosition + new Vector3(0.8f, 0, 0.6f);
        else { Position = new Vector3(-0.7f, 0, -0.3f); RotationDegrees = new Vector3(0, 180, 0); }
    }

    public override void _Process(double delta)
    {
        if (Owner_ == null) { _t += delta * 3; _body.Position = new Vector3(0, Mathf.Sin((float)_t) * 0.02f, 0); return; }
        if (!IsInstanceValid(Owner_)) { QueueFree(); return; }
        // trail a bit behind and to the side of the owner's facing
        var target = Owner_.GlobalPosition + Owner_.Chibi.GlobalBasis * new Vector3(0.8f, 0, 0.9f);
        var step = target - GlobalPosition;
        step.Y = 0;
        var moving = step.Length() > 0.25f;
        if (moving)
        {
            GlobalPosition += step * (1 - Mathf.Exp(-5 * (float)delta));
            _body.Rotation = new Vector3(0, Mathf.LerpAngle(_body.Rotation.Y, Mathf.Atan2(-step.X, -step.Z), 0.2f), 0);
        }
        _t += delta * (moving ? 14 : 3);
        _body.Position = new Vector3(0, moving ? Mathf.Abs(Mathf.Sin((float)_t)) * 0.18f : Mathf.Sin((float)_t) * 0.02f, 0);
    }
}
