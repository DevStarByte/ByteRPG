using Godot;

namespace ByteRPG;

/// Day/night cycle and weather. The host owns the clock and weather and broadcasts them; peers animate between updates.
public partial class Sky : Node
{
    public const double DayLength = 480; // seconds for a full day
    public static readonly string[] WeatherNames = { "Clear", "Rain", "Blossom wind" };
    public double Time = 0.3;            // 0..1, 0.25 = morning, 0.5 = noon, 0.75 = sunset, 0 = midnight
    public int Weather;
    readonly RandomNumberGenerator _rng = new();
    double _syncT, _weatherT = 120;
    CpuParticles3D _rain = null!, _petals = null!;
    Game G => GetParent<Game>();

    // Keyframes: time -> (sky, ambient, sun color, sun energy)
    static readonly (double T, Color Sky, Color Amb, Color Sun, float Energy)[] Keys =
    {
        (0.00, new("#2b2d5c"), new("#5a5fa8"), new("#9fb4ff"), 0.25f),
        (0.22, new("#ffc8d8"), new("#c9a7d6"), new("#ffd1dc"), 0.6f),
        (0.30, new("#cfe8ff"), new("#b9a8e0"), new("#fff4e0"), 1.1f),
        (0.68, new("#cfe8ff"), new("#b9a8e0"), new("#fff4e0"), 1.1f),
        (0.76, new("#ffb99a"), new("#d9a0c0"), new("#ffb08a"), 0.8f),
        (0.84, new("#3a3570"), new("#6a64b0"), new("#9fb4ff"), 0.3f),
        (1.00, new("#2b2d5c"), new("#5a5fa8"), new("#9fb4ff"), 0.25f),
    };

    public override void _Ready()
    {
        _rain = Particles(new BoxMesh { Size = new Vector3(0.02f, 0.35f, 0.02f) }, new Color("#a9c9ff"), 400, new Vector3(0, -14, 0), 0.9);
        _petals = Particles(new BoxMesh { Size = new Vector3(0.16f, 0.03f, 0.12f) }, new Color("#ffc0db"), 160, new Vector3(1.5f, -1.2f, 0.6f), 4);
        _petals.AngularVelocityMin = -180;
        _petals.AngularVelocityMax = 180;
    }

    CpuParticles3D Particles(Mesh mesh, Color c, int amount, Vector3 gravity, double life)
    {
        mesh.SurfaceSetMaterial(0, new StandardMaterial3D { AlbedoColor = c, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded });
        var p = new CpuParticles3D
        {
            Mesh = mesh, Amount = amount, Lifetime = life, EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(14, 0.5f, 14),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Gravity = gravity, Direction = Vector3.Down, InitialVelocityMin = 0.5f, InitialVelocityMax = 1.5f, Emitting = false, Position = Vector3.Up * 9,
        };
        G.Cam.AddChild(p); // follows the local camera so weather is always around you
        return p;
    }

    public override void _Process(double delta)
    {
        Time = (Time + delta / DayLength) % 1;
        if (Multiplayer.IsServer())
        {
            if ((_weatherT -= delta) <= 0)
            {
                _weatherT = _rng.RandfRange(90, 180);
                Weather = _rng.Randf() < 0.5f ? 0 : _rng.RandiRange(1, 2);
                Push();
            }
            if ((_syncT += delta) > 5) { _syncT = 0; Push(); }
        }
        Apply();
    }

    /// Host: send clock and weather (periodically, and to catch up new joiners).
    public void Push() => Rpc(nameof(SetSky), Time, Weather);

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SetSky(double time, int weather)
    {
        Time = time;
        if (weather != Weather) GD.Print($"weather: {WeatherNames[weather]}");
        Weather = weather;
    }

    void Apply()
    {
        var indoor = G.World.Level?.Indoor == true;
        _rain.Emitting = !indoor && Weather == 1;
        _petals.Emitting = !indoor && Weather == 2;
        if (indoor) return; // caves keep the lighting set in their scene
        var i = 1;
        while (Keys[i].T < Time) i++;
        var (a, b) = (Keys[i - 1], Keys[i]);
        var k = (float)((Time - a.T) / (b.T - a.T));
        var w = G.World;
        var rainy = Weather == 1 ? 0.35f : 0;
        w.Env.BackgroundColor = a.Sky.Lerp(b.Sky, k).Lerp(new Color("#9aa3b8"), rainy);
        w.Env.AmbientLightColor = a.Amb.Lerp(b.Amb, k);
        w.Sun.LightColor = a.Sun.Lerp(b.Sun, k);
        w.Sun.LightEnergy = Mathf.Lerp(a.Energy, b.Energy, k) * (1 - rainy * 0.6f);
        // sun swings across the sky by day; at night the same light acts as soft moonlight from above
        var arc = (float)(Time * Mathf.Tau);
        w.Sun.Rotation = new Vector3(-Mathf.Lerp(0.5f, 1.3f, Mathf.Abs(Mathf.Sin(arc))), arc, 0);
    }
}
