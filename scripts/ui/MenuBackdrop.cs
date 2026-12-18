using System.Collections.Generic;
using Godot;

namespace Bytebloom;

/// The live 3D scene behind the menus: the town, a slowly circling camera, chibis bouncing around the fountain, petals.
public partial class MenuBackdrop : Node3D
{
    readonly List<(Chibi Chibi, float Angle, float Radius, float Speed)> _walkers = new();
    Camera3D _cam = null!;
    double _t;

    public override void _Ready()
    {
        AddChild(GD.Load<PackedScene>("res://scenes/levels/Town.tscn").Instantiate());
        Settings.ApplyShadows(GetTree());
        _cam = new Camera3D { Fov = 50, Current = true };
        AddChild(_cam);
        var rng = new RandomNumberGenerator();
        for (var i = 0; i < 7; i++)
        {
            var look = new Look(rng.RandiRange(0, Look.SpeciesNames.Length - 1), rng.RandiRange(0, 7),
                rng.RandiRange(0, Look.HatNames.Length - 1), rng.RandiRange(0, 3),
                rng.RandiRange(0, Look.OutfitNames.Length - 1), rng.RandiRange(0, 7),
                Eyes: rng.RandiRange(0, Look.EyeNames.Length - 1), Marks: rng.RandiRange(0, Look.MarkNames.Length - 1),
                Accessory: rng.RandiRange(0, Look.AccessoryNames.Length - 1)).Valid();
            var c = new Chibi(look) { Walking = true };
            AddChild(c);
            _walkers.Add((c, i * Mathf.Tau / 7, 3.2f + i % 3 * 0.7f, rng.RandfRange(0.35f, 0.6f)));
        }

        var petals = new CpuParticles3D
        {
            Mesh = new BoxMesh
            {
                Size = new Vector3(0.16f, 0.03f, 0.12f),
                Material = new StandardMaterial3D
                    { AlbedoColor = new Color("#ffc0db"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }
            },
            Amount = 120, Lifetime = 6, EmissionShape = CpuParticles3D.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(18, 1, 18),
            Gravity = new Vector3(1.2f, -1, 0.5f), AngularVelocityMin = -180, AngularVelocityMax = 180,
            Position = Vector3.Up * 10, Preprocess = 6,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(petals);
    }

    public override void _Process(double delta)
    {
        _t += delta;
        var a = (float)_t * 0.06f;
        _cam.Position = new Vector3(Mathf.Sin(a) * 17, 6.5f, Mathf.Cos(a) * 17);
        _cam.LookAt(new Vector3(0, 1.2f, 0));
        for (var i = 0; i < _walkers.Count; i++)
        {
            var (c, start, r, speed) = _walkers[i];
            var ang = start + (float)_t * speed;
            c.Position = new Vector3(Mathf.Cos(ang) * r, 0, Mathf.Sin(ang) * r);
            c.Rotation =
                new Vector3(0, Mathf.Pi - ang, 0); // chibis face -Z; this points them along their walking direction
        }
    }
}