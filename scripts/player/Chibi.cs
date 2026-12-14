using System.Collections.Generic;
using Godot;

namespace ByteRPG;

/// Placeholder chibi built from low-poly primitives. Faces -Z. Swap for a real model later by replacing Build().
[Tool]
public partial class Chibi : Node3D
{
    public Look Look;
    public bool Walking;
    Node3D _rig = null!;
    double _t, _blinkIn = 2, _blink;
    readonly List<MeshInstance3D> _feet = new(), _arms = new(), _eyes = new();
    CpuParticles3D? _dust;

    public Chibi() { }
    public Chibi(Look look) => Look = look;

    public override void _Ready() => Build();

    static SphereMesh Ball(float r) => new() { Radius = r, Height = r * 2, RadialSegments = 12, Rings = 6 };
    static readonly Color InnerEar = new("#ff9cc2");
    static readonly Color Gold = new("#ffd76a");

    void Build()
    {
        _rig = new Node3D();
        AddChild(_rig);
        var c = Look.BodyColor;
        Toon.Add(_rig, new CapsuleMesh { Radius = 0.26f, Height = 0.7f, RadialSegments = 10, Rings = 2 }, c, new Vector3(0, 0.42f, 0));
        foreach (var s in new[] { -1, 1 })
        {
            _feet.Add(Toon.Add(_rig, Ball(0.12f), Toon.Ink.Lightened(0.35f), new Vector3(s * 0.12f, 0.08f, -0.04f)));
            _arms.Add(Toon.Add(_rig, Ball(0.1f), c, new Vector3(s * 0.3f, 0.45f, 0)));
        }
        var head = new Node3D { Position = new Vector3(0, 1.02f, 0) };
        _rig.AddChild(head);
        Toon.Add(head, Ball(0.44f), c, Vector3.Zero);
        foreach (var s in new[] { -1, 1 })
        {
            Ear(head, s, c);
            var eye = Toon.Add(head, Ball(0.075f), Toon.Ink, new Vector3(s * 0.16f, -0.02f, -0.39f), false);
            _eyes.Add(eye);
            eye.Scale = new Vector3(1, 1.3f, 0.5f);
            Toon.Add(head, Ball(0.025f), Colors.White, new Vector3(s * 0.16f + 0.02f, 0.02f, -0.43f), false);
            var cheek = Toon.Add(head, Ball(0.06f), new Color("#ff8fb8"), new Vector3(s * 0.27f, -0.14f, -0.33f), false);
            cheek.Scale = new Vector3(1.2f, 0.6f, 0.4f);
        }
        Hat(head);
        Outfit();
        Weapon();
    }

    void Ear(Node3D head, int s, Color c)
    {
        switch (Look.Species)
        {
            case 1: // bunny: tall ears
                var ear = Toon.Add(head, new CapsuleMesh { Radius = 0.08f, Height = 0.55f, RadialSegments = 8, Rings = 2 }, c, new Vector3(s * 0.15f, 0.55f, 0.02f));
                ear.Rotation = new Vector3(0, 0, -s * 0.18f);
                var inner = Toon.Add(ear, new CapsuleMesh { Radius = 0.04f, Height = 0.38f, RadialSegments = 6, Rings = 1 }, InnerEar, new Vector3(0, 0, -0.05f), false);
                break;
            case 2: // cat: pointy ears
                var cone = Toon.Add(head, new CylinderMesh { TopRadius = 0, BottomRadius = 0.15f, Height = 0.28f, RadialSegments = 6 }, c, new Vector3(s * 0.24f, 0.4f, 0));
                cone.Rotation = new Vector3(0, 0, -s * 0.35f);
                break;
            case 3: // pup: floppy ears hanging at the sides
                var flop = Toon.Add(head, Ball(0.14f), c.Darkened(0.2f), new Vector3(s * 0.42f, 0.02f, 0.02f));
                flop.Scale = new Vector3(0.6f, 1.4f, 0.6f);
                flop.Rotation = new Vector3(0, 0, s * 0.25f);
                break;
            default: // bear: round ears
                Toon.Add(head, Ball(0.14f), c, new Vector3(s * 0.28f, 0.34f, 0.02f));
                Toon.Add(head, Ball(0.08f), InnerEar, new Vector3(s * 0.28f, 0.35f, -0.07f), false);
                break;
        }
    }

    void Hat(Node3D head)
    {
        switch (Look.Hat)
        {
            case 1: // bow
                foreach (var s in new[] { -1, 1 })
                    Toon.Add(head, Ball(0.09f), new Color("#ff6f9f"), new Vector3(0.2f + s * 0.1f, 0.38f, -0.12f)).Scale = new Vector3(1.2f, 0.8f, 0.5f);
                Toon.Add(head, Ball(0.05f), new Color("#ff6f9f").Darkened(0.15f), new Vector3(0.2f, 0.38f, -0.15f), false);
                break;
            case 2: // flower
                for (var i = 0; i < 5; i++)
                {
                    var a = i * Mathf.Tau / 5;
                    Toon.Add(head, Ball(0.05f), Colors.White, new Vector3(-0.22f + Mathf.Cos(a) * 0.07f, 0.36f + Mathf.Sin(a) * 0.07f, -0.2f), false);
                }
                Toon.Add(head, Ball(0.045f), Gold, new Vector3(-0.22f, 0.36f, -0.23f), false);
                break;
            case 3: // crown
                Toon.Add(head, new CylinderMesh { TopRadius = 0.17f, BottomRadius = 0.15f, Height = 0.12f, RadialSegments = 8 }, Gold, new Vector3(0, 0.47f, 0));
                for (var i = 0; i < 4; i++)
                {
                    var a = i * Mathf.Tau / 4 + 0.4f;
                    Toon.Add(head, Ball(0.035f), Gold, new Vector3(Mathf.Cos(a) * 0.16f, 0.56f, Mathf.Sin(a) * 0.16f), false);
                }
                break;
            case 5: // beanie with pompom
                var cap = Toon.Add(head, Ball(0.4f), Look.AccentColor, new Vector3(0, 0.16f, 0.03f));
                cap.Scale = new Vector3(1.08f, 0.75f, 1.08f);
                Toon.Add(head, Ball(0.08f), Toon.Cream, new Vector3(0, 0.5f, 0.03f));
                break;
            case 6: // witch hat
                Toon.Add(head, new CylinderMesh { TopRadius = 0.42f, BottomRadius = 0.42f, Height = 0.03f, RadialSegments = 12 }, Toon.Ink.Lightened(0.15f), new Vector3(0, 0.33f, 0));
                var tip = Toon.Add(head, new CylinderMesh { TopRadius = 0, BottomRadius = 0.24f, Height = 0.5f, RadialSegments = 8 }, Toon.Ink.Lightened(0.15f), new Vector3(0, 0.58f, 0.04f));
                tip.Rotation = new Vector3(0.25f, 0, 0);
                break;
            case 4: // sprout
                Toon.Add(head, new CylinderMesh { TopRadius = 0.015f, BottomRadius = 0.015f, Height = 0.14f, RadialSegments = 4 }, new Color("#6cc483"), new Vector3(0, 0.5f, 0), false);
                foreach (var s in new[] { -1, 1 })
                    Toon.Add(head, Ball(0.06f), new Color("#7fd6a0"), new Vector3(s * 0.06f, 0.58f, 0)).Scale = new Vector3(1.4f, 0.5f, 0.8f);
                break;
        }
    }

    void Outfit()
    {
        var a = Look.AccentColor;
        switch (Look.Outfit)
        {
            case 1: // scarf with a little tail
                Toon.Add(_rig, new TorusMesh { InnerRadius = 0.17f, OuterRadius = 0.27f, Rings = 10, RingSegments = 5 }, a, new Vector3(0, 0.72f, 0));
                Toon.Add(_rig, new BoxMesh { Size = new Vector3(0.1f, 0.22f, 0.05f) }, a, new Vector3(0.12f, 0.6f, 0.24f));
                break;
            case 2: // overalls: lower body plus straps
                Toon.Add(_rig, new CylinderMesh { TopRadius = 0.27f, BottomRadius = 0.28f, Height = 0.3f, RadialSegments = 10 }, a, new Vector3(0, 0.3f, 0));
                foreach (var s in new[] { -1, 1 })
                    Toon.Add(_rig, new BoxMesh { Size = new Vector3(0.06f, 0.3f, 0.56f) }, a, new Vector3(s * 0.12f, 0.55f, 0), false);
                break;
            case 3: // cape hanging from the shoulders
                var cape = Toon.Add(_rig, new BoxMesh { Size = new Vector3(0.5f, 0.55f, 0.04f) }, a, new Vector3(0, 0.45f, 0.27f));
                cape.Rotation = new Vector3(-0.15f, 0, 0);
                break;
            case 4: // dress
                Toon.Add(_rig, new CylinderMesh { TopRadius = 0.24f, BottomRadius = 0.38f, Height = 0.42f, RadialSegments = 10 }, a, new Vector3(0, 0.33f, 0));
                break;
        }
    }

    void Weapon()
    {
        var hand = new Node3D { Position = new Vector3(0.36f, 0.45f, -0.08f) };
        _rig.AddChild(hand);
        var wood = new Color("#c9a27e");
        switch (Look.Class)
        {
            case 0: // Guardian: sword
                Toon.Add(hand, new BoxMesh { Size = new Vector3(0.07f, 0.5f, 0.03f) }, new Color("#e6eef7"), new Vector3(0, 0.3f, 0));
                Toon.Add(hand, new BoxMesh { Size = new Vector3(0.22f, 0.05f, 0.05f) }, Gold, new Vector3(0, 0.05f, 0));
                break;
            case 1: // Mage: staff with orb
                Toon.Add(hand, new CylinderMesh { TopRadius = 0.025f, BottomRadius = 0.025f, Height = 0.9f, RadialSegments = 5 }, wood, new Vector3(0, 0.2f, 0));
                Toon.Add(hand, Ball(0.09f), Toon.Lilac.Darkened(0.1f), new Vector3(0, 0.7f, 0));
                break;
            case 2: // Ranger: bow
                var bow = Toon.Add(hand, new TorusMesh { InnerRadius = 0.24f, OuterRadius = 0.28f, Rings = 10, RingSegments = 4 }, wood, new Vector3(0.02f, 0.15f, 0));
                bow.Rotation = new Vector3(0, 0, Mathf.Pi / 2);
                bow.Scale = new Vector3(1, 1, 0.5f);
                break;
            case 3: // Healer: wand with a star-ish tip
                Toon.Add(hand, new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.02f, Height = 0.35f, RadialSegments = 5 }, Toon.Cream, new Vector3(0, 0.12f, 0));
                Toon.Add(hand, Ball(0.08f), new Color("#ff8fb8"), new Vector3(0, 0.33f, 0));
                break;
        }
    }

    /// Steps, arm swing, blinking and dust puffs. Purely local, so it costs no network traffic.
    void Animate(double delta)
    {
        if (_feet.Count == 2)
        {
            var step = Walking ? Mathf.Sin((float)_t) : 0;
            for (var i = 0; i < 2; i++)
            {
                var side = i == 0 ? 1 : -1;
                _feet[i].Position = _feet[i].Position with { Z = -0.04f + step * side * 0.12f, Y = 0.08f + Mathf.Max(0, step * side) * 0.06f };
                _arms[i].Position = _arms[i].Position with { Z = -step * side * 0.1f };
            }
        }
        if ((_blinkIn -= delta) <= 0) { _blink = 0.12; _blinkIn = GD.RandRange(2.0, 5.0); }
        _blink -= delta;
        foreach (var e in _eyes) e.Scale = e.Scale with { Y = _blink > 0 ? 0.15f : 1.3f };
        if (_dust == null && !Engine.IsEditorHint() && IsInsideTree() && GetParent() is Player)
        {
            _dust = new CpuParticles3D
            {
                Amount = 8, Lifetime = 0.5, Emitting = false, Position = new Vector3(0, 0.05f, 0.1f), Direction = Vector3.Up, Spread = 60,
                InitialVelocityMin = 0.4f, InitialVelocityMax = 0.9f, Gravity = new Vector3(0, -1, 0), ScaleAmountMin = 0.6f, ScaleAmountMax = 1.2f,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Mesh = new SphereMesh { Radius = 0.06f, Height = 0.12f, RadialSegments = 6, Rings = 3, Material = new StandardMaterial3D { AlbedoColor = new Color(1, 1, 1, 0.6f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded } },
            };
            AddChild(_dust);
        }
        if (_dust != null) _dust.Emitting = Walking;
    }

    /// Quick forward lunge used for every class attack.
    public void Swing()
    {
        var t = CreateTween();
        t.TweenProperty(_rig, "rotation:x", -0.35f, 0.06);
        t.TweenProperty(_rig, "rotation:x", 0f, 0.14);
    }

    /// Squash when hurt.
    public void Bump()
    {
        _rig.Scale = new Vector3(1.25f, 0.75f, 1.25f);
        CreateTween().TweenProperty(_rig, "scale", Vector3.One, 0.25);
    }

    public override void _Process(double delta)
    {
        Animate(delta);
        // little hop while walking, gentle breathing while idle
        _t += delta * (Walking ? 12 : 2.5);
        _rig.Position = new Vector3(0, Walking ? Mathf.Abs(Mathf.Sin((float)_t)) * 0.12f : 0, 0);
        _rig.Scale = new Vector3(1, Walking ? 1 : 1 + Mathf.Sin((float)_t) * 0.02f, 1);
    }
}
