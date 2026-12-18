using Godot;

namespace Bytebloom;

/// Small one-shot visual effects: star bursts, floating numbers, projectiles, heal rings.
public static class Fx
{
    static StandardMaterial3D Flat(Color c) => new()
    {
        AlbedoColor = c,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
    };

    static void FreeAfter(Node n, double s) => n.GetTree().CreateTimer(s).Timeout += () =>
    {
        if (GodotObject.IsInstanceValid(n)) n.QueueFree();
    };

    public static void Stars(Node3D parent, Vector3 pos, Color c)
    {
        var p = new CpuParticles3D
        {
            Position = pos,
            OneShot = true,
            Amount = 14,
            Lifetime = 0.7,
            Explosiveness = 1,
            Direction = Vector3.Up,
            Spread = 70,
            InitialVelocityMin = 2.5f,
            InitialVelocityMax = 4.5f,
            Gravity = new Vector3(0, -9, 0),
            ScaleAmountMin = 0.6f,
            ScaleAmountMax = 1.2f,
            Mesh = new PrismMesh
            {
                Size = new Vector3(0.14f, 0.14f, 0.05f),
                Material = Flat(c)
            },
        };
        parent.AddChild(p);
        p.Emitting = true;
        FreeAfter(p, 1.2);
    }

    /// A firework: a sphere of glowing sparks that drift down and fade.
    public static void Firework(Node3D parent, Vector3 pos, Color c)
    {
        var p = new CpuParticles3D
        {
            Position = pos, OneShot = true, Amount = 48, Lifetime = 1.6, Explosiveness = 1, Spread = 180,
            InitialVelocityMin = 4, InitialVelocityMax = 5.5f, Gravity = new Vector3(0, -2.5f, 0), DampingMin = 2, DampingMax = 3,
            ScaleAmountMin = 0.7f, ScaleAmountMax = 1.3f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ColorRamp = new Gradient { Colors = new[] { c.Lightened(0.4f), c, c with { A = 0 } }, Offsets = new[] { 0f, 0.6f, 1f } },
            Mesh = new SphereMesh
            {
                Radius = 0.09f, Height = 0.18f, RadialSegments = 6, Rings = 3,
                Material = new StandardMaterial3D
                {
                    VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                },
            },
        };
        parent.AddChild(p);
        p.Emitting = true;
        FreeAfter(p, 2.2);
    }

    /// Squash a node flat and let it spring back (a crop being pulled up).
    public static void Squash(Node3D n)
    {
        n.Scale = new Vector3(1.3f, 0.6f, 1.3f);
        n.CreateTween().TweenProperty(n, "scale", Vector3.One, 0.45).SetTrans(Tween.TransitionType.Elastic).SetEase(Tween.EaseType.Out);
    }

    /// A springy squash on a prop you just used (mailbox, stall, board), keeping its own scale.
    public static void Boing(Node3D n)
    {
        if (n.HasMeta("boing")) return; // mid-boing: its scale now isn't its rest
        var s = n.Scale;
        n.SetMeta("boing", true);
        n.Scale = s * new Vector3(1.08f, 0.88f, 1.08f);
        var t = n.CreateTween();
        t.TweenProperty(n, "scale", s, 0.4).SetTrans(Tween.TransitionType.Elastic).SetEase(Tween.EaseType.Out);
        t.TweenCallback(Callable.From(() => n.RemoveMeta("boing")));
    }

    /// Drop a node in from a little above its spot, with a bounce (loot falling out of a slime).
    public static void Land(Node3D n)
    {
        var to = n.Position;
        n.Position = to + Vector3.Up * 0.8f;
        n.CreateTween().TweenProperty(n, "position", to, 0.5).SetTrans(Tween.TransitionType.Bounce).SetEase(Tween.EaseType.Out);
    }

    public static void Number(Node3D parent, Vector3 pos, string text, Color c)
    {
        var l = new Label3D
        {
            Text = text,
            Position = pos,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 28,
            OutlineSize = 8,
            PixelSize = 0.01f,
            Modulate = c,
            OutlineModulate = Toon.Ink,
            NoDepthTest = true,
        };
        parent.AddChild(l);
        var t = l.CreateTween();
        t.TweenProperty(l, "position", pos + Vector3.Up * 0.8f, 0.7);
        t.Parallel().TweenProperty(l, "modulate:a", 0f, 0.7).SetDelay(0.3);
        FreeAfter(l, 0.8);
    }

    public static void Shot(Node3D parent, Vector3 from, Vector3 to, Color c, float size)
    {
        var m = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = size, Height = size * 2, RadialSegments = 6, Rings = 3, Material = Flat(c) },
            Position = from
        };
        parent.AddChild(m);
        var time = from.DistanceTo(to) / 22f;
        m.CreateTween().TweenProperty(m, "position", to, time);
        FreeAfter(m, time + 0.02);
    }

    public static void Ring(Node3D parent, Vector3 pos, Color c, float radius)
    {
        var m = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.9f, OuterRadius = 1f, Rings = 16, RingSegments = 3, Material = Flat(c) },
            Position = pos + Vector3.Up * 0.1f, Scale = Vector3.One * 0.2f
        };
        parent.AddChild(m);
        m.CreateTween().TweenProperty(m, "scale", new Vector3(radius, 1, radius), 0.35);
        FreeAfter(m, 0.4);
    }
}