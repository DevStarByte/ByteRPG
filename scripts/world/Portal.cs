using System.Linq;
using Godot;

namespace ByteRPG;

/// Walk into it to go to Target (a level scene). Only you go: friends can be in other levels (the host allows it).
[Tool, GlobalClass]
public partial class Portal : Prop
{
    [Export(PropertyHint.File, "*.tscn")]
    public string Target
    {
        get => _target;
        set
        {
            _target = value;
            Rebuild();
        }
    }

    [Export]
    public string Label
    {
        get => _label;
        set
        {
            _label = value;
            Rebuild();
        }
    }

    string _target = "", _label = "";
    static double _cooldownUntil;
    MeshInstance3D? _ring;
    CpuParticles3D? _sparks;

    protected override void Build(Node3D g)
    {
        _ring = Toon.Add(g, new TorusMesh { InnerRadius = 0.85f, OuterRadius = 1.05f, Rings = 32, RingSegments = 12 },
            Toon.Lilac, Vector3.Up * 1.1f);
        _ring.Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
        foreach (var x in new[] { -0.75f, 0.75f }) // two stones the ring rests on
            Toon.Add(g, new SphereMesh { Radius = 0.3f, Height = 0.4f, RadialSegments = 12, Rings = 6 },
                new Color("#c8bfd6"), new Vector3(x, 0.12f, 0));
        g.AddChild(_sparks = new CpuParticles3D
        {
            Amount = 16, Lifetime = 1.6, Position = Vector3.Up * 0.3f,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(0.8f, 0.1f, 0.2f),
            Direction = Vector3.Up, Spread = 15, InitialVelocityMin = 0.6f, InitialVelocityMax = 1.2f,
            Gravity = Vector3.Zero, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Mesh = new PrismMesh
            {
                Size = new Vector3(0.08f, 0.08f, 0.02f),
                Material = new StandardMaterial3D
                    { AlbedoColor = Toon.Lilac.Lightened(0.3f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }
            },
        });
        var disc = new MeshInstance3D
        {
            Mesh = new CylinderMesh
            {
                TopRadius = 0.86f, BottomRadius = 0.86f, Height = 0.02f, RadialSegments = 32,
                Material = new StandardMaterial3D
                {
                    AlbedoColor = Toon.Sky with { A = 0.55f }, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
                }
            },
        };
        _ring.AddChild(disc); // spins with the ring; the torus and the cylinder share their local Y axis
        g.AddChild(new Label3D
        {
            Text = Label == "" ? L.T("Place_Portal") : $"→ {L.Place(Label)}", Position = Vector3.Up * 2.5f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 32, OutlineSize = 8, PixelSize = 0.01f, Modulate = Toon.Lilac.Lightened(0.4f),
            OutlineModulate = Toon.Ink,
        });
    }

    public override void _Process(double delta)
    {
        if (_ring != null)
        {
            _ring.Rotation = _ring.Rotation with { Y = _ring.Rotation.Y + (float)delta * 0.8f }; // slow spin
            if (_sparks != null) _sparks.Rotation = _sparks.Rotation with { Y = _ring.Rotation.Y }; // sparks rise along the ring
        }
        if (Engine.IsEditorHint() || Target == "") return;
        var now = Time.GetTicksMsec() / 1000.0;
        if (now < _cooldownUntil) return;
        var me = GetTree().GetNodesInGroup("players").OfType<Player>().FirstOrDefault(p => p.Cam != null);
        if (me == null || me.GlobalPosition.DistanceTo(GlobalPosition) > 1.3f) return;
        _cooldownUntil = now + 3;
        GetTree().Root.GetNodeOrNull<Game>("Main/Game")?.RequestTravel(Target);
    }
}