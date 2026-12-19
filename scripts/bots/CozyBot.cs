using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Bytebloom;

/// Debug bot for the cozy-mix loop (`--cozy-bot`, used by tests/cozy_test.sh): mail, the shop's tools, a bug and a
/// dig spot, the request board, farm animals over a night, the mine (ore and the ladder), the anvil, a skill level,
/// a festival, the traveling merchant and a shooting star. The host gives itself what it needs; a client bot
/// reports what reached it.
public partial class CozyBot : Node
{
    public Game G = null!;
    Player? Me => G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());
    long Id => Multiplayer.GetUniqueId();

    public override async void _Ready()
    {
        await Wait(2);
        if (!Multiplayer.IsServer())
        {
            // everyone has to be in bed for the night to end: walk to the farm on our own and go to bed whenever the host does
            var slept = -1;
            var end = Time.GetTicksMsec() / 1000.0 + 36;
            while (Time.GetTicksMsec() / 1000.0 < end)
            {
                await Wait(0.3);
                if (!Beds.Bedtime(G.Sky.Time) || slept == G.Sky.DayCount || !G.Sky.InBed.Contains(1)) continue;
                if (G.World.Current != "res://scenes/levels/Farm.tscn")
                {
                    G.RequestTravel("res://scenes/levels/Farm.tscn");
                    await Wait(1);
                    continue;
                }

                slept = G.Sky.DayCount;
                await GoTo("bed");
                G.Sky.RequestSleep();
            }

            GD.Print($"bot client: animals {G.Story.Vars.GetValueOrDefault("animals_chicken")}, deepest {G.Story.Vars.GetValueOrDefault("mine_deepest")}, " +
                     $"quests open {Quests.All.Count(q => G.Story.Vars.GetValueOrDefault("q_" + q.Id) > 0)}, mail {G.Mail.Unread}, " +
                     $"projects built {Projects.All.Count(p => G.Projects.Built(p.Id))}, juniper here {G.Story.Here("juniper")}");
            return;
        }

        G.Loot.AddItem(1, "coin", 6000);

        // mail: the welcome letter, with seeds
        await GoTo("mailbox");
        GD.Print($"bot: mail {G.Mail.Unread}");
        G.Mail.DebugTakeAll();
        await Wait(0.5);
        GD.Print($"bot: mail after taking {G.Mail.Unread}");

        // the shop always has a net and a shovel
        await GoTo("shop");
        G.Shop.RequestBuy("net");
        G.Shop.RequestBuy("shovel");
        await Wait(0.5);

        // catch a bug (they can get away, so try a few times) and dig a sparkly spot
        for (var i = 0; i < 6 && !Finds.Bugs.Any(b => G.Loot.Count(Id, b.Item) > 0) &&
                        G.Finds.Here.FirstOrDefault(f => f.Kind == "bug") is { } bug; i++)
        {
            Teleport(bug.Pos);
            await Wait(0.3);
            G.Finds.Request(bug);
            await Wait(0.4);
        }

        if (G.Finds.Here.FirstOrDefault(f => f.Kind == "dig") is { } dig)
        {
            Teleport(dig.Pos);
            await Wait(0.3);
            G.Finds.Request(dig);
            await Wait(0.4);
        }

        // the request board: bring what the first request asks for
        var req = Requests.Today(G.Sky.DayCount, G.Story.Vars)[0];
        G.Loot.AddItem(1, req.Item, req.N);
        await GoTo("request_board");
        G.Requests.DebugDeliver(0);
        await Wait(0.5);

        // a town project: fill the flower garden in two trips, so a half-done one carries over
        var garden = G.GetTree().GetNodesInGroup("project_site").OfType<ProjectSite>().First(s => s.Project == "garden");
        Teleport(garden.GlobalPosition + new Vector3(0, 0, 2.2f));
        await Wait(0.4);
        G.Loot.AddItem(1, "flower", 5);
        G.Projects.DebugGive("garden");
        await Wait(0.5);
        G.Loot.AddItem(1, "flower", 10);
        G.Loot.AddItem(1, "wood", 10);
        G.Projects.DebugGive("garden");
        await Wait(0.5);
        G.Projects.DebugGive("statue"); // locked: nothing happens
        await Wait(0.3);
        GD.Print($"bot: garden built {G.Projects.Built("garden")}, flowers left {G.Loot.Count(Id, "flower")}");

        // the anvil: a copper pickaxe from ore
        G.Loot.AddItem(1, "copper_ore", 5);
        var anvil = G.GetTree().GetNodesInGroup("station").OfType<CraftStation>().First(s => s.Kind == "anvil");
        Teleport(anvil.GlobalPosition + new Vector3(0, 0, 1.4f));
        await Wait(0.3);
        G.Loot.RequestCraft("pick_copper");
        await Wait(0.5);
        GD.Print($"bot: pickaxe tier {Tools.Pick(G.Loot, Id)}");

        // a skill level from fishing
        G.Pets.Count(1, "fish", 10);
        await Wait(0.3);

        // farm animals: buy a chicken, pet it, sleep, collect its egg
        G.RequestTravel("res://scenes/levels/Farm.tscn");
        await Wait(2);
        await GoTo("animal_pen_gate");
        G.Animals.DebugBuy("chicken");
        await Wait(0.8);
        var pen = G.GetTree().GetNodesInGroup("animal_pen").OfType<Node3D>().First();
        for (var i = 0; i < 20 && G.Animals.Near(Me!.GlobalPosition) is null; i++)
        {
            var chicken = pen.GetChildren().OfType<Node3D>().LastOrDefault(); // the newest child is the chicken
            if (chicken != null) Teleport(chicken.GlobalPosition);
            await Wait(0.1);
        }

        if (G.Animals.Near(Me!.GlobalPosition) is { } a) G.Animals.RequestPet(a);
        await Wait(0.5);

        // the farm's own pet: adopt a dog at the gate, step away from the pen, wait for it to trot over, pet it
        await GoTo("animal_pen_gate");
        G.Animals.DebugAdopt("dog");
        await Wait(0.5);
        Teleport(pen.GlobalPosition + new Vector3(AnimalPen.W / 2 + 5, 0, 3));
        for (var i = 0; i < 40 && G.Animals.Near(Me!.GlobalPosition) is not { Kind: "dog" }; i++) await Wait(0.1);
        if (G.Animals.Near(Me!.GlobalPosition) is { Kind: "dog" } dog) G.Animals.RequestPet(dog);
        await Wait(0.5);

        // overnight machines and a sprinkler: strawberries in a jar; a turnip with a sprinkler next to it
        G.Loot.AddItem(1, "strawberry", 3);
        var jar = G.GetTree().GetNodesInGroup("maker").OfType<Maker>().First(m => m.Kind == "jar");
        Teleport(jar.GlobalPosition + new Vector3(0, 0, 1.0f));
        await Wait(0.4);
        G.Makers.Request(jar);
        await Wait(0.4);
        G.Makers.Request(jar); // still working: nothing happens
        await Wait(0.3);
        G.Loot.AddItem(1, "wool", 2);
        var loom = G.GetTree().GetNodesInGroup("maker").OfType<Maker>().First(m => m.Kind == "loom");
        Teleport(loom.GlobalPosition + new Vector3(0, 0, -1.0f)); // the far side: Jar1 is just as close from the front
        await Wait(0.4);
        G.Makers.Request(loom);
        await Wait(0.3);
        var field = G.GetTree().GetNodesInGroup("farm_plot").OfType<FarmPlot>().First();
        G.Loot.AddItem(1, "turnip_seeds", 1);
        G.Loot.AddItem(1, "sprinkler", 1);
        Teleport(field.ToGlobal(field.TileCenter(0)));
        await Wait(0.4);
        if (G.Farm.TileNear(Me!.GlobalPosition) is { } tile) G.Farm.Request(tile.Key);
        await Wait(0.3);
        Teleport(field.ToGlobal(field.TileCenter(1)));
        await Wait(0.4);
        G.Farm.PlaceSprinkler(1);
        await Wait(0.3);
        await Sleep();
        Teleport(jar.GlobalPosition + new Vector3(0, 0, 1.0f));
        await Wait(0.4);
        G.Makers.Request(jar);
        await Wait(0.4);
        GD.Print($"bot: preserves {G.Loot.Count(Id, "jar_strawberry")}");
        Teleport(loom.GlobalPosition + new Vector3(0, 0, -1.0f)); // the far side: Jar1 is just as close from the front
        await Wait(0.4);
        G.Makers.Request(loom);
        await Wait(0.4);
        GD.Print($"bot: cloth {G.Loot.Count(Id, "cloth")}");
        var bell = new Dictionary<string, int>(G.Story.Vars) { ["project_belltower"] = 1 };
        GD.Print($"bot: requests {Requests.Today(G.Sky.DayCount, G.Story.Vars).Count}, with bell tower {Requests.Today(G.Sky.DayCount, bell).Count}");
        await GoTo("animal_pen_gate");
        G.Animals.DebugCollect();
        await Wait(0.5);
        GD.Print($"bot: eggs {G.Loot.Count(Id, "egg") + G.Loot.Count(Id, "golden_egg")}");
        GD.Print($"bot: residents {string.Join(",", G.Story.Residents.Select(n => n.Id))}"); // the garden brought Juniper overnight

        // the mine: break an ore rock, take the ladder down
        G.RequestTravel(Mine.Path);
        await Wait(2);
        var ore = G.GetTree().GetNodesInGroup("ore").OfType<Node3D>().FirstOrDefault(o => (int)o.GetMeta("tier") == 0);
        if (ore != null)
        {
            Teleport(ore.GlobalPosition + new Vector3(0, 0, 1.2f));
            await Wait(0.3);
            if (G.Mine.OreNear(Me!.GlobalPosition) is { } near) G.Mine.RequestMine(near);
            await Wait(0.5);
        }

        await GoTo("ladder");
        G.Mine.RequestDescend();
        await Wait(3.5); // travel has a short cooldown
        GD.Print($"bot: mine floor {G.Mine.Floor}, deepest {G.Story.Vars.GetValueOrDefault("mine_deepest")}");

        // a festival: jump to the spring egg hunt in town and trade three eggs for the prize
        G.Sky.DayCount = Festivals.Day - 1; // spring, day 8
        G.Sky.Push();
        G.RequestTravel("res://scenes/levels/Town.tscn");
        await Wait(2.5);
        GD.Print($"bot: festival eggs hidden {G.Finds.Here.Count(f => f.Kind == "egg")}");
        G.Loot.AddItem(1, "painted_egg", 3);
        await GoTo("festival");
        G.Festivals.DebugAct("");
        await Wait(0.5);

        // the traveling merchant (made to visit today)
        G.Story.Set("merchant_day", G.Sky.DayCount);
        await Wait(1.5);
        await GoTo("merchant");
        G.Events.DebugBuy(Events.Stock(G.Sky.DayCount)[0].Item);
        await Wait(0.5);

        // a shooting star
        G.Sky.Time = 0.9;
        G.Sky.Push();
        G.Events.DebugStar();
        await Wait(0.3);
        G.Events.Wish();
        await Wait(0.5);
        GD.Print($"bot: star fragments {G.Loot.Count(Id, "star_fragment")}");
        GD.Print($"bot: quests {string.Join(",", Quests.All.Select(q => $"{q.Id}:{G.Story.Vars.GetValueOrDefault("q_" + q.Id)}/{G.Story.Vars.GetValueOrDefault("qp_" + q.Id)}"))}");
        // the first-day guide: letter taken and turnip planted already, so saying hi skips ahead to gathering
        G.Story.DebugTalk(Guide.Npc, System.Array.Empty<int>());
        await Wait(1);
        GD.Print($"bot: guide step {Guide.Step(G.Pets.MyStats)}");
        GD.Print("bot: cozy done");
    }

    async Task Sleep()
    {
        G.Sky.Time = 0.8;
        G.Sky.Push();
        await GoTo("bed");
        var day = G.Sky.DayCount;
        G.Sky.RequestSleep();
        for (var i = 0; i < 30 && G.Sky.DayCount == day; i++) await Wait(0.3); // everyone has to be in bed
        await Wait(0.5);
    }

    async Task GoTo(string group)
    {
        var target = G.GetTree().GetNodesInGroup(group).OfType<Node3D>().First(n => n.IsInsideTree() && G.World.At(n.GlobalPosition) == G.World.Current);
        Teleport(target.GlobalPosition + target.GlobalBasis.Z * 1.3f);
        await Wait(0.4);
    }

    void Teleport(Vector3 at) => G.Teleport(at with { Y = 0 });
    Task Wait(double s) => ToSignal(GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout).ToTask();
}
