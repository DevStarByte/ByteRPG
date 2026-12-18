using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Bytebloom;

/// Debug bot for decorating outdoors, the catalog, stamps and today's goals (`--yard-bot`, used by
/// tests/farm_test.sh). Solo host; it gives itself what it needs and logs what happened.
public partial class YardBot : Node
{
    public Game G = null!;
    Player Me => G.Players.GetNodeOrNull<Player>("1")!;

    public override async void _Ready()
    {
        await Wait(2);
        await Travel(FarmBuild.Town);
        foreach (var (item, n) in new[] { ("flower_bed", 2), ("park_bench", 1), ("coop", 1), ("hedge", 2), ("lamp", 1), ("garden_lamp", 1), ("birdbath", 1), ("wood_path", 3) })
            G.Loot.AddItem(1, item, n);
        G.Loot.AddItem(1, "coin", 2000);
        GD.Print($"bot: today line {L.Show(Guide.TodayLine(G))}");

        // town: a flower bed on open ground, a coop (farm only), something right in front of the shop (no room)
        var town = World.Origin(FarmBuild.Town);
        var open = town + new Vector3(-20, 0, 20);
        Teleport(open + new Vector3(0, 0, 2));
        await Wait(0.4);
        G.Decorator.DebugPlaceAt("flower_bed", open);
        await Wait(0.3);
        G.Decorator.DebugPlaceAt("coop", open + new Vector3(4, 0, 0));
        await Wait(0.3);
        // a little garden for screenshots: a lamp, a birdbath and a path
        G.Decorator.DebugPlaceAt("garden_lamp", open + new Vector3(-1.5f, 0, 0));
        G.Decorator.DebugPlaceAt("birdbath", open + new Vector3(1.5f, 0, 0));
        for (var i = 0; i < 3; i++) G.Decorator.DebugPlaceAt("wood_path", open + new Vector3(0, 0, 1 + i));
        await Wait(1.5);
        var shop = G.GetTree().GetNodesInGroup("shop").OfType<Node3D>().First(n => n.IsInsideTree() && G.World.At(n.GlobalPosition) == FarmBuild.Town);
        Teleport(shop.GlobalPosition + new Vector3(0, 0, 2));
        await Wait(0.4);
        G.Decorator.DebugPlaceAt("park_bench", shop.GlobalPosition with { Y = 0 });
        await Wait(0.3);

        // the catalog: the lamp was owned once, so it can be ordered again; a crystal lamp never was
        G.Loot.AddItem(1, "lamp", -1);
        G.Shop.RequestOrder("lamp");
        G.Shop.RequestOrder("crystal_lamp");
        await Wait(0.5);
        G.Store.Open("catalog");
        await Wait(1.5);
        G.Store.Close();
        GD.Print($"bot: bag lamp {G.Loot.Count(1, "lamp")}, crystal lamp {G.Loot.Count(1, "crystal_lamp")}, catalog {G.Pets.MyStats.Keys.Count(k => k.StartsWith(Stamps.Owned))}");

        // a stamp: 25 fish
        G.Pets.Count(1, "fish", 25);
        await Wait(0.3);
        GD.Print($"bot: stamps {Stamps.All.Count(s => Stamps.Has(G.Pets.MyStats, s))}");

        // my own plot in Cozy Lane: a hedge by my house is fine, one by a neighbour's plot isn't
        await Travel(FarmBuild.Lane);
        var plots = Houses.Plots(G.GetTree()).OrderBy(p => p.Index).ToList();
        Teleport(plots[0].SignPos);
        await Wait(0.4);
        G.Houses.RequestClaim(plots[0].Index);
        await Wait(0.5);
        var mine = plots[0].ToGlobal(new Vector3(3.2f, 0, 0.5f)); // beside the house
        Teleport(mine + new Vector3(0, 0, 1.5f));
        await Wait(0.3);
        G.Decorator.DebugPlaceAt("hedge", mine);
        await Wait(0.3);
        var theirs = plots[1].ToGlobal(new Vector3(3.2f, 0, 0.5f));
        Teleport(theirs + new Vector3(0, 0, 1.5f));
        await Wait(0.3);
        G.Decorator.DebugPlaceAt("hedge", theirs);
        await Wait(0.5);

        // a storage chest in my room: put 5 wood in, take 2 out, pick it up and get the rest back
        G.Loot.AddItem(1, "chest", 1);
        G.Loot.AddItem(1, "wood", 5);
        G.Houses.Enter(plots[0].Index);
        await Wait(0.5);
        var spot = Houses.RoomOrigin(plots[0].Index) + new Vector3(0, 0, -1);
        Teleport(spot + new Vector3(0, 0, 1));
        await Wait(0.3);
        G.Decorator.DebugPlaceAt("chest", spot);
        await Wait(0.5);
        if (G.Home.NearestPiece(spot) is { } chest && G.Home.IsChest(chest))
        {
            G.Home.OpenChest(chest);
            G.Home.RequestMove(chest, "wood", 5);
            G.Home.RequestMove(chest, "wood", -2);
            G.Home.RequestMove(chest, "wood", -9); // more than is in there: ignored
            await Wait(0.5);
            GD.Print($"bot: chest holds {G.Home.OpenStashText}, bag wood {G.Loot.Count(1, "wood")}, window {G.List.Id}");
            G.Home.RequestPickUp(chest);
            await Wait(0.5);
            GD.Print($"bot: chest picked up, bag wood {G.Loot.Count(1, "wood")} chest {G.Loot.Count(1, "chest")}");
        }
        else GD.Print("bot: no chest placed");

        // a Little Kitchen in my room: pot recipes at once, a book recipe only after its villager's letter;
        // gold strawberries count as strawberries
        G.Loot.AddItem(1, Recipe.Kitchen, 1);
        foreach (var (item, n) in new[] { ("egg", 4), ("milk", 1), ("strawberry_gold", 2) }) G.Loot.AddItem(1, item, n);
        G.Decorator.DebugPlaceAt(Recipe.Kitchen, spot);
        await Wait(0.5);
        GD.Print($"bot: kitchen near {G.Home.KitchenNear(Me.GlobalPosition) != null}");
        G.Loot.RequestCraft("shortcake"); // not in my book yet: refused
        G.Loot.RequestCraft("omelet");
        await Wait(0.4);
        G.Story.Vars["hearts_mira"] = Recipe.BookHearts;
        G.Mail.RecipeLetters(1);
        await Wait(0.3);
        G.Mail.DebugTakeAll();
        await Wait(0.5);
        G.Loot.RequestCraft("shortcake");
        await Wait(0.4);
        GD.Print($"bot: kitchen omelet {G.Loot.Count(1, "omelet")} shortcake {G.Loot.Count(1, "shortcake")} gold strawberries {G.Loot.Count(1, "strawberry_gold")}, " +
                 $"book {Recipe.Book.Count(r => Recipe.Knows(G.Pets.MyStats, r))}");
        // winter: F on open snow rolls a snowman (one at a time), it goes down in town, and spring melts it
        G.Houses.Leave(plots[0].Index);
        await Travel(FarmBuild.Town);
        G.Sky.DayCount = Calendar.DaysPerSeason * 3;
        Teleport(open + new Vector3(0, 0, 6));
        await Wait(0.4);
        G.Home.RequestRollSnow();
        await Wait(0.3);
        G.Home.RequestRollSnow(); // still one in the bag: refused
        await Wait(0.3);
        foreach (var x in new[] { -6f, -3f, 3f, 6f }) // the first open spot beside the little garden
        {
            if (G.Loot.Count(1, Home.Snowman) == 0) break;
            G.Decorator.DebugPlaceAt(Home.Snowman, open + new Vector3(x, 0, 5));
            await Wait(0.3);
        }
        GD.Print($"bot: snowmen placed {G.Home.Positions(Home.Snowman, FarmBuild.Town).Count()} bag {G.Loot.Count(1, Home.Snowman)}");
        G.Sky.DayCount = Calendar.DaysPerSeason * 4; // spring, year 2
        G.Sky.DayStarted?.Invoke(true);
        await Wait(0.4);
        GD.Print($"bot: after spring snowmen {G.Home.Positions(Home.Snowman, FarmBuild.Town).Count()}");

        // summer: the town pond lets you in and you swim
        G.Sky.DayCount = Calendar.DaysPerSeason * 5;
        await Wait(0.3);
        var pond = G.GetTree().GetNodesInGroup("fishing_spot").OfType<Node3D>().First(n => n.IsInsideTree() && G.World.At(n.GlobalPosition) == FarmBuild.Town);
        Teleport(pond.GlobalPosition);
        await Wait(0.6);
        GD.Print($"bot: in the pond swimming {Me.Chibi.Swimming}");
        Teleport(pond.GlobalPosition + new Vector3(0, 0, 4));
        await Wait(0.4);
        GD.Print($"bot: out of the pond swimming {Me.Chibi.Swimming}");
        GD.Print("bot: yard done");
    }

    async Task Travel(string level)
    {
        if (G.World.Current != level) G.RequestTravel(level);
        for (var i = 0; i < 30 && G.World.Current != level; i++) await Wait(0.2);
        await Wait(0.5);
    }

    void Teleport(Vector3 at) => G.Teleport(at with { Y = 0 });
    Task Wait(double s) => ToSignal(GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout).ToTask();
}
