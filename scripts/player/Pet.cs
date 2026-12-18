using Godot;

namespace Bytebloom;

/// A little companion that hops after its player. Purely visual on every peer; its nibble damage is done by the host in Slimes.
public partial class Pet : Node3D
{
    public static string[] Names => L.T("Look_Pets").Split('|');

    /// How each pet is befriended while playing (index = pet; 0 is "no pet"): do Need of Stat. Counted by Pets.
    public static readonly (string Stat, int Need)[] Goals =
    {
        ("", 0),
        ("harvest", 5),  // Chick: farm a bit
        ("slime", 30),   // Mini slime: pop slimes
        ("gift", 5),     // Puff: give villagers gifts
        ("fish", 8),     // Frog: go fishing
        ("gather", 20),  // Bee: shake trees, pick flowers, break rocks
    };
    /// File names for pet models (assets/pets/<name>.glb), by Look.Pet; 0 is "no pet".
    public static readonly string[] Files = { "", "chick", "mini_slime", "puff", "frog", "bee" };
    public Player? Owner_;   // null = menu preview: stand still beside the chibi
    public Look Look;
    Node3D _body = null!;
    double _t;
    bool _flies; // the bee hovers instead of hopping

    public override void _Ready()
    {
        _body = new Node3D();
        AddChild(_body);
        var look = Owner_?.Look ?? Look;
        _flies = look.Pet == 5;
        if (look.Pet > 0 && look.Pet < Files.Length && Toon.Model($"pets/{Files[look.Pet]}", _body, new() { ["Accent"] = look.AccentColor }) != null)
        {
            Place();
            return;
        }
        SphereMesh Ball(float r) => new() { Radius = r, Height = r * 2, RadialSegments = 20, Rings = 10 };
        var c = look.Pet switch { 1 => Toon.Butter, 2 => Toon.Mint, 4 => new Color("#8fd67a"), 5 => new Color("#ffd34d"), _ => Toon.Cream };
        var body = Toon.Add(_body, Ball(0.22f), c, new Vector3(0, 0.22f, 0));
        if (look.Pet == 2) body.Scale = new Vector3(1.2f, 0.75f, 1.2f);
        foreach (var s in new[] { -1, 1 })
        {
            Toon.Add(_body, Ball(0.03f), Toon.Ink, new Vector3(s * 0.08f, 0.27f, -0.19f), false);
            if (look.Pet == 1) Toon.Add(_body, Ball(0.07f), c.Darkened(0.1f), new Vector3(s * 0.21f, 0.2f, 0)).Scale = new Vector3(0.5f, 1, 1.2f);
            if (look.Pet == 3) Toon.Add(_body, Ball(0.07f), c, new Vector3(s * 0.12f, 0.42f, 0));
        }
        if (look.Pet == 4) // frog: eyes on top, a wide smile
        {
            body.Scale = new Vector3(1.25f, 0.8f, 1.1f);
            foreach (var s in new[] { -1, 1 })
            {
                Toon.Add(_body, Ball(0.08f), c, new Vector3(s * 0.11f, 0.38f, -0.08f));
                Toon.Add(_body, Ball(0.035f), Toon.Ink, new Vector3(s * 0.11f, 0.41f, -0.14f), false);
            }
            Toon.Add(_body, new BoxMesh { Size = new Vector3(0.18f, 0.02f, 0.02f) }, Toon.Ink, new Vector3(0, 0.2f, -0.26f), false);
        }
        if (look.Pet == 5) // bee: stripes and little wings
        {
            body.Scale = new Vector3(0.9f, 0.9f, 1.15f);
            foreach (var z in new[] { 0.02f, 0.12f })
                Toon.Add(_body, new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.2f, Height = 0.05f, RadialSegments = 10 }, Toon.Ink, new Vector3(0, 0.22f, z), false).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
            foreach (var s in new[] { -1, 1 })
                Toon.Add(_body, Ball(0.1f), new Color(1, 1, 1, 0.85f), new Vector3(s * 0.12f, 0.42f, 0.05f), false).Scale = new Vector3(0.5f, 1, 0.3f);
        }
        if (look.Pet == 1) Toon.Add(_body, new CylinderMesh { TopRadius = 0, BottomRadius = 0.045f, Height = 0.09f, RadialSegments = 4 }, new Color("#ffad5c"), new Vector3(0, 0.22f, -0.23f), false).Rotation = new Vector3(-Mathf.Pi / 2, 0, 0);
        // dressed up: a tiny bow in the owner's outfit color
        foreach (var s in new[] { -1, 1 })
            Toon.Add(_body, Ball(0.045f), look.AccentColor, new Vector3(0.08f + s * 0.05f, 0.42f, 0), false).Scale = new Vector3(1.2f, 0.8f, 0.6f);
        Place();
    }

    void Place()
    {
        if (Owner_ != null) GlobalPosition = Owner_.GlobalPosition + new Vector3(0.8f, 0, 0.6f);
        else { Position = new Vector3(-0.7f, 0, -0.3f); RotationDegrees = new Vector3(0, 180, 0); }
    }

    public override void _Process(double delta)
    {
        if (Owner_ == null) { _t += delta * 3; _body.Position = new Vector3(0, (_flies ? 0.5f : 0) + Mathf.Sin((float)_t) * 0.02f, 0); return; }
        if (!IsInstanceValid(Owner_)) { QueueFree(); return; }
        // trail a bit behind and to the side of the owner's facing
        var target = Owner_.GlobalPosition + Owner_.Chibi.GlobalBasis * new Vector3(0.8f, 0, 0.9f);
        Visible = Owner_.Visible;
        if (target.DistanceTo(GlobalPosition) > 50) GlobalPosition = target; // the owner went to another level
        var step = target - GlobalPosition;
        step.Y = 0;
        var moving = step.Length() > 0.25f;
        if (moving)
        {
            GlobalPosition += step * (1 - Mathf.Exp(-5 * (float)delta));
            _body.Rotation = new Vector3(0, Mathf.LerpAngle(_body.Rotation.Y, Mathf.Atan2(-step.X, -step.Z), 0.2f), 0);
        }
        _t += delta * (moving ? 14 : 3);
        _body.Position = new Vector3(0, _flies ? 0.6f + Mathf.Sin((float)_t * 0.5f) * 0.08f : moving ? Mathf.Abs(Mathf.Sin((float)_t)) * 0.18f : Mathf.Sin((float)_t) * 0.02f, 0);
    }
}
