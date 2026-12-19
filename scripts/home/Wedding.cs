using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// The wedding ceremony after a Promise Pendant's yes (see Marriage). The host takes the couple to town and tells
/// everyone; each peer whose screen is in town builds the scene itself at Places/wedding in Town.tscn (a flower arch,
/// an aisle, every villager as a guest, falling petals) and plays the same script on its own clock: the officiant's
/// words, both vows, the kiss with bells and confetti. The couple are held still at the arch meanwhile, and the real
/// villagers in town are hidden while stand-ins take their seats (NpcSpot). The marriage itself is already done and
/// saved; the host only sends the "just married" line (chat, scrapbook, stamps) at the kiss.
public partial class Wedding : CanvasLayer
{
    public const string Marker = "Places/wedding";
    public const double Kiss = 23, Length = 32; // seconds from the start
    const double Over = 29.5; // the fade before everyone gets up

    long _a, _b; // the couple's peers; _b is 0 for a villager spouse (_npc)
    string _npc = "", _aName = "", _bName = "", _officiant = "";
    bool _running;
    double _t;
    List<(double At, Action Do)> _script = new();
    int _next;
    Node3D? _stage;
    Chibi? _priest, _spouse;
    readonly List<Chibi> _guests = new();
    readonly Queue<Action> _waiting = new(); // host: a second wedding while one is on
    readonly RandomNumberGenerator _rng = new();

    ColorRect _white = null!;
    PanelContainer _box = null!;
    Label _line = null!;
    StickerTab _who = null!;
    Game G => GetParent<Game>();

    /// This screen is showing a ceremony (the real villagers in town stay hidden meanwhile).
    public bool Staged => _stage != null && IsInstanceValid(_stage);

    /// Held at the arch: one of the couple, while the ceremony plays here.
    public bool Holds(long peer) => _running && Staged && (peer == _a || peer == _b);

    public override void _Ready()
    {
        Layer = 5;
        _white = new ColorRect
        {
            Color = Toon.Cream, Modulate = Colors.Transparent, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _white.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_white);
        _box = new PanelContainer { Visible = false, Theme = Ui.Cute(9), MouseFilter = Control.MouseFilterEnum.Ignore };
        Ui.Window(_box, Ui.Paper);
        AddChild(_box);
        _who = StickerTab.For(_box, "", Ui.Bubblegum);
        _line = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(260, 0) };
        var col = new VBoxContainer();
        col.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
        col.AddChild(_line);
        _box.AddChild(col);
    }

    /// Host: a and b just married (b = 0 and npcId set for a villager). married is the chat line for the kiss.
    public void Start(long a, long b, string npcId, string married)
    {
        if (_running)
        {
            _waiting.Enqueue(() => Start(a, b, npcId, married));
            return;
        }

        if (!G.Roster.TryGetValue(a, out var ra)) return;
        var bName = b != 0 && G.Roster.TryGetValue(b, out var rb) ? rb.Name : Story.Data.Npc(npcId).Name;
        foreach (var id in new[] { a, b }.Where(id => id != 0)) G.SendTo(id, Routine.Town);
        Rpc(nameof(Begin), a, b, npcId, ra.Name, bName);
        GetTree().CreateTimer(Kiss).Timeout += () => G.Marriage.Cheer(a, b != 0 ? b : a, married);
        GD.Print($"wedding: ceremony for {ra.Name} + {bName}");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Begin(long a, long b, string npcId, string aName, string bName)
    {
        if (Staged) Teardown(); // back to back: this screen's clock may still be on the last one
        (_a, _b, _npc, _aName, _bName) = (a, b, npcId, aName, bName);
        _officiant = npcId == "mira" ? "barnaby" : "mira";
        _running = true;
        _t = 0;
        _next = 0;
        if (G.World.Current != Routine.Town) // come and watch: arriving in town shows it from where it's at (_Process)
            G.Chat.Add(L.T("Wed_Gathering", aName, bName), Ui.Bubblegum.Lightened(0.2f));

        var priest = Story.Data.Npc(_officiant).Name;
        _script = new List<(double, Action)>
        {
            (0, () => Fade(1, 0.7)),
            (0.8, Build),
            (1.0, () => Fade(0, 1.2)),
            (2.6, () => Say(priest, L.T("Wed_Hello"), _priest)),
            (6.6, () => Say(priest, L.T("Wed_Why", aName, bName), _priest)),
            (10.8, () => Say(priest, L.T("Wed_AskA", aName, bName), _priest)),
            (14.6, () => Vow(_a, aName, null)),
            (16.4, () => Say(priest, L.T("Wed_AskB", bName, aName), _priest)),
            (20.2, () => Vow(_b, bName, _spouse)),
            (21.8, () => Say(priest, L.T("Wed_Married"), _priest)),
            (Kiss, KissNow),
            (Kiss + 3, () => _box.Visible = false),
            (Over, () => Fade(1, 0.7)),
            (Over + 0.8, Teardown),
            (Over + 0.9, () => Fade(0, 1)),
            (Length, End),
        };
    }

    public override void _Process(double delta)
    {
        if (!_running) return;
        _t += delta;
        while (_running && _next < _script.Count && _script[_next].At <= _t) _script[_next++].Do();
        if (!Staged && _t > 1 && _t < Over && G.World.Current == Routine.Town) Build(); // came to watch, or back from elsewhere
        // the guests cheer between the kiss and the fade: a hop here and there
        if (Staged && _t > Kiss && _t < Over && _guests.Count > 0 && _rng.Randf() < delta * 6)
            _guests[_rng.RandiRange(0, _guests.Count - 1)].Hop();
    }

    void Fade(float to, double secs)
    {
        if (G.World.Current == Routine.Town)
            CreateTween().TweenProperty(_white, "modulate", to > 0 ? Colors.White : Colors.Transparent, secs);
    }


    /// Everything stands in the marker's space: the arch at its origin, the guests toward +Z.
    static readonly Vector3 SpotA = new(-0.65f, 0, 1.1f), SpotB = new(0.65f, 0, 1.1f);

    void Build()
    {
        if (G.World.Current != Routine.Town || G.World.Level?.GetNodeOrNull<Node3D>(Marker) is not { } marker) return;
        _stage = new Node3D { Name = "WeddingStage" };
        G.World.Level.AddChild(_stage);
        _stage.GlobalTransform = marker.GlobalTransform;
        Arch(_stage);
        _priest = Actor(_officiant, new Vector3(0, 0, -0.5f), new Vector3(0, 0, 2));
        _spouse = _npc != "" ? Actor(_npc, SpotB, SpotA) : null;
        _guests.Clear();
        var k = 0;
        foreach (var n in G.Story.Residents.Where(n => n.Id != _officiant && n.Id != _npc))
        {
            var side = k % 2 == 0 ? -1 : 1;
            var (row, seat) = (k / 2 / 3, k / 2 % 3);
            var at = new Vector3(side * (1.9f + seat * 0.95f), 0, 3.1f + row * 1.3f + seat * 0.2f);
            _guests.Add(Actor(n.Id, at, new Vector3(0, 0, 1.1f))!);
            k++;
        }

        var petals = new CpuParticles3D
        {
            Mesh = new BoxMesh
            {
                Size = new Vector3(0.14f, 0.03f, 0.1f),
                Material = new StandardMaterial3D { AlbedoColor = new Color("#ffc0db"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
            },
            Amount = 90, Lifetime = 5, EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(3.5f, 0.3f, 3.5f),
            Position = new Vector3(0, 5, 2), Gravity = new Vector3(0.3f, -1, 0.2f), Direction = Vector3.Down,
            InitialVelocityMin = 0.2f, InitialVelocityMax = 0.6f, AngularVelocityMin = -180, AngularVelocityMax = 180,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Preprocess = 3,
        };
        _stage.AddChild(petals);
        petals.Emitting = true;

        // the couple: my own player walks to the arch and the camera looks at it from the guests' side
        var me = Multiplayer.GetUniqueId();
        if ((me == _a || me == _b) && G.Players.GetNodeOrNull<Player>(me.ToString()) is { } p)
        {
            p.GetUp();
            var (mine, other) = me == _a ? (SpotA, SpotB) : (SpotB, SpotA);
            p.GlobalPosition = _stage.ToGlobal(mine);
            p.Velocity = Vector3.Zero;
            FaceTo(p, _stage.ToGlobal(other));
            G.Cam.Yaw = _stage.GlobalRotation.Y + 0.5f; // a little from the side: faces, not backs
            G.Cam.GlobalPosition = p.GlobalPosition;
        }

        Audio.Music("wedding");
    }

    static void FaceTo(Player p, Vector3 at)
    {
        var d = at - p.GlobalPosition;
        p.Chibi.Rotation = new Vector3(0, Mathf.Atan2(-d.X, -d.Z), 0);
    }

    /// A flower arch over the officiant, a cream aisle and posies along it.
    static void Arch(Node3D s)
    {
        Color[] flowers = { Toon.Pink, Toon.Cream, Toon.Butter, Toon.Pink, Toon.Lilac };
        foreach (var x in new[] { -1.3f, 1.3f })
        {
            Toon.Add(s, new CylinderMesh { TopRadius = 0.09f, BottomRadius = 0.11f, Height = 2.3f }, Toon.Cream, new Vector3(x, 1.15f, 0));
            for (var i = 0; i < 5; i++) // flowers climbing the posts
                Toon.Add(s, new SphereMesh { Radius = 0.12f, Height = 0.24f }, flowers[i], new Vector3(x + (i % 2 == 0 ? 0.08f : -0.08f), 0.4f + i * 0.42f, 0.05f), false);
        }

        for (var i = 0; i <= 12; i++) // the garland across the top
        {
            var a = Mathf.Pi * i / 12;
            var at = new Vector3(Mathf.Cos(a) * 1.3f, 2.3f + Mathf.Sin(a) * 0.65f, 0);
            Toon.Add(s, new SphereMesh { Radius = i % 3 == 1 ? 0.13f : 0.17f, Height = i % 3 == 1 ? 0.26f : 0.34f },
                i % 3 == 1 ? Toon.Mint : flowers[i % flowers.Length], at, i % 3 != 1);
        }

        Toon.Add(s, new SphereMesh { Radius = 0.22f, Height = 0.4f }, Toon.Pink.Darkened(0.1f), new Vector3(0, 3.0f, 0.05f)); // a heart-pink bloom on top
        Toon.Add(s, new BoxMesh { Size = new Vector3(1.1f, 0.02f, 6.2f) }, Toon.Cream, new Vector3(0, 0.02f, 3.4f), false);
        for (var z = 1.6f; z < 6.6f; z += 1.6f)
        foreach (var x in new[] { -0.75f, 0.75f })
        {
            Toon.Add(s, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.05f, Height = 0.5f }, Toon.Grass.Darkened(0.2f), new Vector3(x, 0.25f, z), false);
            Toon.Add(s, new SphereMesh { Radius = 0.16f, Height = 0.3f }, z < 3 ? Toon.Pink : z < 5 ? Toon.Butter : Toon.Lilac, new Vector3(x, 0.55f, z));
        }
    }

    /// A villager stand-in on the stage, facing a point, with their name over the head.
    Chibi? Actor(string id, Vector3 at, Vector3 face)
    {
        var def = Story.Data.Npc(id);
        var holder = new Node3D { Position = at };
        var d = face - at;
        holder.Rotation = new Vector3(0, Mathf.Atan2(-d.X, -d.Z), 0);
        var chibi = new Chibi(Look.Unpack(def.Look));
        holder.AddChild(chibi);
        holder.AddChild(new Label3D
        {
            Text = def.Name, Position = Vector3.Up * 1.75f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 28, OutlineSize = 8,
            PixelSize = 0.01f, Modulate = Toon.Butter, OutlineModulate = Toon.Ink, NoDepthTest = true,
        });
        _stage!.AddChild(holder);
        return chibi;
    }

    /// The caption box at the bottom: who speaks and what, and a little bounce on the speaker.
    void Say(string who, string text, Chibi? speaker)
    {
        if (!Staged) return;
        _who.Text = who;
        _line.Text = text;
        _box.Visible = true;
        _box.ResetSize();
        Ui.Place(_box, Control.LayoutPreset.CenterBottom, 12); // low and small: the guests stand below the couple
        speaker?.Bump();
    }

    /// "I do!": in the caption, over the head, with a hop.
    void Vow(long peer, string name, Chibi? npc)
    {
        if (!Staged) return;
        Say(name, L.T("Wed_IDo"), npc);
        if (G.Players.GetNodeOrNull<Player>(peer.ToString()) is { } p && peer != 0)
        {
            p.Say(L.T("Wed_IDo"));
            p.Chibi.Hop();
        }
        else if (npc?.GetParent() is Node3D holder) Bubble(holder, L.T("Wed_IDo"));
    }

    static void Bubble(Node3D holder, string text)
    {
        var b = new Label3D
        {
            Font = Ui.Display, Text = text, Position = Vector3.Up * 2.2f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 18,
            OutlineSize = 6, PixelSize = 0.01f, Modulate = Colors.White, OutlineModulate = Toon.Ink, NoDepthTest = true,
        };
        holder.AddChild(b);
        holder.GetTree().CreateTimer(3.5).Timeout += () =>
        {
            if (IsInstanceValid(b)) b.QueueFree();
        };
    }

    void KissNow()
    {
        if (!Staged) return;
        // the couple step together: my own player here, a villager spouse's stand-in; friends follow by pose
        var me = Multiplayer.GetUniqueId();
        if ((me == _a || me == _b) && G.Players.GetNodeOrNull<Player>(me.ToString()) is { } p)
            p.GlobalPosition = _stage!.ToGlobal((me == _a ? SpotA : SpotB) * new Vector3(0.55f, 1, 1));
        if (_spouse?.GetParent() is Node3D holder) holder.Position = SpotB * new Vector3(0.55f, 1, 1);
        var middle = _stage!.ToGlobal(new Vector3(0, 1.3f, 1.1f));
        for (var i = 0; i < 4; i++) Fx.Stars(_stage, _stage.ToLocal(middle) + new Vector3(0, i * 0.15f, 0), i % 2 == 0 ? Toon.Pink : Toon.Butter);
        Audio.Play("wedding");
        foreach (var g in _guests) g.Posed = 1; // arms up
        _priest?.Hop();
        Color[] colors = { new("#ff6fa8"), new("#ffcf3f"), new("#62bfff"), new("#6fdc8f"), new("#a98bff") }; // pastels wash out to white
        for (var i = 0; i < 5; i++)
        {
            var at = new Vector3((i - 2) * 1.4f, 4.5f + i % 2, 2 + i % 3);
            var c = colors[i];
            GetTree().CreateTimer(0.5 + i * 0.45).Timeout += () =>
            {
                if (!Staged) return;
                Fx.Firework(_stage!, at, c);
                Audio.Play("firework", -6);
            };
        }
    }

    void Teardown()
    {
        if (Staged) _stage!.QueueFree();
        _stage = null;
        _priest = _spouse = null;
        _guests.Clear();
        _box.Visible = false;
        Audio.MusicFor(G.World.Level, G.World.Current);
    }

    void End()
    {
        Teardown();
        _running = false;
        GD.Print("wedding: done");
        if (Multiplayer.IsServer() && _waiting.TryDequeue(out var next)) next();
    }
}
