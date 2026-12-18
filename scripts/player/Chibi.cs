using System.Collections.Generic;
using Godot;

namespace Bytebloom;

/// A chibi built from low-poly primitives, or from assets/characters/<species>.glb when that file exists
/// (rules in assets/README.md). Faces -Z.
[Tool]
public partial class Chibi : Node3D
{
    public Look Look;
    public bool Walking;
    public bool Steps; // players: a quiet footstep on each hop of the walk (Settings.Footsteps)
    int _step;

    /// Photo mode pose, held until cleared: 1 cheer, 2 wave, 3 hop, 4 doze. Local only, like the rest of the animation.
    public int Posed;
    bool _wasPosed;

    /// Resting.None, Sit or Lie: sitting puts the feet forward, lying tips the chibi onto its back with eyes shut.
    public int Rest
    {
        get => _rest;
        set
        {
            _rest = value;
            if (_rig != null) _rig.Rotation = Vector3.Zero;
        }
    }

    int _rest;

    /// In a summer pond: sunk to the shoulders, bobbing, arms paddling. Worked out from where we are on every peer.
    public bool Swimming { get; private set; }

    Node3D _rig = null!;
    double _t, _blinkIn = 2, _blink;
    double _squash, _hop, _yawn, _yawnIn = 6; // seconds left of each one-shot pose
    readonly List<MeshInstance3D> _feet = new(), _arms = new(), _eyes = new();
    CpuParticles3D? _dust;
    Node3D? _tail, _hand;
    AnimationPlayer? _anim;

    public Chibi() { }
    public Chibi(Look look) => Look = look;

    public override void _Ready() => Build();

    static SphereMesh Ball(float r) => new() { Radius = r, Height = r * 2, RadialSegments = 24, Rings = 12 };
    static readonly Color InnerEar = new("#ff9cc2");
    static readonly Color Gold = new("#ffd76a");

    /// File names for species models, by Look.Species (fixed English, unlike the shown names).
    public static readonly string[] Kinds = { "bear", "bunny", "cat", "pup", "fox", "mouse" };

    /// File names for cosmetic models (assets/cosmetics/<kind>/<name>.glb), by Look index; 0 is "none".
    public static readonly string[] HatFiles = { "", "bow", "flower", "crown", "sprout", "beanie", "witch_hat", "straw_hat", "party_hat" };
    public static readonly string[] OutfitFiles = { "", "scarf", "overalls", "cape", "dress", "apron", "hoodie" };
    public static readonly string[] AccessoryFiles = { "", "glasses", "sunglasses", "bell_collar", "backpack" };

    /// The cosmetic's model on parent, tinted like the body, if its file exists.
    bool Cosmetic(string kind, string[] files, int i, Node3D parent) =>
        i > 0 && i < files.Length &&
        Toon.Model($"cosmetics/{kind}/{files[i]}", parent, new() { ["Body"] = Look.BodyColor, ["Accent"] = Look.AccentColor }) != null;

    void Build()
    {
        _rig = new Node3D();
        AddChild(_rig);
        var head = Model() ?? CodeBody();
        Hat(head);
        Outfit(head);
        Accessory(head);
        Weapon();
    }

    /// The species model, if there is one: tinted, with hats and the weapon placed on its Head and HandR markers.
    Node3D? Model()
    {
        var model = Toon.Model($"characters/{Kinds[Mathf.Clamp(Look.Species, 0, Kinds.Length - 1)]}", _rig,
            new() { ["Body"] = Look.BodyColor, ["Accent"] = Look.AccentColor });
        if (model == null) return null;
        _anim = model.FindChild("AnimationPlayer", true, false) as AnimationPlayer;
        _hand = model.FindChild("HandR", true, false) as Node3D;
        if (model.FindChild("Head", true, false) is Node3D head) return head;
        var h = new Node3D { Position = new Vector3(0, 1.02f, 0) };
        _rig.AddChild(h);
        return h;
    }

    /// The code-built body; returns the head node the hat and accessories go on.
    Node3D CodeBody()
    {
        var c = Look.BodyColor;
        Toon.Add(_rig, new CapsuleMesh { Radius = 0.26f, Height = 0.7f, RadialSegments = 20, Rings = 4 }, c, new Vector3(0, 0.42f, 0));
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
            Eye(head, s);
            Mark(head, s);
        }
        // a cream muzzle for bear, pup and fox, and a tiny nose for everyone
        var muzzle = Look.Species is 0 or 3 or 4;
        if (muzzle) Toon.Add(head, Ball(0.13f), Toon.Cream, new Vector3(0, -0.16f, -0.38f), false).Scale = new Vector3(1.25f, 0.8f, 0.6f);
        Toon.Add(head, Ball(0.035f), Toon.Ink, new Vector3(0, muzzle ? -0.12f : -0.1f, muzzle ? -0.46f : -0.43f), false).Scale = new Vector3(1.4f, 0.9f, 0.8f);
        Tail(c);
        return head;
    }

    void Eye(Node3D head, int s)
    {
        var at = new Vector3(s * 0.16f, -0.02f, -0.39f);
        switch (Look.Eyes)
        {
            case 1: // happy: closed ^ ^ arcs
                foreach (var side in new[] { -1, 1 })
                {
                    var stroke = Toon.Add(head, new BoxMesh { Size = new Vector3(0.075f, 0.022f, 0.03f) }, Toon.Ink, at + new Vector3(side * 0.03f, 0, -0.01f), false);
                    stroke.Rotation = new Vector3(0, 0, -side * 0.6f);
                }
                break;
            case 2: // sleepy: half-closed under a heavy lid
                var low = Toon.Add(head, Ball(0.075f), Toon.Ink, at + new Vector3(0, -0.03f, 0), false);
                low.Scale = new Vector3(1.15f, 0.5f, 0.5f);
                _eyes.Add(low);
                var lid = Toon.Add(head, new BoxMesh { Size = new Vector3(0.2f, 0.025f, 0.03f) }, Toon.Ink, at + new Vector3(0, 0.0f, -0.02f), false);
                lid.Rotation = new Vector3(0, 0, s * 0.12f);
                break;
            case 3: // sparkly: big eyes with two shines
                var big = Toon.Add(head, Ball(0.095f), Toon.Ink, at, false);
                big.Scale = new Vector3(1, 1.3f, 0.5f);
                _eyes.Add(big);
                Toon.Add(head, Ball(0.032f), Colors.White, at + new Vector3(0.025f, 0.04f, -0.045f), false);
                Toon.Add(head, Ball(0.016f), Colors.White, at + new Vector3(-0.025f, -0.035f, -0.045f), false);
                break;
            default: // round
                var eye = Toon.Add(head, Ball(0.075f), Toon.Ink, at, false);
                eye.Scale = new Vector3(1, 1.3f, 0.5f);
                _eyes.Add(eye);
                Toon.Add(head, Ball(0.025f), Colors.White, at + new Vector3(0.02f, 0.04f, -0.04f), false);
                break;
        }
    }

    void Mark(Node3D head, int s)
    {
        switch (Look.Marks)
        {
            case 0: // blush
                Toon.Add(head, Ball(0.06f), new Color("#ff8fb8"), new Vector3(s * 0.27f, -0.14f, -0.33f), false).Scale = new Vector3(1.2f, 0.6f, 0.4f);
                break;
            case 2: // freckles
                foreach (var (x, y) in new[] { (0.23f, -0.12f), (0.29f, -0.14f), (0.26f, -0.18f) })
                    Toon.Add(head, Ball(0.016f), Look.BodyColor.Darkened(0.45f), new Vector3(s * x, y, -0.36f), false);
                break;
            case 3: // whiskers
                for (var i = -1; i <= 1; i++)
                {
                    var w = Toon.Add(head, new BoxMesh { Size = new Vector3(0.16f, 0.012f, 0.012f) }, Toon.Ink, new Vector3(s * 0.3f, -0.12f + i * 0.04f, -0.3f), false);
                    w.Rotation = new Vector3(0, s * 0.5f, s * i * 0.2f);
                }
                break;
        }
    }

    /// Every species has a little tail at the back (+Z); it wags while walking.
    void Tail(Color c)
    {
        _tail = new Node3D { Position = new Vector3(0, 0.3f, 0.26f) };
        _rig.AddChild(_tail);
        switch (Look.Species)
        {
            case 1: // bunny: cotton puff
                Toon.Add(_tail, Ball(0.1f), Toon.Cream, new Vector3(0, 0, 0.04f));
                break;
            case 2: // cat: long and curving up
                var cat = Toon.Add(_tail, new CapsuleMesh { Radius = 0.045f, Height = 0.5f, RadialSegments = 6, Rings = 2 }, c, new Vector3(0, 0.18f, 0.12f));
                cat.Rotation = new Vector3(0.6f, 0, 0);
                break;
            case 3: // pup: short and perky
                var pup = Toon.Add(_tail, new CapsuleMesh { Radius = 0.05f, Height = 0.26f, RadialSegments = 6, Rings = 2 }, c.Darkened(0.2f), new Vector3(0, 0.1f, 0.08f));
                pup.Rotation = new Vector3(0.8f, 0, 0);
                break;
            case 4: // fox: big and bushy with a cream tip
                var fox = Toon.Add(_tail, new CapsuleMesh { Radius = 0.12f, Height = 0.5f, RadialSegments = 8, Rings = 2 }, c, new Vector3(0, 0.12f, 0.2f));
                fox.Rotation = new Vector3(1.0f, 0, 0);
                Toon.Add(fox, Ball(0.1f), Toon.Cream, new Vector3(0, 0.22f, 0));
                break;
            case 5: // mouse: long thin pink tail
                var mouse = Toon.Add(_tail, new CapsuleMesh { Radius = 0.022f, Height = 0.55f, RadialSegments = 5, Rings = 2 }, InnerEar, new Vector3(0, -0.05f, 0.25f), false);
                mouse.Rotation = new Vector3(1.3f, 0, 0);
                break;
            default: // bear: a tiny round nub
                Toon.Add(_tail, Ball(0.07f), c, Vector3.Zero);
                break;
        }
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
            case 4: // fox: tall pointy ears with cream insides
                var fox = Toon.Add(head, new CylinderMesh { TopRadius = 0, BottomRadius = 0.16f, Height = 0.4f, RadialSegments = 6 }, c, new Vector3(s * 0.22f, 0.44f, 0));
                fox.Rotation = new Vector3(0, 0, -s * 0.3f);
                Toon.Add(fox, new CylinderMesh { TopRadius = 0, BottomRadius = 0.09f, Height = 0.24f, RadialSegments = 5 }, Toon.Cream, new Vector3(0, -0.04f, -0.07f), false);
                break;
            case 5: // mouse: big round flat ears
                var round = Toon.Add(head, Ball(0.22f), c, new Vector3(s * 0.34f, 0.36f, 0.04f));
                round.Scale = new Vector3(1, 1, 0.35f);
                Toon.Add(round, Ball(0.15f), InnerEar, new Vector3(0, 0, -0.1f), false);
                break;
            default: // bear: round ears
                Toon.Add(head, Ball(0.14f), c, new Vector3(s * 0.28f, 0.34f, 0.02f));
                Toon.Add(head, Ball(0.08f), InnerEar, new Vector3(s * 0.28f, 0.35f, -0.07f), false);
                break;
        }
    }

    void Hat(Node3D head)
    {
        if (Cosmetic("hats", HatFiles, Look.Hat, head)) return;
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
            case 7: // straw hat with a band in the outfit color
                var straw = new Color("#f2d58c");
                Toon.Add(head, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 0.03f, RadialSegments = 14 }, straw, new Vector3(0, 0.33f, 0));
                Toon.Add(head, new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.26f, Height = 0.16f, RadialSegments = 10 }, straw, new Vector3(0, 0.42f, 0));
                Toon.Add(head, new CylinderMesh { TopRadius = 0.265f, BottomRadius = 0.265f, Height = 0.05f, RadialSegments = 10 }, Look.AccentColor, new Vector3(0, 0.37f, 0), false);
                break;
            case 8: // party hat, tipped a little, with a pompom
                var party = Toon.Add(head, new CylinderMesh { TopRadius = 0, BottomRadius = 0.15f, Height = 0.36f, RadialSegments = 8 }, Look.AccentColor, new Vector3(0.12f, 0.5f, 0));
                party.Rotation = new Vector3(0, 0, -0.3f);
                Toon.Add(party, Ball(0.06f), Gold, new Vector3(0, 0.2f, 0));
                break;
        }
    }

    void Outfit(Node3D head)
    {
        if (Cosmetic("outfits", OutfitFiles, Look.Outfit, _rig)) return;
        var a = Look.AccentColor;
        switch (Look.Outfit)
        {
            case 1: // scarf with a little tail
                Toon.Add(_rig, new TorusMesh { InnerRadius = 0.17f, OuterRadius = 0.27f, Rings = 10, RingSegments = 5 }, a, new Vector3(0, 0.72f, 0));
                Toon.Add(_rig, new BoxMesh { Size = new Vector3(0.1f, 0.22f, 0.05f) }, a, new Vector3(0.12f, 0.6f, 0.24f));
                break;
            case 2: // overalls: lower body plus straps
                Toon.Add(_rig, new CylinderMesh { TopRadius = 0.27f, BottomRadius = 0.28f, Height = 0.3f, RadialSegments = 20 }, a, new Vector3(0, 0.3f, 0));
                foreach (var s in new[] { -1, 1 })
                    Toon.Add(_rig, new BoxMesh { Size = new Vector3(0.06f, 0.3f, 0.56f) }, a, new Vector3(s * 0.12f, 0.55f, 0), false);
                break;
            case 3: // cape hanging from the shoulders
                var cape = Toon.Add(_rig, new BoxMesh { Size = new Vector3(0.5f, 0.55f, 0.04f) }, a, new Vector3(0, 0.45f, 0.27f));
                cape.Rotation = new Vector3(-0.15f, 0, 0);
                break;
            case 4: // dress
                Toon.Add(_rig, new CylinderMesh { TopRadius = 0.24f, BottomRadius = 0.38f, Height = 0.42f, RadialSegments = 20 }, a, new Vector3(0, 0.33f, 0));
                break;
            case 5: // apron: a cream bib with a pocket, tied in the outfit color
                Toon.Add(_rig, new BoxMesh { Size = new Vector3(0.36f, 0.48f, 0.03f) }, Toon.Cream, new Vector3(0, 0.42f, -0.255f));
                Toon.Add(_rig, new BoxMesh { Size = new Vector3(0.16f, 0.1f, 0.02f) }, a, new Vector3(0, 0.34f, -0.275f), false);
                Toon.Add(_rig, new TorusMesh { InnerRadius = 0.25f, OuterRadius = 0.29f, Rings = 10, RingSegments = 4 }, a, new Vector3(0, 0.42f, 0), false);
                break;
            case 6: // hoodie with a pocket and the hood resting behind the head
                Toon.Add(_rig, new CylinderMesh { TopRadius = 0.26f, BottomRadius = 0.3f, Height = 0.46f, RadialSegments = 20 }, a, new Vector3(0, 0.45f, 0));
                Toon.Add(_rig, new BoxMesh { Size = new Vector3(0.26f, 0.1f, 0.03f) }, a.Darkened(0.12f), new Vector3(0, 0.34f, -0.29f), false);
                var hood = Toon.Add(head, Ball(0.3f), a, new Vector3(0, -0.22f, 0.3f));
                hood.Scale = new Vector3(1.2f, 0.7f, 0.8f);
                break;
        }
    }

    void Accessory(Node3D head)
    {
        // glasses sit on the head, collar and backpack on the body
        if (Cosmetic("accessories", AccessoryFiles, Look.Accessory, Look.Accessory <= 2 ? head : _rig)) return;
        switch (Look.Accessory)
        {
            case 1: // round glasses
            case 2: // sunglasses
                var sun = Look.Accessory == 2;
                foreach (var s in new[] { -1, 1 })
                {
                    if (sun) Toon.Add(head, Ball(0.1f), Toon.Ink.Lightened(0.1f), new Vector3(s * 0.16f, -0.01f, -0.43f), false).Scale = new Vector3(1.2f, 0.9f, 0.3f);
                    else Toon.Add(head, new TorusMesh { InnerRadius = 0.085f, OuterRadius = 0.105f, Rings = 12, RingSegments = 4 }, Toon.Ink, new Vector3(s * 0.16f, -0.01f, -0.43f), false).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
                }
                Toon.Add(head, new BoxMesh { Size = new Vector3(0.1f, 0.02f, 0.02f) }, Toon.Ink, new Vector3(0, 0.01f, -0.44f), false);
                break;
            case 3: // red collar with a golden bell
                Toon.Add(_rig, new TorusMesh { InnerRadius = 0.17f, OuterRadius = 0.26f, Rings = 10, RingSegments = 5 }, new Color("#e5536f"), new Vector3(0, 0.71f, 0), false);
                Toon.Add(_rig, Ball(0.06f), Gold, new Vector3(0, 0.64f, -0.25f));
                break;
            case 4: // canvas backpack with a flap in the outfit color
                Toon.Add(_rig, new BoxMesh { Size = new Vector3(0.36f, 0.4f, 0.18f) }, new Color("#d9a066"), new Vector3(0, 0.5f, 0.33f));
                Toon.Add(_rig, new BoxMesh { Size = new Vector3(0.38f, 0.14f, 0.2f) }, Look.AccentColor.Darkened(0.1f), new Vector3(0, 0.65f, 0.34f), false);
                break;
        }
    }

    Node3D _weapon = null!;

    void Weapon()
    {
        var hand = _weapon = new Node3D { Position = _hand == null ? new Vector3(0.36f, 0.45f, -0.08f) : Vector3.Zero };
        (_hand ?? _rig).AddChild(hand);
        // sword
        Toon.Add(hand, new BoxMesh { Size = new Vector3(0.07f, 0.5f, 0.03f) }, new Color("#e6eef7"), new Vector3(0, 0.3f, 0));
        Toon.Add(hand, new BoxMesh { Size = new Vector3(0.22f, 0.05f, 0.05f) }, Gold, new Vector3(0, 0.05f, 0));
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
                _feet[i].Position = _feet[i].Position with { Z = (Rest == Resting.Sit ? -0.2f : -0.04f) + step * side * 0.12f, Y = 0.08f + Mathf.Max(0, step * side) * 0.06f };
                _arms[i].Position = _arms[i].Position with { Z = -step * side * 0.1f };
            }
        }
        if ((_blinkIn -= delta) <= 0) { _blink = 0.12; _blinkIn = GD.RandRange(2.0, 5.0); }
        _blink -= delta;
        foreach (var e in _eyes) e.Scale = e.Scale with { Y = _blink > 0 || _yawn > 0 || Rest == Resting.Lie ? 0.15f : 1.3f };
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
        if (_tail != null) _tail.Rotation = new Vector3(0, Mathf.Sin((float)_t * (Walking ? 1 : 1.5f)) * (Walking ? 0.35f : 0.12f), 0);
    }

    /// Quick forward lunge used for every class attack.
    public void Swing()
    {
        var t = CreateTween();
        t.TweenProperty(_rig, "rotation:x", -0.35f, 0.06);
        t.TweenProperty(_rig, "rotation:x", 0f, 0.14);
    }

    /// Squash and wobble back (hurt, harvest).
    public void Bump() => _squash = SquashTime;

    /// Two happy hops (a loved gift).
    public void Hop() => _hop = HopTime;

    const double SquashTime = 0.4, HopTime = 0.7, YawnTime = 1.6;

    /// Idle at night: now and then a slow yawn, eyes shut, leaning back.
    void Yawn(double delta)
    {
        if ((_yawnIn -= delta) > 0) return;
        _yawnIn = GD.RandRange(8.0, 16.0);
        if (!Walking && GetTree()?.Root.GetNodeOrNull<Game>("Main/Game")?.Sky is { } sky && Beds.Bedtime(sky.Time)) _yawn = YawnTime;
    }

    /// Into or out of the water: a splash and a ring on the surface; while in, the arms paddle.
    void Swim()
    {
        var swim = Rest == Resting.None && IsInsideTree() && FishingSpot.InWater(GetTree(), GlobalPosition);
        if (swim != Swimming)
        {
            Swimming = swim;
            Audio.PlayAt(GlobalPosition, "splash");
            if (GetParent() is Node3D p) Fx.Ring(p, Vector3.Up * 0.15f, Toon.Sky, 0.8f);
            foreach (var arm in _arms) arm.Rotation = arm.Rotation with { X = 0 };
        }
        if (!Swimming) return;
        for (var i = 0; i < _arms.Count; i++)
            _arms[i].Rotation = _arms[i].Rotation with { X = Mathf.Sin((float)_t * 1.2f + i * Mathf.Pi) * 0.9f };
    }

    /// The one-shot poses on top of the walk hop and breathing: (lift, scale).
    (float, Vector3) Pose(double delta)
    {
        if (Posed == 3 && _hop <= 0) _hop = HopTime;
        if (Posed == 4) _yawn = YawnTime / 2 + delta; // held at the sleepiest point
        var yawning = _yawn > 0; // still true on the frame it ends, so the lean and arms settle back to rest
        _squash = Mathf.Max(0, _squash - delta);
        _hop = Mathf.Max(0, _hop - delta);
        _yawn = Mathf.Max(0, _yawn - delta);
        var lift = 0f;
        var scale = Vector3.One;
        if (_squash > 0)
        {
            var k = (float)(_squash / SquashTime);
            var w = k * Mathf.Cos((1 - k) * 14); // squashed, then a few shrinking wobbles
            scale *= new Vector3(1 + 0.22f * w, 1 - 0.3f * w, 1 + 0.22f * w);
        }
        if (_hop > 0)
        {
            var p = (float)(1 - _hop / HopTime);
            lift += Mathf.Abs(Mathf.Sin(p * Mathf.Tau)) * 0.35f * (1 - p * 0.4f);
            scale *= new Vector3(1, 1 + Mathf.Sin(p * Mathf.Tau * 2) * 0.08f, 1);
        }
        if (yawning)
        {
            var a = Mathf.Sin((float)(1 - _yawn / YawnTime) * Mathf.Pi);
            scale *= new Vector3(1 - 0.03f * a, 1 + 0.07f * a, 1 - 0.03f * a);
            _rig.Rotation = _rig.Rotation with { X = 0.22f * a };
            for (var i = 0; i < _arms.Count; i++) _arms[i].Position = _arms[i].Position with { Y = 0.45f + 0.2f * a };
        }
        else if (Posed is 1 or 2)
        {
            // cheer stretches up and leans back, wave sways; species models have no arm meshes, so the body does it
            if (Posed == 1) scale *= new Vector3(0.95f, 1.12f, 0.95f);
            _rig.Rotation = new Vector3(Posed == 1 ? -0.15f : 0, 0, Posed == 2 ? Mathf.Sin((float)_t * 4) * 0.15f : 0);
            for (var i = 0; i < _arms.Count; i++)
                _arms[i].Position = _arms[i].Position with
                {
                    Y = i == 1 && Posed == 2 ? 0.45f : 0.8f,
                    X = (i == 0 ? 1 : -1) * (0.3f + (Posed == 2 ? Mathf.Sin((float)_t * 4) * 0.06f : 0)),
                };
        }
        else if (_wasPosed) // back to rest once, so attack swings still tween the rig
        {
            _rig.Rotation = Vector3.Zero;
            for (var i = 0; i < _arms.Count; i++) _arms[i].Position = new Vector3((i == 0 ? 1 : -1) * 0.3f, 0.45f, _arms[i].Position.Z);
        }
        _wasPosed = Posed is 1 or 2;
        return (lift, scale);
    }

    // ---------- fishing: a rod in the sword hand, the line down to a bobber on the water ----------

    /// 0 not fishing, 1 waiting, 2 a bite, 3 reeling: set by Fishing for the local player, sent to the others with the pose.
    public int Angling;
    int _angled;
    Node3D? _rod, _line, _bobber;
    const float RodLength = 1.3f;

    void Angle()
    {
        if ((Angling > 0) != (_rod != null))
        {
            _weapon.Visible = Angling == 0;
            _rod?.QueueFree();
            _rod = Angling == 0 ? null : Rod();
        }
        if (_angled == 3 && Angling != 3) _rig.Rotation = Vector3.Zero; // only reeling leans; leave the cast swing's tween alone
        _angled = Angling;
        if (_rod == null) return;
        var t = (float)_t;
        // waiting: a lazy bob; a bite: the tip jerks down; reeling: leans back, the rod bent and shaking
        var tip = Angling switch { 2 => 0.35f + Mathf.Sin(t * 14) * 0.15f, 3 => 0.55f + Mathf.Sin(t * 22) * 0.08f, _ => Mathf.Sin(t * 0.8f) * 0.05f };
        _rod.Rotation = new Vector3(-1.05f - tip, 0, -0.45f + (Angling == 3 ? Mathf.Sin(t * 9) * 0.1f : 0)); // out over the water, off to the side so it reads from behind
        if (Angling == 3) _rig.Rotation = _rig.Rotation with { X = 0.18f };
    }

    Node3D Rod()
    {
        var rod = new Node3D { Position = _hand == null ? new Vector3(0.34f, 0.45f, -0.1f) : Vector3.Zero };
        (_hand ?? _rig).AddChild(rod);
        Toon.Add(rod, new CylinderMesh { TopRadius = 0.022f, BottomRadius = 0.045f, Height = RodLength, RadialSegments = 6 }, new Color("#a8754a"),
            Vector3.Up * RodLength / 2, false);
        Toon.Add(rod, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.05f, Height = 0.08f, RadialSegments = 8 }, Toon.Ink.Lightened(0.3f), Vector3.Up * 0.25f, false)
            .Rotation = new Vector3(0, 0, Mathf.Pi / 2); // the reel
        // the line and bobber hang straight down from the tip whatever the rod does (placed in Line)
        rod.AddChild(_line = new Node3D { TopLevel = true });
        Toon.Add(_line, new CylinderMesh { TopRadius = 0.01f, BottomRadius = 0.01f, Height = 1, RadialSegments = 4 }, Toon.Cream, Vector3.Down * 0.5f, false);
        rod.AddChild(_bobber = new Node3D { TopLevel = true });
        Toon.Add(_bobber, Ball(0.08f), new Color("#e5536f"), Vector3.Zero, false);
        return rod;
    }

    /// The line runs from the rod tip to the bobber, which floats on the nearest pond inside its edge; a bite pulls it under.
    void Line()
    {
        if (_rod == null || !IsInstanceValid(_line) || !IsInstanceValid(_bobber)) return;
        var tip = _rod.GlobalTransform * (Vector3.Up * RodLength);
        var end = tip with { Y = GlobalPosition.Y };
        if (Fishing.NearestSpot(GetTree(), GlobalPosition) is { } pond)
        {
            var c = pond.GlobalPosition;
            var off = (end - c) with { Y = 0 };
            end = c + off.LimitLength(FishingSpot.WaterRadius * 0.6f) + Vector3.Up * 0.16f; // the water's surface
        }
        end += Vector3.Up * (Angling == 2 ? -0.1f : Mathf.Sin((float)_t * 2) * 0.015f);
        var dir = end - tip;
        _line!.GlobalTransform = new Transform3D(new Basis(new Quaternion(Vector3.Down, dir.Normalized())) * Basis.FromScale(new Vector3(1, dir.Length(), 1)), tip);
        _bobber!.GlobalPosition = end;
    }

    // ---------- seasonal carry: an umbrella in the rain, a kite on a spring blossom-wind day, outdoors only ----------

    Node3D? _carry;
    int _carrying; // 0 nothing, 1 umbrella, 2 kite
    double _carryIn;

    void Carry(double delta)
    {
        if (_carry != null && _carrying == 2) // the kite tugs and sways
            _carry.Rotation = new Vector3(Mathf.Sin((float)_t * 0.7f) * 0.06f, 0, Mathf.Sin((float)_t * 0.45f) * 0.12f);
        if ((_carryIn -= delta) > 0) return;
        _carryIn = 0.5;
        var want = Rest == Resting.None && !Swimming && GetTree()?.Root.GetNodeOrNull<Game>("Main/Game")?.Sky is { } sky && sky.Outdoors(GlobalPosition)
            ? sky.Raining ? 1 : sky.Season == 0 && sky.Weather == 2 ? 2 : 0
            : 0;
        if (want == _carrying) return;
        _carrying = want;
        _carry?.QueueFree();
        _carry = want == 0 ? null : new Node3D { Position = new Vector3(-0.32f, 0.45f, 0) }; // in the left hand; the right holds the weapon
        if (_carry == null) return;
        _rig.AddChild(_carry);
        if (want == 1) Umbrella(_carry);
        else Kite(_carry);
    }

    void Umbrella(Node3D hand)
    {
        hand.Rotation = new Vector3(0, 0, -0.2f); // leans in so the canopy is over the head
        Toon.Add(hand, new CylinderMesh { TopRadius = 0.022f, BottomRadius = 0.022f, Height = 1.5f, RadialSegments = 6 }, Toon.Ink.Lightened(0.3f),
            Vector3.Up * 0.75f, false);
        Toon.Add(hand, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.8f, Height = 0.32f, RadialSegments = 12 }, Look.AccentColor, Vector3.Up * 1.55f);
        Toon.Add(hand, Ball(0.05f), Look.AccentColor.Darkened(0.2f), Vector3.Up * 1.73f, false);
    }

    void Kite(Node3D hand)
    {
        var at = new Vector3(-0.6f, 2.8f, 2.6f); // up and behind (the chibi faces -Z)
        var kite = new Node3D { Position = at };
        hand.AddChild(kite);
        Toon.Add(kite, new BoxMesh { Size = new Vector3(0.55f, 0.55f, 0.03f) }, Look.AccentColor, Vector3.Zero).Rotation = new Vector3(0, 0, Mathf.Pi / 4);
        Toon.Add(kite, new BoxMesh { Size = new Vector3(0.04f, 0.76f, 0.04f) }, Look.BodyColor, new Vector3(0, 0, 0.02f), false);
        for (var i = 1; i <= 3; i++) // a tail of little bows
            Toon.Add(kite, new BoxMesh { Size = new Vector3(0.14f, 0.06f, 0.02f) }, i % 2 == 0 ? Toon.Butter : Toon.Pink,
                new Vector3(Mathf.Sin(i) * 0.06f, -0.38f - i * 0.18f, 0), false);
        // the string: a thin stick from the hand to the kite
        var line = new Node3D { Basis = Basis.LookingAt(at, Vector3.Up) };
        hand.AddChild(line);
        Toon.Add(line, new CylinderMesh { TopRadius = 0.006f, BottomRadius = 0.006f, Height = at.Length(), RadialSegments = 4 }, Toon.Cream,
            Vector3.Forward * at.Length() / 2, false).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
    }

    public override void _Process(double delta)
    {
        Animate(delta);
        Swim();
        Carry(delta);
        Angle();
        Yawn(delta);
        var (lift, pose) = Pose(delta);
        // a model's own "walk" / "idle" clips play when it has them; the hop below still adds the chibi bounce
        var clip = Walking ? "walk" : "idle";
        if (_anim != null && _anim.HasAnimation(clip) && _anim.CurrentAnimation != clip) _anim.Play(clip);
        // little hop while walking, gentle breathing while idle
        _t += delta * (Walking ? 12 : 2.5);
        if (Steps && Walking && !Swimming && Settings.Footsteps && (int)(_t / Mathf.Pi) != _step && IsInsideTree())
            Audio.PlayAt(GlobalPosition, "step", -16); // the hop lands every half turn of _t
        _step = (int)(_t / Mathf.Pi);
        _rig.Position = new Vector3(0, Swimming ? -0.55f + Mathf.Sin((float)_t * 0.5f) * 0.04f
            : (Walking ? Mathf.Abs(Mathf.Sin((float)_t)) * 0.12f : 0) + lift, 0);
        _rig.Scale = new Vector3(1, Walking ? 1 : 1 + Mathf.Sin((float)_t) * 0.02f, 1) * pose;
        if (Rest == Resting.Lie) _rig.Rotation = _rig.Rotation with { X = Mathf.Pi / 2 }; // on its back, whatever else leans
        Line();
    }
}
