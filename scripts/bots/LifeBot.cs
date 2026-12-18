using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Bytebloom;

/// Debug bot for the farm-and-village loop (`--life-bot`, used by tests/life_test.sh): buy seeds, plant, water,
/// sleep, harvest, sell, get paid, donate to the collection and give a villager a gift. The host gives itself a
/// starting purse; a client (`--life-bot` on a joining bot) skips the parts that need the host's cheats.
public partial class LifeBot : Node
{
    public Game G = null!;
    Player? Me => G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());
    long Id => Multiplayer.GetUniqueId();

    public override async void _Ready()
    {
        await Wait(1.5);
        if (Multiplayer.IsServer()) G.Loot.AddItem(1, "coin", 500);
        await Wait(0.5);
        if (!Multiplayer.IsServer())
        {
            await ClientPart();
            return;
        }

        // town: buy this season's seeds at the shop
        await GoTo("shop");
        var seeds = Shop.Stock(G.Sky.DayCount).First(s => Crop.FromSeeds(s.Item) != null).Item;
        for (var i = 0; i < 3; i++) G.Shop.RequestBuy(seeds);
        await Wait(0.5);
        GD.Print($"bot: has {G.Loot.Count(Id, seeds)} {seeds}, {G.Loot.Count(Id, "coin")} coins");

        // farm: plant two tiles (F and bag click), water one
        G.RequestTravel("res://scenes/levels/Farm.tscn");
        await Wait(2);
        var tiles = G.GetTree().GetNodesInGroup("farm_plot").OfType<FarmPlot>()
            .SelectMany(p => Enumerable.Range(0, 2).Select(i => p.ToGlobal(p.TileCenter(i)))).Take(2).ToList();
        Teleport(tiles[0]);
        await Wait(0.3);
        if (G.Farm.TileNear(Me!.GlobalPosition) is { } t0)
        {
            G.Farm.Request(t0.Key);
            await Wait(0.3);
            G.Farm.Request(t0.Key);
        }

        Teleport(tiles[1]);
        await Wait(0.3);
        G.Loot.RequestUse(seeds);
        await Wait(0.5);
        GD.Print($"bot: prompt '{G.Farm.Prompt(G.Farm.TileNear(Me!.GlobalPosition)!.Value.Key)}'");

        // evening: sleep in the farm bed until morning
        await Sleep();

        // ripen, harvest, and sell one at the crate
        G.Farm.DebugRipen();
        await Wait(0.3);
        Teleport(tiles[0]);
        await Wait(0.3);
        G.Farm.Request(G.Farm.TileNear(Me!.GlobalPosition)!.Value.Key);
        await Wait(0.5);
        // whichever quality the harvest rolled (normal, silver or gold)
        var crop = Crop.FromSeeds(seeds)!.Kinds.First(k => G.Loot.Count(Id, k) > 0);
        await GoTo("sell_crate");
        G.Shop.RequestSell(crop, 1);
        G.Shop.RequestSell("berry", 0); // refused: nothing happens
        await Wait(0.5);
        await Sleep(); // payout
        GD.Print($"bot: coins after payout {G.Loot.Count(Id, "coin")}");

        // town: donate a fish, gift a villager
        G.Loot.AddItem(1, "fish", 1);
        G.Loot.AddItem(1, "berry", 2);
        G.RequestTravel("res://scenes/levels/Town.tscn");
        await Wait(2);
        await GoTo("museum");
        G.Villagers.RequestDonate("fish");
        await Wait(0.5);
        G.Sky.Time = 0.4; // mid-morning: villagers are out of their houses (see Routine)
        G.Sky.Push();
        await Wait(0.3);
        var mira = G.Story.Npcs["mira"];
        Teleport(mira.GlobalPosition + new Vector3(0, 0, 1.4f));
        await Wait(0.8); // small talk shows up
        G.Loot.RequestUse("berry");
        await Wait(0.3);
        G.Loot.RequestUse("berry"); // second gift the same day: refused
        await Wait(0.5);
        GD.Print($"bot: hearts_mira {Villagers.Hearts(G.Story.Vars, "mira")}");
        // with --easy-pets the harvest befriended the chick (it came along) and the gift the puff: switch to it
        GD.Print($"bot: pets {string.Join(",", G.Pets.MyPets.OrderBy(p => p))}");
        if (G.Pets.MyPets.Count > 1)
        {
            G.Pets.Cycle();
            await Wait(0.5);
        }

        GD.Print("bot: life done");
    }

    /// A joining player goes to bed whenever it's bedtime (everyone has to sleep for the night to end),
    /// then reports what reached it from the host: date, collection, hearts.
    async Task ClientPart()
    {
        var (slept, said, asked) = (-1, "", -10.0);
        while (true) // until --quit-in: the host may be slow, so report whenever something changes
        {
            await Wait(0.3);
            var report = $"bot client: date {Calendar.Date(G.Sky.DayCount)}, collection {G.Villagers.Museum.Count}, hearts_mira {Villagers.Hearts(G.Story.Vars, "mira")}";
            if (report != said) GD.Print(said = report);
            if (!Beds.Bedtime(G.Sky.Time) || slept == G.Sky.DayCount) continue;
            if (G.World.Current != "res://scenes/levels/Farm.tscn") // nobody takes us along: walk to the farm ourselves
            {
                G.RequestTravel("res://scenes/levels/Farm.tscn");
                await Wait(1);
                continue;
            }

            if (G.Sky.InBed.Contains(Multiplayer.GetUniqueId()))
            {
                slept = G.Sky.DayCount; // the host counted us
                continue;
            }

            // ask again if the host refused (it may not have seen us reach the bed yet); asking twice would toggle
            var now = Time.GetTicksMsec() / 1000.0;
            if (now - asked < 1.5) continue;
            asked = now;
            await GoTo("bed");
            G.Sky.RequestSleep();
        }
    }

    async Task Sleep()
    {
        G.Sky.Time = 0.8;
        G.Sky.Push();
        if (G.World.Current != "res://scenes/levels/Farm.tscn")
        {
            G.RequestTravel("res://scenes/levels/Farm.tscn");
            await Wait(2);
        }

        await GoTo("bed");
        var day = G.Sky.DayCount;
        G.Sky.RequestSleep();
        for (var i = 0; i < 30 && G.Sky.DayCount == day; i++) await Wait(0.3); // everyone has to be in bed
        await Wait(0.3);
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

static class SignalAwaiterExt
{
    public static async Task ToTask(this SignalAwaiter a) => await a;
}
