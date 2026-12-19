using System.Linq;
using Godot;

namespace Bytebloom;

/// Where a story NPC stands. NpcId must match an "id" in data/story/slice.json; the look and name come from there.
/// A newcomer (movesIn) only stands here once they have moved to town. In town, villagers with a schedule live it
/// (see Routine): they leave their house, walk the roads to places, visit friends and go home, by weekday, season
/// and weather. It follows the clock, so every player sees the same thing without sending anything.
[Tool, GlobalClass]
public partial class NpcSpot : PopUpProp
{
    [Export]
    public string NpcId
    {
        get => _id;
        set
        {
            _id = value;
            Rebuild();
        }
    }

    string _id = "";
    Chibi? _chibi;

    /// A happy bounce (a loved gift).
    public void Hop() => _chibi?.Hop();

    /// At home in their room (still visible there, but not out in the village).
    public bool Indoors { get; private set; }

    /// Off the story's NPC list right away, so nothing reads a freed spot before the deferred RefreshNpcs.
    public override void _ExitTree()
    {
        if (!Engine.IsEditorHint() && Game(this)?.Story is { } st && st.Npcs.TryGetValue(NpcId, out var s) && s == this)
            st.Npcs.Remove(NpcId);
    }

    /// Placed at once where the routine has them, before the first physics step, so no one stands at their editor
    /// spot for a frame (all bunched up by the spawn, pulling the camera in).
    public override void _Ready()
    {
        base._Ready();
        if (!Engine.IsEditorHint()) _Process(0);
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (Engine.IsEditorHint() || Game(this) is not { } g || g.World.At(GlobalPosition) != Routine.Town || !Shown) return;
        if (g.Wedding.Staged) // everyone is a guest at the wedding (stand-ins there): back on their routine after
        {
            Visible = false;
            return;
        }
        if (Story.Data.Npcs.FirstOrDefault(n => n.Id == NpcId) is not { Schedule: not null } def || Owner is not Node3D level)
            return;
        if (g.Visits.IsInsideTree() && g.Visits.Away(NpcId)) // at someone's house this afternoon (see Visits); at startup the town loads first
        {
            Visible = false;
            return;
        }
        var plan = Routine.Plan(def, g.Sky.DayCount, g.Sky.Weather);
        var (from, to, walked) = Routine.At(plan, g.Sky.Time * 24);
        var key = $"{g.Sky.DayCount}|{g.Sky.Weather}|{from}|{to}";
        if (key != _pathKey)
        {
            _pathKey = key;
            var ground = level.GetNode<TownGround>("Ground");
            _roads ??= new Roads(ground.Edge, ground.Ring);
            _path = _roads.Path(Spot(level, def, from), Spot(level, def, to));
        }

        var (pos, dir, done) = Roads.Along(_path!, walked);
        var inside = done && to == "home";
        var talking = g.Story.TalkingTo == NpcId;
        Indoors = inside && !talking;
        if (inside && !talking) // indoors: in their room (see TownHouse), where you can visit them
        {
            var house = level.GetNode<TownHouse>($"Houses/{def.Home}");
            Position = house.HomeSpot(NpcId);
            Rotation = new Vector3(0, Mathf.Pi, 0); // facing the door
            Visible = true;
            if (_chibi != null) _chibi.Walking = false;
            return;
        }

        var step = (pos - Position) with { Y = 0 };
        if (!Visible || step.Length() > 6) Position = pos; // just stepped out, or the level was just loaded
        else if (!talking) Position += step.LimitLength(Routine.Speed * 2 * (float)delta); // twice as fast catches up after a chat
        Visible = true;
        var walking = !talking && (!done || step.Length() > 0.05f); // a frame's step at walking pace (~0.03) is under the catch-up threshold
        if (_chibi != null) _chibi.Walking = walking;
        if (talking) return;
        // walking: face the way; standing at a place: face its middle, so friends at the same place face each other
        var face = walking || to.StartsWith("home") ? dir : Mark(level, to) - Position;
        if (face.LengthSquared() > 0.001f)
            Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, Mathf.Atan2(-face.X, -face.Z), 0.15f), 0);
    }

    /// The walk from one place to another, in global coordinates (VillageBot checks it doesn't cross anything).
    public System.Collections.Generic.List<Vector3> Leg(NpcDef def, string from, string to)
    {
        var level = (Node3D)Owner;
        var ground = level.GetNode<TownGround>("Ground");
        _roads ??= new Roads(ground.Edge, ground.Ring);
        return _roads.Path(Spot(level, def, from), Spot(level, def, to)).Select(level.ToGlobal).ToList();
    }

    Roads? _roads;
    string _pathKey = "";
    System.Collections.Generic.List<Vector3>? _path;

    /// Level-local point where this villager stands at a place: outside a front door, or around a marker (each
    /// villager on their own side of it, so a crowd forms a little circle).
    Vector3 Spot(Node3D level, NpcDef def, string place)
    {
        if (place.StartsWith("home"))
        {
            var owner = place.Length > 5 ? Story.Data.Npc(place[5..]) : def;
            var house = level.GetNode<Node3D>($"Houses/{owner.Home}");
            return house.Transform * new Vector3(place.Length > 5 ? 0.9f : 0, 0, 2.4f);
        }

        var a = GD.Hash(NpcId) % 360 * Mathf.Pi / 180;
        return Mark(level, place) + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 1.1f;
    }

    static Vector3 Mark(Node3D level, string place) => level.GetNode<Node3D>($"Places/{place}").Position;

    protected override bool ShowNow(Game g) => Story.Data.Npcs.FirstOrDefault(n => n.Id == NpcId) is not { } n || Story.Here(g.Story.Vars, n);
    static StoryFile? _story;

    protected override void Build(Node3D g)
    {
        AddToGroup("npc_spot");
        _story ??= StoryFile.Load();
        var def = _story.Npcs.FirstOrDefault(n => n.Id == NpcId);
        if (def?.MovesIn != null && !Shown) return;
        if (def == null)
        {
            Toon.Add(g, new SphereMesh { Radius = 0.3f, Height = 0.6f }, Colors.Red, Vector3.Up * 0.5f);
            return;
        } // unknown id: red marker

        g.AddChild(_chibi = new Chibi(Look.Unpack(def.Look)));
        g.AddChild(new Label3D
        {
            Text = def.Name, Position = Vector3.Up * 1.75f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 28, OutlineSize = 8,
            PixelSize = 0.01f, Modulate = Toon.Butter, OutlineModulate = Toon.Ink, NoDepthTest = true,
        });
        Solid(g, new CylinderShape3D { Radius = 0.4f, Height = 1.6f }, Vector3.Up * 0.8f);
    }
}