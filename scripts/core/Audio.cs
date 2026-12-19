using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Bytebloom;

/// Music and sound effects. Everything is synthesized in code (soft bells, plucks, pads), so the game is never
/// silent and needs no files. Drop `assets/audio/sfx/<name>.ogg` or `assets/audio/music/<song>.ogg` in to replace
/// any of them; the names are the keys of Sfx, Loops and Songs below. Lives under Main; local only, no network cost.
public partial class Audio : Node
{
    static Audio? _i;
    const int Rate = 22050;
    static readonly Dictionary<string, AudioStream?> Cache = new();
    AudioStreamPlayer _music = null!;
    string _song = "", _pending = "";
    Task<byte[]>? _render;
    Tween? _fade;
    bool _silent;

    public override void _Ready()
    {
        _i = this;
        _silent = DisplayServer.GetName() == "headless"; // tests and dedicated runs: no sound, no synth work
        Bus("Music");
        Bus("Sfx");
        ApplyVolumes();
        _music = new AudioStreamPlayer { Bus = "Music" };
        AddChild(_music);
        GetTree().NodeAdded += OnNodeAdded;
    }

    public override void _ExitTree()
    {
        GetTree().NodeAdded -= OnNodeAdded;
        if (_i == this) _i = null;
    }

    static void Bus(string name)
    {
        if (AudioServer.GetBusIndex(name) >= 0) return;
        AudioServer.AddBus();
        var i = AudioServer.BusCount - 1;
        AudioServer.SetBusName(i, name);
        AudioServer.SetBusSend(i, "Master");
    }

    /// Called at start and whenever the volume sliders move.
    public static void ApplyVolumes()
    {
        foreach (var (name, v) in new[] { ("Master", Settings.MasterVolume), ("Music", Settings.MusicVolume), ("Sfx", Settings.SfxVolume) })
        {
            var i = AudioServer.GetBusIndex(name);
            if (i < 0) continue;
            AudioServer.SetBusMute(i, v <= 0.001f);
            AudioServer.SetBusVolumeDb(i, Mathf.LinearToDb(Mathf.Max(v, 0.001f)));
        }
    }

    /// Every button in every menu clicks softly.
    void OnNodeAdded(Node n)
    {
        if (n is not BaseButton b || b.HasMeta("audio")) return;
        b.SetMeta("audio", true);
        b.Pressed += () => Play("click");
    }

    // ---------- sound effects ----------

    /// A sound everyone at this computer hears equally (UI, your own events).
    public static void Play(string name, float volumeDb = 0)
    {
        if (_i == null || _i._silent || Get(name) is not { } s) return;
        var p = new AudioStreamPlayer
        {
            Stream = s,
            Bus = "Sfx",
            VolumeDb = volumeDb,
            PitchScale = (float)GD.RandRange(0.95, 1.05)
        };
        _i.AddChild(p);
        p.Play();
        p.Finished += p.QueueFree;
    }

    /// A sound from a place in the world: quieter the further it is from the camera.
    public static void PlayAt(Vector3 pos, string name, float volumeDb = 0)
    {
        if (_i == null || _i._silent || Get(name) is not { } s) return;
        var p = new AudioStreamPlayer3D
        {
            Stream = s,
            Bus = "Sfx",
            VolumeDb = volumeDb,
            PitchScale = (float)GD.RandRange(0.94, 1.06),
            UnitSize = 6,
            MaxDistance = 45,
            AttenuationFilterCutoffHz = 20500,
        };
        _i.AddChild(p);
        p.GlobalPosition = pos;
        p.Play();
        p.Finished += p.QueueFree;
    }

    static AudioStream? Get(string name)
    {
        if (Cache.TryGetValue(name, out var s)) return s;
        s = Assets.Sound($"audio/sfx/{name}");
        if (s == null && Sfx.TryGetValue(name, out var make)) s = Wav(make(), false);
        else if (s == null && Loops.TryGetValue(name, out var loop)) s = Wav(loop(), true);
        else if (s == null) GD.PushWarning($"audio: no sound named {name}");
        return Cache[name] = s;
    }

    // ---------- ambience ----------

    readonly Dictionary<string, AudioStreamPlayer> _beds = new();
    readonly Dictionary<string, float> _bedDb = new();

    /// A looping background sound (rain, birds, ...) that fades to volumeDb when on and out when off. Cheap to call every frame.
    public static void Bed(string name, bool on, float volumeDb = 0)
    {
        if (_i == null || _i._silent) return;
        if (!on)
        {
            _i._bedDb.Remove(name);
            return;
        }

        _i._bedDb[name] = volumeDb;
        if (_i._beds.ContainsKey(name) || Get(name) is not { } s) return;
        if (s is AudioStreamOggVorbis o) o.Loop = true;
        var p = new AudioStreamPlayer { Stream = s, Bus = "Sfx", VolumeDb = Off };
        _i.AddChild(p);
        p.Play();
        _i._beds[name] = p;
    }

    /// Fades every background loop out (leaving the game).
    public static void Hush() => _i?._bedDb.Clear();

    const float Off = -50;

    void FadeBeds(double delta)
    {
        foreach (var (name, p) in _beds)
        {
            p.VolumeDb = Mathf.MoveToward(p.VolumeDb, _bedDb.GetValueOrDefault(name, Off), (float)delta * 15);
            p.StreamPaused = p.VolumeDb <= Off; // silent loops cost nothing
        }
    }

    /// A looping sound from a spot in the world (the fountain), quieter with distance and never louder than volumeDb
    /// (standing right next to it). Fades in over a second, like the beds. Not in the editor or headless.
    public static void LoopAt(Node3D parent, string name, float volumeDb = 0)
    {
        if (_i == null || _i._silent || Get(name) is not { } s) return;
        if (s is AudioStreamOggVorbis o) o.Loop = true;
        var p = new AudioStreamPlayer3D
        {
            Stream = s, Bus = "Sfx", VolumeDb = Off, MaxDb = volumeDb, UnitSize = 4, MaxDistance = 30,
            AttenuationFilterCutoffHz = 20500,
        };
        // Started a moment after it enters the tree: played (or autoplayed) at once, a 3D player gives ~50 ms at full
        // level before its first volume update, a blast of water every time the title screen opens.
        p.Ready += () =>
        {
            var t = p.CreateTween();
            t.TweenInterval(0.2);
            t.TweenCallback(Callable.From(() => p.Play()));
            t.TweenProperty(p, "volume_db", volumeDb, 1.0);
        };
        parent.AddChild(p);
    }

    // ---------- music ----------

    /// Fades over to a song. Same song again: keeps playing. "" = silence.
    public static void Music(string song)
    {
        if (_i == null || _i._silent || song == _i._song) return;
        _i._song = song;
        _i._pending = song;
        _i._render = null;
        if (song == "")
        {
            _i.FadeTo(null);
            return;
        }

        if (Assets.Sound($"audio/music/{song}") is { } ogg)
        {
            if (ogg is AudioStreamOggVorbis o) o.Loop = true;
            _i.FadeTo(ogg);
            return;
        }

        if (Cache.TryGetValue("music:" + song, out var cached))
        {
            _i.FadeTo(cached);
            return;
        }

        var spec = Songs.GetValueOrDefault(song, Songs["town"]);
        _i._render = Task.Run(() => Pcm(Compose(spec))); // a few tens of ms: keep it off the frame
    }

    /// Music for a level: its Music field, or else its file name (Town.tscn -> "town").
    public static void MusicFor(Level? level, string path) => Music(SongFor(level, path));

    public static string SongFor(Level? level, string path)
    {
        var song = level?.Music is { Length: > 0 } m ? m : path.GetFile().GetBaseName().ToLowerInvariant();
        return LevelSongs.GetValueOrDefault(song, song);
    }

    static readonly Dictionary<string, string> LevelSongs = new() { ["lane"] = "home", ["snowfield"] = "snow" };

    public override void _Process(double delta)
    {
        FadeBeds(delta);
        if (_render is not { IsCompleted: true } r) return;
        _render = null;
        if (r.IsFaulted)
        {
            GD.PushError($"audio: {r.Exception?.GetBaseException().Message}");
            return;
        }

        var s = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Data = r.Result };
        s.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
        s.LoopEnd = r.Result.Length / 2;
        Cache["music:" + _pending] = s;
        FadeTo(s);
    }

    void FadeTo(AudioStream? next)
    {
        _fade?.Kill();
        _fade = CreateTween();
        if (_music.Playing) _fade.TweenProperty(_music, "volume_db", -40f, 0.8);
        _fade.TweenCallback(Callable.From(() =>
        {
            _music.Stop();
            _music.Stream = next;
            if (next == null) return;
            _music.VolumeDb = -40;
            _music.Play();
        }));
        if (next != null) _fade.TweenProperty(_music, "volume_db", -6f, 1.5);
    }

    // ---------- synthesis ----------

    enum Wave
    {
        Sine,
        Triangle,
        Bell,
        Pluck,
        Noise
    }

    /// Adds one note into buf. Frequencies glide from f0 to f1; attack/release in seconds; exponential decay with `decay`.
    static void Note(float[] buf, double at, double dur, double f0, double f1, Wave wave, float amp, double attack = 0.005, double decay = 0, double vibrato = 0)
    {
        var start = (int)(at * Rate);
        var n = (int)(dur * Rate);
        double phase = 0;
        var rng = new Random(start ^ (int)f0);
        float low = 0;
        for (var i = 0; i < n && start + i < buf.Length; i++)
        {
            if (start + i < 0) continue;
            var t = (double)i / Rate;
            var k = (double)i / n;
            var f = f0 + (f1 - f0) * k;
            if (vibrato > 0) f *= 1 + 0.006 * Math.Sin(2 * Math.PI * vibrato * t);
            phase += f / Rate;
            var x = phase % 1;
            double v = wave switch
            {
                Wave.Sine => Math.Sin(2 * Math.PI * x),
                Wave.Triangle => 1 - 4 * Math.Abs(x - 0.5),
                Wave.Bell => Math.Sin(2 * Math.PI * x)
                            + 0.35 * Math.Sin(2 * Math.PI * phase * 2.01) * Math.Exp(-t * 9)
                            + 0.15 * Math.Sin(2 * Math.PI * phase * 3.98) * Math.Exp(-t * 14),
                Wave.Pluck => Math.Sin(2 * Math.PI * x) + 0.4 * Math.Sin(4 * Math.PI * x) * Math.Exp(-t * 18),
                _ => low += (float)((rng.NextDouble() * 2 - 1 - low) * Math.Min(1, f / 4000)), // noise through a simple low-pass at ~f
            };
            var env = Math.Min(1, t / attack) * Math.Min(1, (dur - t) / Math.Min(0.04, dur * 0.3));
            if (decay > 0) env *= Math.Exp(-t * decay);
            buf[start + i] += (float)(v * env * amp);
        }
    }

    static float[] Buf(double secs) => new float[(int)(secs * Rate)];
    static double Hz(int midi) => 440 * Math.Pow(2, (midi - 69) / 12.0);

    static float[] Arp(int[] notes, double step, float amp, double ring = 0.5)
    {
        var b = Buf(step * notes.Length + ring);
        for (var i = 0; i < notes.Length; i++)
            Note(b, i * step, ring, Hz(notes[i]), Hz(notes[i]), Wave.Bell, amp, 0.004, 6);
        return b;
    }

    static float[] Mix(params float[][] parts)
    {
        var len = 0;
        foreach (var p in parts) len = Math.Max(len, p.Length);
        var b = new float[len];
        foreach (var p in parts)
            for (var i = 0; i < p.Length; i++)
                b[i] += p[i];
        return b;
    }

    static float[] One(double secs, Action<float[]> fill)
    {
        var b = Buf(secs);
        fill(b);
        return b;
    }

    /// Every built-in sound. Soft attacks, round tones, nothing harsh: cozy first.
    static readonly Dictionary<string, Func<float[]>> Sfx = new()
    {
        ["click"] = () => One(0.05, b => Note(b, 0, 0.05, 1400, 1250, Wave.Sine, 0.25f, 0.002, 60)),
        ["blip"] = () => One(0.06, b => Note(b, 0, 0.06, 740, 820, Wave.Triangle, 0.22f, 0.003, 40)),
        ["chat"] = () => Mix(Arp(new[] { 81, 88 }, 0.06, 0.18f, 0.25)),
        ["swing"] = () => One(0.18, b => Note(b, 0, 0.18, 900, 2600, Wave.Noise, 0.5f, 0.03, 14)),
        ["throw"] = () => One(0.15, b => Note(b, 0, 0.15, 500, 2200, Wave.Noise, 0.45f, 0.02, 16)),
        ["heal"] = () => Arp(new[] { 72, 76, 79, 84 }, 0.07, 0.22f, 0.6),
        ["sparkle"] = () => Arp(new[] { 88, 91 }, 0.05, 0.14f, 0.35),
        ["hit"] = () => One(0.16, b =>
        {
            Note(b, 0, 0.14, 260, 120, Wave.Sine, 0.6f, 0.002, 18);
            Note(b, 0, 0.05, 2500, 1200, Wave.Noise, 0.3f, 0.001, 50);
        }),
        ["pop"] = () => One(0.35, b =>
        {
            Note(b, 0, 0.12, 380, 980, Wave.Sine, 0.45f, 0.003, 10);
            Note(b, 0.08, 0.27, Hz(96), Hz(96), Wave.Bell, 0.12f, 0.003, 10);
        }),
        ["firework"] = () => Mix(One(0.5, b => Note(b, 0, 0.5, 160, 60, Wave.Noise, 0.5f, 0.002, 7)), // the boom, then crackles
            One(1.0, b =>
            {
                for (var i = 0; i < 9; i++) Note(b, 0.2 + i * 0.08, 0.05, 4000, 2500, Wave.Noise, 0.12f, 0.001, 50);
            })),
        // instruments (see Band): one C-major pentatonic phrase each, so friends playing together sound like a song
        ["flute"] = () => One(1.4, b =>
        {
            var m = new[] { 72, 76, 79, 76, 74, 72 };
            for (var i = 0; i < m.Length; i++) Note(b, i * 0.2, 0.3, Hz(m[i]), Hz(m[i]), Wave.Sine, 0.2f, 0.04, 2, 5);
        }),
        ["lute"] = () => One(1.4, b =>
        {
            var m = new[] { 60, 64, 67, 72, 67, 64 };
            for (var i = 0; i < m.Length; i++) Note(b, i * 0.18, 0.5, Hz(m[i]), Hz(m[i]), Wave.Pluck, 0.25f, 0.003, 6);
        }),
        ["drum"] = () => One(1.2, b =>
        {
            foreach (var t in new[] { 0, 0.4, 0.6 }) Note(b, t, 0.25, 130, 55, Wave.Sine, 0.6f, 0.002, 12);
            foreach (var t in new[] { 0.2, 0.8, 1.0 }) Note(b, t, 0.06, 3000, 1500, Wave.Noise, 0.2f, 0.001, 50);
        }),
        ["roast"] = () => One(0.9, b =>
        {
            for (var i = 0; i < 6; i++) Note(b, i * 0.13, 0.05, 2500, 1200, Wave.Noise, 0.18f, 0.001, 40);
            Note(b, 0.6, 0.3, Hz(84), Hz(84), Wave.Bell, 0.12f, 0.003, 6);
        }),
        ["hurt"] = () => One(0.22, b => Note(b, 0, 0.22, 420, 230, Wave.Triangle, 0.35f, 0.005, 9)),
        ["down"] = () => One(0.7, b =>
        {
            Note(b, 0, 0.3, Hz(72), Hz(71), Wave.Bell, 0.25f, 0.005, 5);
            Note(b, 0.25, 0.45, Hz(67), Hz(64), Wave.Bell, 0.25f, 0.005, 4);
        }),
        ["revive"] = () => Arp(new[] { 67, 72, 76, 79, 84 }, 0.09, 0.22f, 0.7),
        ["levelup"] = () => Mix(Arp(new[] { 72, 76, 79, 84, 88 }, 0.08, 0.25f, 0.9),
            One(1.3, b => Note(b, 0.4, 0.9, Hz(60), Hz(60), Wave.Sine, 0.2f, 0.02, 3))),
        ["fanfare"] = () => Mix(Arp(new[] { 67, 72, 76, 79, 76, 79, 84 }, 0.11, 0.25f, 1.0),
            One(2.0, b =>
            {
                foreach (var m in new[] { 60, 64, 67 }) Note(b, 0.66, 1.3, Hz(m), Hz(m), Wave.Triangle, 0.1f, 0.03, 2);
            })),
        ["pickup"] = () => Arp(new[] { 88, 93 }, 0.06, 0.2f, 0.3),
        ["craft"] = () => Mix(One(0.4, b =>
            {
                Note(b, 0, 0.08, 1800, 900, Wave.Noise, 0.3f, 0.001, 30);
                Note(b, 0.12, 0.08, 1800, 900, Wave.Noise, 0.3f, 0.001, 30);
            }),
            One(0.9, b => Note(b, 0.25, 0.65, Hz(84), Hz(84), Wave.Bell, 0.22f, 0.003, 5))),
        ["eat"] = () => One(0.3, b =>
        {
            Note(b, 0, 0.07, 1200, 600, Wave.Noise, 0.3f, 0.002, 30);
            Note(b, 0.13, 0.07, 1200, 600, Wave.Noise, 0.3f, 0.002, 30);
            Note(b, 0.2, 0.1, 600, 900, Wave.Sine, 0.18f, 0.005, 20);
        }),
        ["splash"] = () => One(0.45, b =>
        {
            Note(b, 0, 0.45, 1800, 500, Wave.Noise, 0.45f, 0.005, 8);
            Note(b, 0, 0.12, 300, 700, Wave.Sine, 0.25f, 0.004, 20);
        }),
        ["bite"] = () => One(0.3, b =>
        {
            Note(b, 0, 0.09, 900, 1500, Wave.Sine, 0.3f, 0.003, 15);
            Note(b, 0.12, 0.12, 900, 1500, Wave.Sine, 0.3f, 0.003, 15);
        }),
        ["catch"] = () => Mix(One(0.4, b => Note(b, 0, 0.35, 1500, 400, Wave.Noise, 0.35f, 0.004, 10)),
            Arp(new[] { 79, 84, 88 }, 0.07, 0.22f, 0.5)),
        ["gather"] = () => One(0.2, b =>
        {
            Note(b, 0, 0.14, 180, 140, Wave.Pluck, 0.4f, 0.002, 22);
            Note(b, 0, 0.04, 2200, 1800, Wave.Noise, 0.25f, 0.001, 60);
        }),
        ["portal"] = () => One(1.1, b =>
        {
            Note(b, 0, 1.1, 220, 880, Wave.Sine, 0.22f, 0.25, 1.5, 6);
            Note(b, 0.1, 1.0, 330, 1320, Wave.Sine, 0.12f, 0.25, 1.5, 7);
            Note(b, 0.4, 0.7, Hz(96), Hz(96), Wave.Bell, 0.08f, 0.01, 5);
        }),
        ["slam"] = () => One(0.6, b =>
        {
            Note(b, 0, 0.5, 110, 45, Wave.Sine, 0.8f, 0.003, 6);
            Note(b, 0, 0.4, 700, 200, Wave.Noise, 0.45f, 0.003, 8);
        }),
        ["emote"] = () => One(0.15, b =>
        {
            Note(b, 0, 0.07, 600, 900, Wave.Triangle, 0.2f, 0.004, 25);
            Note(b, 0.07, 0.08, 900, 1200, Wave.Triangle, 0.2f, 0.004, 25);
        }),
        ["whistle"] = () => One(0.6, b =>
        {
            Note(b, 0, 0.18, 2100, 2100, Wave.Sine, 0.2f, 0.01, 0, 30);
            Note(b, 0.25, 0.35, 2100, 2100, Wave.Sine, 0.2f, 0.01, 0, 30);
        }),
        ["sleep"] = () => Mix(Arp(new[] { 79, 76, 72, 67, 64 }, 0.28, 0.2f, 1.4)),
        ["morning"] = () => Mix(Arp(new[] { 67, 71, 74, 79 }, 0.16, 0.18f, 0.9),
            One(1.2, b =>
            {
                Note(b, 0.75, 0.09, 2100, 2700, Wave.Sine, 0.08f, 0.005, 20);
                Note(b, 0.9, 0.09, 2200, 2800, Wave.Sine, 0.08f, 0.005, 20);
            })),
        ["buy"] = () => Mix(One(0.1, b => Note(b, 0, 0.06, 3000, 2000, Wave.Noise, 0.25f, 0.001, 40)),
            Arp(new[] { 88, 93 }, 0.07, 0.22f, 0.45)),
        ["door"] = () => One(0.5, b => // a creak, then the latch
        {
            Note(b, 0, 0.3, 380, 520, Wave.Triangle, 0.12f, 0.05, 4, 8);
            Note(b, 0.32, 0.12, 180, 120, Wave.Sine, 0.5f, 0.002, 20);
            Note(b, 0.32, 0.04, 2200, 1200, Wave.Noise, 0.2f, 0.001, 60);
        }),
        ["crack"] = () => One(0.4, b => // a rock breaking: a thud and tumbling pebbles
        {
            Note(b, 0, 0.3, 160, 70, Wave.Sine, 0.6f, 0.002, 10);
            Note(b, 0, 0.25, 1800, 400, Wave.Noise, 0.4f, 0.002, 12);
            for (var i = 0; i < 4; i++) Note(b, 0.1 + i * 0.06, 0.04, 2600 - i * 300, 1400, Wave.Noise, 0.15f, 0.001, 50);
        }),
        ["page"] = () => One(0.18, b => Note(b, 0, 0.18, 1800, 3400, Wave.Noise, 0.3f, 0.04, 14)), // a window opens: a paper rustle
        ["thunder"] = () => One(3.0, b => // far-off thunder in a storm: a soft crack, then a long low rumble
        {
            Note(b, 0, 0.35, 1600, 300, Wave.Noise, 0.18f, 0.01, 8);
            Note(b, 0.05, 2.9, 260, 60, Wave.Noise, 0.9f, 0.08, 1.4);
            Note(b, 0.1, 2.5, 55, 38, Wave.Sine, 0.35f, 0.15, 1.6);
        }),
        ["snowball"] = () => One(0.25, b => // a snowball bursts on someone: a soft puff and a thump
        {
            Note(b, 0, 0.2, 1400, 500, Wave.Noise, 0.35f, 0.003, 14);
            Note(b, 0, 0.1, 200, 120, Wave.Sine, 0.3f, 0.002, 25);
        }),
        ["step"] = () => One(0.09, b => // a soft footfall
        {
            Note(b, 0, 0.08, 120, 80, Wave.Sine, 0.3f, 0.003, 30);
            Note(b, 0, 0.05, 900, 500, Wave.Noise, 0.12f, 0.002, 45);
        }),
        ["sit"] = () => One(0.25, b => // settling onto a cushion
        {
            Note(b, 0, 0.2, 150, 100, Wave.Sine, 0.4f, 0.01, 14);
            Note(b, 0, 0.12, 900, 500, Wave.Noise, 0.12f, 0.01, 20);
        }),
        ["drop"] = () => One(0.3, b =>
        {
            Note(b, 0, 0.25, 210, 170, Wave.Pluck, 0.4f, 0.002, 14);
            Note(b, 0, 0.06, 1500, 800, Wave.Noise, 0.25f, 0.001, 40);
        }),
        ["coins"] = () => Arp(new[] { 84, 88, 91, 96, 100 }, 0.05, 0.18f, 0.5),
        ["gift"] = () => Mix(Arp(new[] { 76, 79, 84 }, 0.08, 0.22f, 0.6),
            One(0.9, b => Note(b, 0.3, 0.5, Hz(96), Hz(96), Wave.Bell, 0.08f, 0.003, 6))),
        ["donate"] = () => Arp(new[] { 72, 79, 84, 88 }, 0.09, 0.2f, 0.7),
        ["wedding"] = () => Mix(Arp(new[] { 79, 84, 88, 91, 88, 84, 91, 96 }, 0.13, 0.2f, 1.2)),
        ["ending"] = () => Mix(Arp(new[] { 60, 67, 72, 76, 79, 84 }, 0.16, 0.22f, 1.6),
            One(3.0, b =>
            {
                foreach (var m in new[] { 48, 55, 64 }) Note(b, 0, 2.8, Hz(m), Hz(m), Wave.Triangle, 0.09f, 0.4, 1);
            })),
    };

    /// Filtered noise exactly `secs` long that loops without a seam: an extra half second is crossfaded over the start.
    static float[] Hiss(double secs, double cutoff, float amp)
    {
        var len = (int)(secs * Rate);
        var n = Rate / 2;
        var b = new float[len + n];
        Note(b, 0, (double)b.Length / Rate, cutoff, cutoff, Wave.Noise, amp, 0.005);
        var o = new float[len];
        Array.Copy(b, o, len);
        for (var i = 0; i < n; i++) // equal power, so the noise doesn't dip at the seam
        {
            var k = (float)i / n;
            o[i] = o[i] * MathF.Sqrt(k) + b[len + i] * MathF.Sqrt(1 - k);
        }

        return o;
    }

    /// Scales a loop so its loudest sample is `to`; the volume of each bed is then set where it plays (Sky).
    static float[] Peak(float[] b, float to = 0.8f)
    {
        var peak = 0f;
        foreach (var v in b) peak = Math.Max(peak, Math.Abs(v));
        if (peak > 0)
            for (var i = 0; i < b.Length; i++)
                b[i] *= to / peak;
        return b;
    }

    /// Background loops (Bed, LoopAt). Events stay inside the loop so only the noise beds need a crossfade.
    static readonly Dictionary<string, Func<float[]>> Loops = new()
    {
        ["rain"] = () => Peak(Mix(Hiss(6, 4000, 0.35f), Hiss(6, 700, 1f), One(6, b =>
        {
            var r = new Random(1);
            for (var t = 0.0; t < 5.9; t += r.NextDouble() * 0.06) // single drops on leaves and stone
                Note(b, t, 0.02, 3000 + r.NextDouble() * 3000, 2500, Wave.Noise, 0.1f + (float)r.NextDouble() * 0.2f, 0.001, 80);
        }))),
        ["roof"] = () => Peak(Mix(Hiss(6, 450, 1f), One(6, b =>
        {
            var r = new Random(2);
            for (var t = 0.0; t < 5.8; t += 0.04 + r.NextDouble() * 0.2) // dull taps on the roof, now and then a drip
            {
                Note(b, t, 0.03, 1400, 900, Wave.Noise, 0.12f + (float)r.NextDouble() * 0.12f, 0.001, 60);
                if (r.NextDouble() < 0.08) Note(b, t, 0.15, 900 + r.NextDouble() * 400, 500, Wave.Sine, 0.08f, 0.002, 25);
            }
        }))),
        ["wind"] = () =>
        {
            var b = Hiss(10, 350, 1f);
            for (var i = 0; i < b.Length; i++) // gusts: whole cycles over the loop, so the seam stays smooth
            {
                var k = 2 * Math.PI * i / b.Length;
                b[i] *= (float)(0.55 + 0.3 * Math.Sin(2 * k) + 0.15 * Math.Sin(5 * k + 1));
            }

            return Peak(b);
        },
        ["birds"] = () => Peak(One(12, b =>
        {
            var r = new Random(5);
            for (var t = 0.3; t < 10.5; t += 0.6 + r.NextDouble() * 2.2)
            {
                var f = 2200 + r.NextDouble() * 1800;
                var notes = 1 + r.Next(4);
                var amp = 0.3f + (float)r.NextDouble() * 0.7f;
                for (var k = 0; k < notes; k++, t += 0.11)
                    Note(b, t, 0.08, f, f * (1.15 + r.NextDouble() * 0.2), Wave.Sine, amp, 0.01, 8);
            }
        })),
        ["crickets"] = () => Peak(One(8, b =>
        {
            foreach (var (f, gap, seed) in new[] { (4400.0, 0.9, 1), (4750.0, 1.3, 2) })
            {
                var r = new Random(seed);
                for (var t = r.NextDouble() * 0.5; t < 7.8; t += gap + r.NextDouble() * 0.3)
                    for (var k = 0; k < 3; k++)
                        Note(b, t + k * 0.035, 0.02, f, f, Wave.Sine, 0.5f, 0.003);
            }
        })),
        ["waves"] = () =>
        {
            var b = Mix(Hiss(8, 600, 1f), Hiss(8, 2200, 0.35f));
            for (var i = 0; i < b.Length; i++) // two waves per loop: a slow swell, a hiss as it breaks, then it draws back
            {
                var k = (2.0 * i / b.Length) % 1;
                b[i] *= (float)(0.25 + 0.75 * Math.Pow(Math.Sin(Math.PI * k), 3));
            }

            return Peak(Mix(b, One(8, n =>
            {
                foreach (var t in new[] { 1.7, 6.1 }) // a gull far off
                    for (var c = 0; c < 2; c++)
                        Note(n, t + c * 0.32, 0.22, 1500, 1150, Wave.Sine, 0.08f, 0.02, 6);
            })));
        },
        ["fountain"] = () => Peak(Mix(Hiss(5, 2500, 0.5f), Hiss(5, 900, 1f), One(5, b =>
        {
            var r = new Random(7);
            for (var t = 0.0; t < 4.9; t += 0.03 + r.NextDouble() * 0.1) // burbles
                Note(b, t, 0.06, 500 + r.NextDouble() * 700, 900 + r.NextDouble() * 900, Wave.Sine, 0.08f, 0.005, 30);
        }))),
        ["fire"] = () => Peak(Mix(Hiss(6, 250, 1.5f), One(6, b =>
        {
            var r = new Random(9);
            for (var t = 0.0; t < 5.9; t += -Math.Log(1 - r.NextDouble()) * 0.12) // crackles at random, like real ones
            {
                Note(b, t, 0.015 + r.NextDouble() * 0.03, 2500 + r.NextDouble() * 4000, 2500, Wave.Noise,
                    0.2f + (float)r.NextDouble() * 0.6f, 0.0005, 60 + r.NextDouble() * 100);
                if (r.NextDouble() < 0.05) Note(b, t, 0.08, 180, 90, Wave.Sine, 0.3f, 0.002, 30); // a log pops
            }
        }))),
    };

    /// A looping song: tempo, key (MIDI root), a chord loop in scale degrees, the lead instrument, mood.
    record SongSpec(int Seed, double Bpm, int Root, bool Minor, int[] Chords, Wave Lead, float Density, double Echo);

    /// Every built-in song. Unknown names play "town". Add one here, or drop assets/audio/music/<name>.ogg.
    static readonly Dictionary<string, SongSpec> Songs = new()
    {
        ["menu"] = new(11, 76, 65, false, new[] { 0, 5, 3, 4 }, Wave.Bell, 0.45f, 0.35), // F major, music box
        ["town"] = new(23, 92, 60, false, new[] { 0, 5, 3, 4 }, Wave.Pluck, 0.6f, 0.25), // C major, marimba
        ["home"] = new(31, 70, 58, false, new[] { 0, 3, 5, 4 }, Wave.Bell, 0.4f, 0.4), // Bb major, lullaby
        ["meadow"] = new(47, 104, 67, false, new[] { 0, 3, 0, 4 }, Wave.Sine, 0.65f, 0.25), // G major, flute
        ["forest"] = new(53, 84, 62, true, new[] { 0, 5, 3, 6 }, Wave.Pluck, 0.5f, 0.35), // D minor, harp
        ["cave"] = new(61, 66, 64, true, new[] { 0, 5, 0, 6 }, Wave.Bell, 0.3f, 0.5), // E minor, sparse drips
        ["arena"] = new(79, 126, 62, false, new[] { 0, 4, 5, 3 }, Wave.Pluck, 0.75f, 0.2), // D major, bouncy
        ["farm"] = new(89, 96, 67, false, new[] { 0, 3, 4, 0 }, Wave.Pluck, 0.55f, 0.3), // G major, sunny banjo-ish
        ["mine"] = new(67, 72, 57, true, new[] { 0, 6, 5, 4 }, Wave.Pluck, 0.35f, 0.45), // A minor, low and echoing, pick taps
        ["snow"] = new(71, 112, 72, false, new[] { 0, 3, 4, 5 }, Wave.Bell, 0.7f, 0.3), // C major, sleigh-bell brisk
        ["beach"] = new(103, 88, 63, false, new[] { 0, 4, 3, 4 }, Wave.Pluck, 0.5f, 0.35), // Eb major, lazy ukulele
        ["valley"] = new(113, 68, 66, false, new[] { 0, 5, 3, 4 }, Wave.Bell, 0.4f, 0.5), // F# major, slow starlit bells
        ["festival"] = new(97, 116, 69, false, new[] { 0, 4, 5, 4 }, Wave.Bell, 0.8f, 0.2), // A major, fairground bells
        ["wedding"] = new(131, 72, 65, false, new[] { 0, 3, 4, 0 }, Wave.Bell, 0.45f, 0.45), // F major, slow chapel bells
    };

    static readonly int[] MajorScale = { 0, 2, 4, 5, 7, 9, 11 }, MinorScale = { 0, 2, 3, 5, 7, 8, 10 };

    /// 16 bars (A A' B A) over a 4-chord loop: soft pad, bass on 1 and 3, a pentatonic-leaning melody,
    /// and an echo whose tail wraps to the start so the loop has no seam.
    static float[] Compose(SongSpec s)
    {
        var rng = new Random(s.Seed);
        var beat = 60 / s.Bpm;
        const int Bars = 16;
        var len = (int)(Bars * 4 * beat * Rate);
        var buf = new float[len + (int)(4 * beat * Rate)];
        var scale = s.Minor ? MinorScale : MajorScale;
        int Deg(int d) => s.Root + 12 * (int)Math.Floor(d / 7.0) + scale[((d % 7) + 7) % 7];

        // a 4-bar phrase of melody degrees (null = rest), on an eighth-note grid
        int?[] Phrase()
        {
            var p = new int?[32];
            var d = 4 + rng.Next(3);
            for (var i = 0; i < 32; i++)
            {
                var strong = i % 4 == 0;
                if (!strong && rng.NextDouble() > s.Density) continue;
                if (i % 8 == 7 && rng.NextDouble() < 0.6) continue; // breathe before the bar line
                d += rng.Next(-2, 3);
                d = Math.Clamp(d, 2, 11);
                if (!s.Minor && (d % 7 == 3 || d % 7 == 6) && !strong)
                    d += 1; // skip the 4th and 7th off the beat: pentatonic feel
                p[i] = d;
            }

            p[31] = null;
            p[28] = 7; // land on the octave
            return p;
        }

        var a = Phrase();
        var b = Phrase();
        var a2 = (int?[])a.Clone();
        for (var i = 16; i < 32; i++) a2[i] = a2[i] is { } x && rng.NextDouble() < 0.4 ? x + rng.Next(-1, 2) : a2[i];
        a2[28] = 4;
        var melody = new[] { a, a2, b, a };

        for (var bar = 0; bar < Bars; bar++)
        {
            var t0 = bar * 4 * beat;
            var chord = s.Chords[bar % s.Chords.Length];
            // pad: the chord's three notes, slow attack, held the whole bar
            foreach (var step in new[] { 0, 2, 4 })
                Note(buf, t0, 4 * beat + 0.05, Hz(Deg(chord + step)), Hz(Deg(chord + step)), Wave.Triangle, 0.045f,
                    0.35, 0.3);
            // bass: root on 1, fifth on 3
            Note(buf, t0, beat * 1.8, Hz(Deg(chord) - 24), Hz(Deg(chord) - 24), Wave.Pluck, 0.22f, 0.01, 2.5);
            Note(buf, t0 + 2 * beat, beat * 1.8, Hz(Deg(chord + 4) - 24), Hz(Deg(chord + 4) - 24), Wave.Pluck, 0.16f, 0.01, 2.5);
            // melody
            var phrase = melody[bar / 4];
            for (var e = 0; e < 8; e++)
            {
                if (phrase[(bar % 4) * 8 + e] is not { } d) continue;
                var at = t0 + e * beat / 2;
                var f = Hz(Deg(d) + 12);
                var dur = s.Lead == Wave.Sine ? beat * 0.9 : beat * 1.6;
                Note(buf, at, dur, f, f, s.Lead, s.Lead == Wave.Sine ? 0.13f : 0.16f, s.Lead == Wave.Sine ? 0.03 : 0.004, s.Lead == Wave.Sine ? 1.5 : 4, s.Lead == Wave.Sine ? 5 : 0);
            }

            // a soft shaker on the off-beats keeps the faster songs moving
            if (s.Bpm >= 90)
                for (var e = 1; e < 8; e += 2)
                    Note(buf, t0 + e * beat / 2, 0.05, 6000, 5000, Wave.Noise, 0.035f, 0.004, 40);
        }

        // echo: 3/4 of a beat, repeats fading by Echo each time
        var delay = (int)(beat * 0.75 * Rate);
        for (var i = delay; i < buf.Length; i++) buf[i] += buf[i - delay] * (float)s.Echo;
        // wrap the tail past the loop end back onto the start
        var loop = new float[len];
        Array.Copy(buf, loop, len);
        for (var i = len; i < buf.Length; i++) loop[i - len] += buf[i];
        return loop;
    }

    /// float -> 16-bit PCM with a gentle limiter.
    static byte[] Pcm(float[] buf)
    {
        var peak = 0f;
        foreach (var v in buf) peak = Math.Max(peak, Math.Abs(v));
        var gain = peak > 0.9f ? 0.9f / peak : 1f;
        var data = new byte[buf.Length * 2];
        for (var i = 0; i < buf.Length; i++)
        {
            var v = (short)Math.Clamp(buf[i] * gain * 32767, -32768, 32767);
            data[2 * i] = (byte)v;
            data[2 * i + 1] = (byte)(v >> 8);
        }

        return data;
    }

    /// For tests (--check-sounds [dir]): renders every built-in sound, prints its length and loudness, and saves
    /// it as dir/<kind>_<name>.wav to listen to. Problems: a silent sound, a click where a sound starts or ends
    /// (or where a loop wraps), an instrument or a level song with no sound.
    public static List<string> Check(string dir)
    {
        var errors = new List<string>();
        var rms = new List<(string Name, double Db)>();
        void One(string kind, string name, float[] buf, bool loop)
        {
            var peak = 0f;
            foreach (var v in buf) peak = Math.Max(peak, Math.Abs(v));
            if (peak == 0)
            {
                errors.Add($"{kind} {name}: silent");
                return;
            }
            var gain = peak > 0.9f ? 0.9f / peak : 1f; // as Pcm plays it
            var sum = 0.0;
            foreach (var v in buf) sum += v * gain * (v * gain);
            var db = 10 * Math.Log10(sum / buf.Length + 1e-12);
            if (kind == "sfx") rms.Add((name, db));
            GD.Print($"sound {kind,-5} {name,-10} {buf.Length / (double)Rate,5:0.00}s  rms {db,6:0.0} dB  peak {peak * gain:0.00}");
            float At(int i) => Math.Abs(buf[i] * gain);
            var step = 0.0; // the usual jump between neighbouring samples: noise jumps a lot, a seam must not stand out from it
            for (var i = 1; i < buf.Length; i++) step += Math.Abs(buf[i] - buf[i - 1]);
            if (loop && Math.Abs(buf[0] - buf[^1]) > Math.Max(6 * step / buf.Length, 0.02)) errors.Add($"{kind} {name}: the loop clicks where it wraps");
            if (!loop && At(0) > 0.05f) errors.Add($"{kind} {name}: starts with a click");
            if (!loop && At(buf.Length - 1) > 0.02f) errors.Add($"{kind} {name}: cut off at the end (a click)");
            if (dir != "") Wav(buf, loop).SaveToWav($"{dir}/{kind}_{name}.wav");
        }

        foreach (var (name, make) in Sfx) One("sfx", name, make(), false);
        foreach (var (name, make) in Loops) One("loop", name, make(), true);
        foreach (var (name, spec) in Songs) One("song", name, Compose(spec), true);
        if (rms.Count > 0)
        {
            var median = rms.OrderBy(r => r.Db).ElementAt(rms.Count / 2).Db;
            foreach (var (name, db) in rms.Where(r => Math.Abs(r.Db - median) > 12))
                GD.Print($"sound note: sfx {name} is {db - median:+0;-0} dB from the median sfx ({median:0.0} dB)");
        }

        foreach (var item in Band.Instruments.Where(i => !Sfx.ContainsKey(i))) errors.Add($"instrument {item}: no sound");
        foreach (var (path, _, _, _) in WorldMap.Places)
        {
            var level = GD.Load<PackedScene>(path).Instantiate();
            var song = SongFor(level as Level, path);
            level.Free();
            if (!Songs.ContainsKey(song) && !ResourceLoader.Exists($"res://assets/audio/music/{song}.ogg"))
                errors.Add($"{path}: song '{song}' doesn't exist, so it plays town");
        }
        return errors;
    }

    static AudioStreamWav Wav(float[] buf, bool loop)
    {
        var s = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Data = Pcm(buf) };
        if (loop)
        {
            s.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            s.LoopEnd = buf.Length;
        }

        return s;
    }
}
