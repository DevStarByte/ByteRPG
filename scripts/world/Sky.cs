using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Day/night cycle, calendar, seasons and weather. The host owns the clock, the day counter and the weather and
/// broadcasts them; peers animate between updates. A new day starts at 6:00 (Calendar.Morning) or when everyone sleeps.
public partial class Sky : Node
{
    public const double DayLength = 24 * 60 * 1.5; // a full day: 1.5 real seconds per game minute (36 minutes)
    public static string[] WeatherNames => L.T("Weather_Names").Split('|');

    /// Weather each season can roll, with weights.
    static readonly (int Weather, float Weight)[][] SeasonWeather =
    {
        new[] { (0, 0.5f), (1, 0.25f), (2, 0.25f) },
        new[] { (0, 0.7f), (1, 0.3f) },
        new[] { (0, 0.45f), (1, 0.25f), (3, 0.3f) },
        new[] { (0, 0.5f), (4, 0.5f) },
    };

    public double Time = 0.3; // 0..1, 0.25 = morning, 0.5 = noon, 0.75 = sunset, 0 = midnight
    public int Weather;
    public int Tomorrow; // the forecast: the weather the next day starts with (the host rolls it a day ahead)
    public int DayCount; // days since Spring 1, year 1
    public int Season => Calendar.Season(DayCount);
    public bool Raining => Weather is 1 or Storm;

    /// Rare special days (about 1 in 14): they last the whole day. A storm counts as rain; a meteor shower is a clear day
    /// whose night rains shooting stars (Events).
    public const int Storm = 5, Fog = 6, Meteors = 7;
    static readonly int[][] SeasonSpecials = { new[] { Storm, Fog, Meteors }, new[] { Storm, Meteors }, new[] { Storm, Fog, Meteors }, new[] { Fog, Meteors } };
    const float SpecialChance = 0.07f;

    /// "Tomorrow: Rain. ..." for the request board.
    public string Forecast => L.T("Forecast_Line", Tomorrow == 0 ? L.T("Weather_Sunny") : WeatherNames[Tomorrow]) +
                              (Tomorrow is 1 or Storm ? " " + L.T("Forecast_Rain") : "");

    /// Host: a new day began (after DayCount changed). Bool: the season changed too.
    public System.Action<bool>? DayStarted;

    /// Host: the weather changed during the day.
    public System.Action? WeatherChanged;

    public readonly HashSet<long> Sleepers = new(); // host
    public readonly HashSet<long> InBed = new(); // everyone: who the host counts as in bed tonight
    readonly RandomNumberGenerator _rng = new();
    double _syncT, _weatherT = 120, _boltT = 8;
    float _flash; // lightning flash 0..1 (local)
    int _shownSeason = -1;
    CpuParticles3D _rain = null!, _petals = null!, _leaves = null!, _snow = null!, _fireflies = null!;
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
        _rain = Particles(new BoxMesh { Size = new Vector3(0.02f, 0.35f, 0.02f) }, new Color("#a9c9ff"), 400,
            new Vector3(0, -14, 0), 0.9);
        _petals = Particles(new BoxMesh { Size = new Vector3(0.16f, 0.03f, 0.12f) }, new Color("#ffc0db"), 160,
            new Vector3(1.5f, -1.2f, 0.6f), 4);
        _leaves = Particles(new BoxMesh { Size = new Vector3(0.2f, 0.03f, 0.14f) }, new Color("#ffa86b"), 110,
            new Vector3(1.2f, -1.6f, 0.4f), 4);
        _snow = Particles(new SphereMesh { Radius = 0.05f, Height = 0.1f, RadialSegments = 4, Rings = 2 }, Colors.White,
            300, new Vector3(0.3f, -1.4f, 0), 5);
        // fireflies: slow glowing dots drifting around you at knee to head height
        _fireflies = Particles(new SphereMesh { Radius = 0.045f, Height = 0.09f, RadialSegments = 6, Rings = 3 }, new Color("#fff3a0"), 40,
            new Vector3(0, 0.08f, 0), 5);
        _fireflies.Position = Vector3.Up * 0.8f;
        _fireflies.EmissionBoxExtents = new Vector3(10, 0.8f, 10);
        _fireflies.Direction = Vector3.Up;
        _fireflies.Spread = 180;
        _fireflies.InitialVelocityMin = 0.1f;
        _fireflies.InitialVelocityMax = 0.4f;
        foreach (var p in new[] { _petals, _leaves })
        {
            p.AngularVelocityMin = -180;
            p.AngularVelocityMax = 180;
        }
    }

    CpuParticles3D Particles(Mesh mesh, Color c, int amount, Vector3 gravity, double life)
    {
        mesh.SurfaceSetMaterial(0,
            new StandardMaterial3D { AlbedoColor = c, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded });
        var p = new CpuParticles3D
        {
            Mesh = mesh, Amount = amount, Lifetime = life, EmissionShape = CpuParticles3D.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(14, 0.5f, 14),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Gravity = gravity, Direction = Vector3.Down,
            InitialVelocityMin = 0.5f, InitialVelocityMax = 1.5f, Emitting = false, Position = Vector3.Up * 9,
        };
        G.Cam.AddChild(p); // follows the local camera so weather is always around you
        return p;
    }

    public override void _Process(double delta)
    {
        var before = Time;
        Time = (Time + delta / DayLength) % 1;
        if (Multiplayer.IsServer())
        {
            if (before < Calendar.Morning && Time >= Calendar.Morning) NewDay();
            if ((_weatherT -= delta) <= 0 && Weather < Storm) // special days keep their weather
            {
                _weatherT = _rng.RandfRange(400, 800); // a few weather changes a day
                var was = Weather;
                Weather = RollWeather(Season);
                Push();
                if (was != Weather) WeatherChanged?.Invoke();
            }

            if ((_syncT += delta) > 5)
            {
                _syncT = 0;
                Push();
            }
        }

        Apply(delta);
    }

    int RollWeather(int season)
    {
        var table = SeasonWeather[season];
        var r = _rng.Randf() * table.Sum(t => t.Weight);
        foreach (var (w, weight) in table)
        {
            if ((r -= weight) <= 0) return w;
        }

        return table[0].Weather;
    }

    /// Tomorrow's weather: now and then a special day, else the season's usual.
    int RollDay(int season) => _rng.Randf() < SpecialChance
        ? SeasonSpecials[season][_rng.RandiRange(0, SeasonSpecials[season].Length - 1)]
        : RollWeather(season);

    /// Host: the clock passed 6:00, or everyone slept.
    void NewDay()
    {
        var season = Season;
        DayCount++;
        Sleepers.Clear();
        Weather = Tomorrow;
        Tomorrow = RollDay(Calendar.Season(DayCount + 1));
        _weatherT = _rng.RandfRange(400, 800); // a few weather changes a day
        GD.Print($"new day: {Calendar.Date(DayCount)}, {WeatherNames[Weather]}");
        Push();
        DayStarted?.Invoke(Season != season);
    }

    /// Host: world save.
    public void Restore(int dayCount, double time)
    {
        DayCount = Mathf.Max(0, dayCount);
        Time = time is >= 0 and < 1 ? time : 0.3;
        Weather = RollWeather(Season);
        Tomorrow = RollDay(Calendar.Season(DayCount + 1));
        Push();
    }

    /// Host: send clock, date and weather (periodically, and to catch up new joiners).
    public void Push() => Rpc(nameof(SetSky), Time, Weather, DayCount, Tomorrow);

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SetSky(double time, int weather, int dayCount, int tomorrow)
    {
        Tomorrow = tomorrow;
        Time = time;
        if (weather != Weather) GD.Print($"weather: {WeatherNames[weather]}");
        Weather = weather;
        DayCount = dayCount;
        G.RefreshHud();
    }

    // ---------- sleeping ----------

    /// Local: F at a bed. Sleeping again gets you up.
    public void RequestSleep() => RpcId(1, nameof(Sleep));

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Sleep()
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        if (!G.Roster.ContainsKey(id) || G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p ||
            Beds.Near(GetTree(), p.GlobalPosition) == null && !G.Home.BedNear(p.GlobalPosition) || !Beds.Bedtime(Time)) return;
        if (!Sleepers.Add(id))
        {
            Sleepers.Remove(id);
            Rpc(nameof(Sleeping), id, false, Sleepers.Count, G.Roster.Count);
            return;
        }

        Rpc(nameof(Sleeping), id, true, Sleepers.Count, G.Roster.Count);
        if (!G.Roster.Keys.All(Sleepers.Contains)) return;
        // everyone is in bed: skip to the next morning
        Rpc(nameof(Night));
        GetTree().CreateTimer(1.2).Timeout += () =>
        {
            if (!IsInstanceValid(this)) return;
            Time = Calendar.Morning;
            NewDay();
        };
    }

    /// Host: someone left; maybe everyone left is asleep now.
    public void PeerLeft(long id)
    {
        Sleepers.Remove(id);
        if (Sleepers.Count > 0 && G.Roster.Keys.All(Sleepers.Contains))
        {
            Time = Calendar.Morning;
            NewDay();
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Sleeping(long id, bool asleep, int sleeping, int total)
    {
        if (asleep) InBed.Add(id);
        else InBed.Remove(id);
        var p = G.Players.GetNodeOrNull<Player>(id.ToString());
        if (asleep) p?.Say("zzz");
        if (asleep && id == Multiplayer.GetUniqueId() && p != null && p.Chibi.Rest == Resting.None && Beds.Near(GetTree(), p.GlobalPosition) is { } bed)
            p.RestAt(Resting.Lie, Resting.LieIn(bed));
        var name = p?.PlayerName ?? "?";
        if (total > 1)
            G.Chat.Add(asleep ? L.T("Sky_WentToBed", name, sleeping, total) : L.T("Sky_GotUp", name),
                Toon.Lilac.Lightened(0.3f));
        GD.Print($"sleep: {name} {asleep} {sleeping}/{total}");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Night()
    {
        InBed.Clear();
        Audio.Play("sleep");
        G.Fade(5, Bedtime.Line(G, GD.Randf()));
    }

    // ---------- visuals ----------

    void Apply(double delta)
    {
        if (_shownSeason != Season || TownTree.Season != Season) ShowSeason();
        // inside a house room (a player's or a villager's): only the room, in a warm dark, like its own level
        var room = G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString()) is { } me && InRoom(me.GlobalPosition);
        var indoor = G.World.Level?.Indoor == true || room;
        _rain.Emitting = !indoor && Raining;
        _petals.Emitting = !indoor && Weather == 2;
        _leaves.Emitting = !indoor && Weather == 3;
        _snow.Emitting = !indoor && Weather == 4;
        _fireflies.Emitting = !indoor && Season == 1 && Weather == 0 && Time is > 0.78 and < 0.97; // summer evenings
        Ambience(indoor, room);
        Lightning(delta, !indoor);
        if (indoor && !room) return; // caves keep the lighting set in their scene
        var i = 1;
        while (Keys[i].T < Time) i++;
        var (a, b) = (Keys[i - 1], Keys[i]);
        var k = (float)((Time - a.T) / (b.T - a.T));
        var w = G.World;
        var grey = Weather switch { 1 => 0.35f, Storm => 0.6f, Fog => 0.45f, 4 => 0.2f, _ => 0f };
        w.Env.BackgroundColor = a.Sky.Lerp(b.Sky, k).Lerp(new Color(Weather == Storm ? "#6d7388" : "#9aa3b8"), grey).Lerp(Colors.White, _flash * 0.6f);
        if (!w.Env.HasMeta("fog0")) w.Env.SetMeta("fog0", w.Env.FogDensity); // levels may share a cached Environment
        w.Env.FogDensity = Weather == Fog && !room ? 0.05f : (float)w.Env.GetMeta("fog0"); // a fog day: the world fades out a few steps away
        w.Env.AmbientLightColor = a.Amb.Lerp(b.Amb, k);
        w.Env.FogLightColor = w.Env.BackgroundColor.Lerp(Colors.White, 0.3f); // haze follows the sky, dark at night
        if (room)
        {
            w.Env.BackgroundColor = new Color("#2e2538");
            w.Env.FogLightColor = w.Env.BackgroundColor;
            w.Env.AmbientLightColor = new Color("#ffe6cc"); // lamplight, whatever the hour outside
        }

        w.Sun.LightColor = a.Sun.Lerp(b.Sun, k);
        w.Sun.LightEnergy = Mathf.Lerp(a.Energy, b.Energy, k) * (1 - grey * 0.6f) + _flash * 2;
        // sun swings across the sky by day; at night the same light acts as soft moonlight from above
        var arc = (float)(Time * Mathf.Tau);
        w.Sun.Rotation = new Vector3(-Mathf.Lerp(0.5f, 1.3f, Mathf.Abs(Mathf.Sin(arc))), arc, 0);
    }

    /// Storms, outdoors (local, not synced: it's only a look): now and then a white flash and a rumble of thunder.
    void Lightning(double delta, bool outside)
    {
        _flash = Mathf.Max(0, _flash - (float)delta * 5);
        if (Weather != Storm || !outside || (_boltT -= delta) > 0) return;
        _boltT = _rng.RandfRange(7, 20);
        _flash = 1;
        GetTree().CreateTimer(_rng.RandfRange(0.3f, 1.2f)).Timeout += () => Audio.Play("thunder", -4); // sound lags the light
    }

    /// Inside a house room (a player's or a villager's).
    public bool InRoom(Vector3 at) => G.Houses.AreaAt(at) != null || TownHouse.RoomAt(GetTree(), at) != null;

    /// Under the open sky in the level shown here: umbrellas and kites come out.
    public bool Outdoors(Vector3 at) => G.World.Level is { Indoor: false } && !InRoom(at);

    /// Recolor trees and grass for the season (also after a level loads, since the new level's props start plain).
    void ShowSeason()
    {
        _shownSeason = Season;
        TownTree.Season = TownGround.Season = Season;
        foreach (var n in GetTree().GetNodesInGroup("seasonal").OfType<Prop>()) n.Reseason();
    }

    /// Back to the menu: its backdrop trees use their own colors again.
    public override void _ExitTree()
    {
        TownTree.Season = TownGround.Season = -1;
        Audio.Hush();
        Audio.Music("menu"); // Apply may have picked a level song after Main asked for the menu's this frame
    }

    /// Background loops: weather and the hour outdoors, rain on the roof and a fire in a house room, nothing in caves.
    /// Music too: the lullaby in a house room, fairground bells in town on festival day, else the level's song.
    void Ambience(bool indoor, bool room)
    {
        var outside = !indoor;
        var snowy = Weather == 4 || G.World.Level?.SceneFilePath.EndsWith("Snowfield.tscn") == true;
        Audio.Bed("rain", outside && Raining, Weather == Storm ? -6 : -10);
        Audio.Bed("roof", room && Raining, -12);
        Audio.Bed("birds", outside && Time is > 0.24 and < 0.78 && Weather is 0 or 2 or 3 or Meteors && !snowy, -12);
        Audio.Bed("crickets", outside && Time is > 0.8 or < 0.2 && Season != 3 && !Raining && !snowy, -16);
        Audio.Bed("wind", outside && (snowy || Weather is 3 or Storm), -14);
        Audio.Bed("fire", room, -12);
        Audio.Bed("waves", outside && G.World.Level?.SceneFilePath.EndsWith("Beach.tscn") == true, -10);
        var level = G.World.Current;
        Audio.Music(room ? "home"
            : level.EndsWith("Town.tscn") && Festivals.Today(DayCount) ? "festival"
            : Audio.SongFor(G.World.Level, level));
    }

    /// Level changed: its props are built for no season yet.
    public void LevelLoaded() => _shownSeason = -1;
}