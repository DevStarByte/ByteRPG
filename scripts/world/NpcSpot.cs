using System.Linq;
using Godot;

namespace ByteRPG;

/// Where a story NPC stands. NpcId must match an "id" in data/story/slice.json; the look and name come from there.
/// A newcomer (movesIn) only stands here once they have moved to town. In town, villagers keep a little day of their
/// own (see Target): home in the morning, out to the plaza, a chat with a neighbour after lunch, home in the evening.
/// It follows the clock, so every player sees the same thing without sending anything.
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
    Transform3D? _home;
    const float Plaza = 6.2f, Speed = 1.6f;
    const string Town = "res://levels/Town.tscn";

    /// Off the story's NPC list right away, so nothing reads a freed spot before the deferred RefreshNpcs.
    public override void _ExitTree()
    {
        if (!Engine.IsEditorHint() && Game(this)?.Story is { } st && st.Npcs.TryGetValue(NpcId, out var s) && s == this)
            st.Npcs.Remove(NpcId);
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (Engine.IsEditorHint() || Game(this) is not { } g || g.World.At(GlobalPosition) != Town || !Shown) return;
        _home ??= Transform;
        var target = Target(g, _home.Value.Origin);
        var to = (target - Position) with { Y = 0 };
        var walk = to.Length() > 0.05f && g.Story.TalkingTo != NpcId;
        if (_chibi != null) _chibi.Walking = walk;
        if (walk)
        {
            Position += to.Normalized() * Mathf.Min(to.Length(), Speed * (float)delta);
            Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, Mathf.Atan2(-to.X, -to.Z), 0.2f), 0);
        }
        else if (g.Story.TalkingTo != NpcId) // standing still: at home as placed, out in town facing the fountain
        {
            var face = target.DistanceTo(_home.Value.Origin) < 0.1f ? _home.Value.Basis.GetEuler().Y : Mathf.Atan2(target.X, target.Z);
            Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, face, 0.1f), 0);
        }
    }

    /// Where this villager wants to be now. Each has a spot on a ring around the fountain, on the side of their home;
    /// after lunch neighbours on the ring (in pairs) meet halfway between their spots. Rain keeps everyone home.
    Vector3 Target(Game g, Vector3 home)
    {
        var h = g.Sky.Time * 24;
        if (h < 9 || h >= 19 || g.Sky.Raining || Festivals.Today(g.Sky.DayCount)) return home;
        var ring = g.GetTree().GetNodesInGroup("npc_spot").OfType<NpcSpot>()
            .Where(s => s._home != null && s.Shown && Story.Data.Npcs.Any(n => n.Id == s.NpcId))
            .OrderBy(s => Angle(s._home!.Value.Origin)).ToList();
        var k = ring.IndexOf(this);
        var mine = Angle(home);
        if (h < 12 || h >= 16 || k < 0 || ring.Count < 2 || (ring.Count % 2 == 1 && k == ring.Count - 1)) return Point(mine, 0);
        var other = Angle(ring[k ^ 1]._home!.Value.Origin);
        var mid = mine + Mathf.AngleDifference(mine, other) / 2;
        return Point(mid, (k % 2 == 0 ? -1 : 1) * 0.55f);
    }

    static float Angle(Vector3 p) => Mathf.Atan2(p.Z, p.X);

    /// A point on the plaza ring at angle a, nudged sideways along the ring.
    static Vector3 Point(float a, float side) =>
        new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Plaza + new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)) * side;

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