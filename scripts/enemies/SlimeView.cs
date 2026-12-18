using Godot;

namespace Bytebloom;

/// What everyone sees of a slime: a bouncy blob that follows the host's updates.
public partial class SlimeView : Node3D
{
    static readonly Color[] Colors = { Toon.Mint, Toon.Sky, Toon.Pink, Toon.Lilac };
    public Vector3 Target;
    public float HpFrac = 1;
    Node3D _blob = null!;
    QuadMesh _fill = null!;
    float _shownFrac = -1;
    const float BarW = 0.56f;
    Node3D _barRoot = null!;
    double _t;

    readonly float _size = 1;

    public SlimeView(int id, float size)
    {
        _t = id;
        _size = size;
    }

    public SlimeView() { }

    public override void _Ready()
    {
        var c = _size > 1.5f ? Toon.Pink : Colors[(int)_t % Colors.Length];
        Scale = Vector3.One * _size;
        _blob = new Node3D();
        AddChild(_blob);
        Toon.Add(_blob, new SphereMesh { Radius = 0.45f, Height = 0.6f, RadialSegments = 24, Rings = 12 }, c, new Vector3(0, 0.3f, 0));
        foreach (var s in new[] { -1, 1 })
            Toon.Add(_blob, new SphereMesh { Radius = 0.05f, Height = 0.12f, RadialSegments = 6, Rings = 3 }, Toon.Ink, new Vector3(s * 0.13f, 0.36f, -0.38f), false);
        Toon.Add(_blob, new SphereMesh { Radius = 0.08f, Height = 0.1f, RadialSegments = 6, Rings = 3 }, Godot.Colors.White, new Vector3(-0.18f, 0.5f, -0.25f), false);
        if (_size > 1.5f) // King Slime crown
        {
            Toon.Add(_blob, new CylinderMesh { TopRadius = 0.17f, BottomRadius = 0.15f, Height = 0.12f, RadialSegments = 8 }, new Color("#ffd76a"), new Vector3(0, 0.62f, 0));
            for (var i = 0; i < 5; i++)
            {
                var a = i * Mathf.Tau / 5;
                Toon.Add(_blob, new SphereMesh { Radius = 0.035f, Height = 0.07f, RadialSegments = 6, Rings = 3 }, new Color("#ffd76a"), new Vector3(Mathf.Cos(a) * 0.16f, 0.71f, Mathf.Sin(a) * 0.16f), false);
            }
        }

        _barRoot = new Node3D { Position = Vector3.Up * 0.95f, Visible = false };
        AddChild(_barRoot);
        _barRoot.AddChild(Quad(new Color("#4a3a5c"), 0.62f, 0.1f, 0));
        var fill = Quad(new Color("#ff6f9f"), BarW, 0.06f, 1);
        _fill = (QuadMesh)fill.Mesh;
        _barRoot.AddChild(fill);
        Target = Position;
    }

    static MeshInstance3D Quad(Color c, float w, float h, int priority) => new()
    {
        Mesh = new QuadMesh
        {
            Size = new Vector2(w, h),
            // alpha mode so RenderPriority orders fill over background (priority does nothing for opaque materials)
            Material = new StandardMaterial3D
            {
                AlbedoColor = c, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                NoDepthTest = true,
                RenderPriority = priority,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha
            },
        },
    };

    public override void _Process(double delta)
    {
        var step = Target - Position;
        var moving = step.LengthSquared() > 0.0004f;
        Position = Position.Lerp(Target, 1 - Mathf.Exp(-10 * (float)delta));
        if (moving)
            _blob.Rotation = new Vector3(0, Mathf.LerpAngle(_blob.Rotation.Y, Mathf.Atan2(-step.X, -step.Z), 0.2f), 0);
        _t += delta * (moving ? 9 : 3);
        var hop = Mathf.Abs(Mathf.Sin((float)_t));
        _blob.Position = new Vector3(0, moving ? hop * 0.3f : 0, 0);
        _blob.Scale = new Vector3(1 + (1 - hop) * 0.12f, 1 - (1 - hop) * 0.12f, 1 + (1 - hop) * 0.12f);
        _barRoot.Visible = HpFrac < 0.999f;
        if (!Mathf.IsEqualApprox(_shownFrac, HpFrac))
        {
            // billboards ignore node scale, so resize the quad itself and keep it anchored on the left
            _shownFrac = HpFrac;
            var w = BarW * Mathf.Clamp(HpFrac, 0.01f, 1);
            _fill.Size = new Vector2(w, 0.06f);
            _fill.CenterOffset = new Vector3(-(BarW - w) / 2, 0, 0);
        }
    }

    public void Hit()
    {
        var t = CreateTween();
        _blob.Scale = new Vector3(1.35f, 0.65f, 1.35f);
        t.TweenProperty(_blob, "scale", Vector3.One, 0.2);
    }
}