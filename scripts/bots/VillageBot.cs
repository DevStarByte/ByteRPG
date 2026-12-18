using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Bytebloom;

/// Debug bot for village life (`--village-bot`, used by tests/village_test.sh, solo): every walk in every
/// villager's schedule stays clear of houses and props, villagers are indoors before dawn and out by mid-morning
/// where their plan says, heart events play in order, small talk mentions yesterday, and the town rating goes up
/// with its letter, bunting and sign.
public partial class VillageBot : Node
{
    public Game G = null!;
    Player? Me => G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());

    public override async void _Ready()
    {
        await Wait(2.5);
        foreach (var n in Story.Data.Npcs.Where(n => n.MovesIn != null)) G.Story.Vars[$"resident_{n.Id}"] = 1;
        G.Story.PushVars();
        await Wait(1.5); // newcomers show up (their spots check once a second)
        Roads();
        await Routines();
        await Visit();
        await Hearts();
        await Yesterday();
        await Rating();
        GD.Print("bot: village done");
    }

    Task Wait(double s) => ToSignal(GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout).ToTask();

    IEnumerable<(NpcDef Def, NpcSpot Spot)> Villagers() =>
        G.Story.Npcs.Where(n => n.Value is NpcSpot).Select(n => (Story.Data.Npc(n.Key), (NpcSpot)n.Value))
            .Where(v => v.Item1.Schedule != null);

    /// Every leg of every rule, sampled every 0.25 units: nothing solid (houses, stalls, trees) may be in the way.
    void Roads()
    {
        var space = Me!.GetWorld3D().DirectSpaceState;
        var npcBodies = Villagers().SelectMany(v => v.Spot.FindChildren("*", nameof(StaticBody3D), true, false))
            .Select(b => ((StaticBody3D)b).GetRid());
        var q = new PhysicsShapeQueryParameters3D
        {
            Shape = new SphereShape3D { Radius = 0.3f }, CollisionMask = FollowCam.WorldLayer,
            Exclude = new Godot.Collections.Array<Rid>(npcBodies),
        };
        var legs = 0;
        var blocked = new HashSet<string>();
        foreach (var (def, spot) in Villagers())
        foreach (var rule in def.Schedule!)
        {
            var stops = new[] { "home" }.Concat(rule.Plan.Select(e => Routine.Parse(e).Place)).ToList();
            for (var i = 1; i < stops.Count; i++)
            {
                legs++;
                var path = spot.Leg(def, stops[i - 1], stops[i]);
                var total = 0f;
                for (var k = 1; k < path.Count; k++) total += path[k - 1].DistanceTo(path[k]);
                // the first and last step leave or reach a front door, which is part of the house's collider
                for (var d = 0.9f; d < total - 0.9f; d += 0.25f)
                {
                    var (p, _, _) = Bytebloom.Roads.Along(path, d);
                    q.Transform = new Transform3D(Basis.Identity, p + Vector3.Up * 0.6f);
                    foreach (var hit in space.IntersectShape(q, 4))
                    {
                        var what = hit["collider"].As<Node>() is { } n ? PropOf(n) : "?";
                        if (blocked.Add($"{def.Id} {stops[i - 1]}->{stops[i]} {what}"))
                            GD.Print($"bot: blocked {def.Id} {stops[i - 1]} -> {stops[i]} by {what} at {p.Round()}");
                    }
                }
            }
        }

        GD.Print($"bot: legs {legs}, blocked {blocked.Count}");
    }

    /// The prop a collider belongs to (its first ancestor that is a direct child of the level, or of Houses/Trees).
    static string PropOf(Node n)
    {
        while (n.GetParent() is { } p && p is not Level && p.Name != "Houses" && p.Name != "Trees" && p.Name != "Cheer") n = p;
        return n.Name;
    }

    async Task SetClock(int day, double time, int weather = 0)
    {
        G.Sky.DayCount = day;
        G.Sky.Time = time;
        G.Sky.Weather = weather;
        G.Sky.Push();
        await Wait(1.2);
    }

    async Task Routines()
    {
        await SetClock(0, 0.2); // Monday, spring, sunny, 4:48: everyone is still in bed
        GD.Print($"bot: out at 4:48 {Villagers().Count(v => !v.Spot.Indoors)}");
        await SetClock(0, 0.4); // 9:36
        GD.Print($"bot: out at 9:36 {Villagers().Count(v => !v.Spot.Indoors)}, in: {string.Join(",", Villagers().Where(v => v.Spot.Indoors).Select(v => v.Def.Id))}");
        Report("hazel", "pond"); // Monday plan: 6 pond, 11 shop, ...
        Report("quill", "museum");
        Report("bramble", "plaza"); // Mondays off: 10 plaza, but it's 9:36: still home
        await SetClock(1, 0.4, 1); // Tuesday, rain: Hazel fishes, Nimbus and Iris stay in
        Report("hazel", "pond");
        GD.Print($"bot: rain nimbus {(!Spot("nimbus").Indoors ? "out" : "in")}, iris {(!Spot("iris").Indoors ? "out" : "in")}");
        await SetClock(5, 0.4); // Saturday: Marigold sells herbs at the market
        Report("marigold", "market");
        // walking: 6:05 on a Monday, Hazel is on her way to the pond; she moves and isn't hidden
        await SetClock(0, 6.08 / 24);
        var a = Spot("hazel").GlobalPosition;
        await Wait(1);
        GD.Print($"bot: hazel walks {a.DistanceTo(Spot("hazel").GlobalPosition):0.0}, visible {!Spot("hazel").Indoors}");
    }

    /// Stardew-style visits: Bramble's Monday off, walk in by the door (a real F press), find them home among their
    /// furniture, leave by the mat; before dawn the door is locked.
    async Task Visit()
    {
        await SetClock(0, 0.4);
        var house = ((Node3D)Spot("bramble").Owner).GetNode<TownHouse>("Houses/House4");
        var room = house.GetParent().GetParent().GetNode<Node3D>("Room_House4");
        G.Teleport(house.ToGlobal(new Vector3(0, 0, 2.2f)) with { Y = 0 });
        await Press();
        var inside = Me!.GlobalPosition.DistanceTo(room.GlobalPosition) < 4;
        GD.Print($"bot: visit inside {inside}, talk {G.Story.NearestNpc(Me.GlobalPosition)}, pieces {room.GetChildren().Count(c => c.HasMeta("item"))}");
        var stayed = true; // walk into every wall: nobody gets out but by the mat
        foreach (var dir in new[] { "move_forward", "move_back", "move_left", "move_right" })
        {
            Input.ActionPress(dir);
            await Wait(1.5);
            Input.ActionRelease(dir);
            stayed &= Me.GlobalPosition.DistanceTo(room.GlobalPosition) < 5;
        }

        GD.Print($"bot: visit walls hold {stayed}");
        G.Teleport(house.Mat);
        await Press();
        GD.Print($"bot: visit left {Me.GlobalPosition.DistanceTo(house.Outside) < 1}");
        await SetClock(0, 0.2);
        G.Teleport(house.ToGlobal(new Vector3(0, 0, 2.2f)) with { Y = 0 });
        await Press();
        GD.Print($"bot: visit at 4:48 inside {Me.GlobalPosition.DistanceTo(room.GlobalPosition) < 4}");
    }

    async Task Press()
    {
        await Wait(0.4);
        Input.ParseInputEvent(new InputEventAction { Action = "interact", Pressed = true });
        await Wait(0.2);
        Input.ParseInputEvent(new InputEventAction { Action = "interact", Pressed = false });
        await Wait(0.4);
    }

    NpcSpot Spot(string id) => (NpcSpot)G.Story.Npcs[id];

    void Report(string id, string place)
    {
        var level = (Node3D)Spot(id).Owner;
        var mark = level.GetNode<Node3D>($"Places/{place}").GlobalPosition;
        var s = Spot(id);
        GD.Print($"bot: {id} {(!s.Indoors ? "out" : "in")}, {s.GlobalPosition.DistanceTo(mark):0.0} from {place}");
    }

    /// Hazel at 2, 4 and 6 hearts; she's out at the pond at 9:36 on a Monday.
    async Task Hearts()
    {
        await SetClock(0, 0.4);
        G.Story.Vars["met_hazel"] = 1;
        foreach (var h in new[] { 2, 4, 4, 6 }) // the second talk at 4 hearts must not repeat the scene
        {
            G.Story.Vars["hearts_hazel"] = h;
            G.Story.PushVars();
            G.Story.DebugTalk("hazel", new[] { 0, 0 });
            await Wait(2);
            GD.Print($"bot: hearts {h}: h2 {G.Story.Vars.GetValueOrDefault("hazel_h2")}, h4 {G.Story.Vars.GetValueOrDefault("hazel_h4")}, h6 {G.Story.Vars.GetValueOrDefault("hazel_h6")}");
        }
    }

    /// Fish today, sleep through 6:00, walk up to Hazel tomorrow.
    async Task Yesterday()
    {
        G.Villagers.Did("fish");
        await SetClock(2, 0.2499); // Wednesday, just before 6:00; the clock passes 6:00 during the wait: new day
        G.Sky.Time = 0.4;
        G.Sky.Weather = 0;
        G.Sky.Push();
        await Wait(1.5);
        GD.Print($"bot: yesterday_fish {G.Story.Vars.GetValueOrDefault("yesterday_fish")}");
        Me!.GlobalPosition = Spot("hazel").GlobalPosition + new Vector3(0, 0, 1.2f);
        await Wait(1.2);
    }

    async Task Rating()
    {
        var mailBefore = G.Mail.Unread;
        var shown = G.GetTree().Root.FindChildren("*", "", true, false).OfType<TownCheer>().Count(c => c.Up);
        foreach (var p in Projects.All) G.Story.Vars[$"project_{p.Id}"] = 1;
        foreach (var n in Story.Data.Npcs) G.Story.Vars[$"hearts_{n.Id}"] = 4;
        G.Story.Vars["museum_count"] = 999;
        G.Story.PushVars();
        await SetClock(3, 0.2499);
        await Wait(2.5); // new day: rated, letter sent, bunting up within a second
        var cheers = G.GetTree().Root.FindChildren("*", "", true, false).OfType<TownCheer>().ToList();
        GD.Print($"bot: town stars {TownRating.Stars(G.Story.Vars)}, cheer up {shown} -> {cheers.Count(c => c.Up)} of {cheers.Count}, " +
                 $"mail {mailBefore} -> {G.Mail.Unread}");
    }
}
