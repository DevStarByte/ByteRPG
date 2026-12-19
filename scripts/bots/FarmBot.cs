using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Bytebloom;

/// Debug bot for building the farm, fruit trees, fertilizer, crows and courting a villager (`--farm-bot`, used by
/// tests/farm_test.sh). Solo host; it gives itself what it needs and logs what happened.
public partial class FarmBot : Node
{
    public Game G = null!;
    Player? Me => G.Players.GetNodeOrNull<Player>("1");
    static Vector3 FarmCenter => World.Origin(FarmBuild.Level);

    public override async void _Ready()
    {
        await Wait(2);
        await Travel(FarmBuild.Level);
        foreach (var (item, n) in new[] { ("fence", 2), ("coop", 2), ("silo", 1), ("scarecrow", 1), ("cherry_sapling", 1), ("fertilizer", 1), ("turnip_seeds", 1) })
            G.Loot.AddItem(1, item, n);

        // building: a fence, the same spot again (no room), a coop, a second coop (only one), a silo, a scarecrow
        await Build("fence", new Vector3(-10, 0, 0));
        await Build("fence", new Vector3(-10, 0, 0));
        await Build("coop", new Vector3(-14, 0, 1));
        await Build("coop", new Vector3(12, 0, 15));
        await Build("silo", new Vector3(16, 0, -10));
        await Build("fence", new Vector3(12, 0, -3)); // in front of the jars: no room
        await Build("scarecrow", new Vector3(0, 0, -4));
        Teleport(FarmCenter + new Vector3(-6, 0, 12)); // a look at what was built (screenshots)
        await Wait(2);
        GD.Print($"bot: built coop {G.Story.Vars.GetValueOrDefault("built_coop")} silo {G.Story.Vars.GetValueOrDefault("built_silo")}, bag coop {G.Loot.Count(1, "coop")}");

        // a cherry tree grows up and has fruit in spring
        await Build("cherry_sapling", new Vector3(-15, 0, -8));
        G.Home.DebugAgeTrees(12);
        await Wait(0.5);
        Teleport(FarmCenter + new Vector3(-15, 0, -7));
        await Wait(0.4);
        if (G.Home.TreeNear(Me!.GlobalPosition) is { } tree)
        {
            GD.Print($"bot: tree prompt {L.Show(G.Home.TreePrompt(tree))}");
            G.Home.RequestPickFruit(tree);
        }
        else GD.Print("bot: no tree near");
        await Wait(0.5);

        // fertilizer, then a turnip on that tile: one more at harvest
        var plot = G.GetTree().GetNodesInGroup("farm_plot").OfType<FarmPlot>().First(p => p.Name == "Field2" && p.IsInsideTree());
        Teleport(plot.ToGlobal(plot.TileCenter(0)));
        await Wait(0.4);
        G.Loot.RequestUse("fertilizer");
        await Wait(0.3);
        G.Loot.RequestUse("turnip_seeds");
        await Wait(0.3);
        G.Farm.DebugRipen();
        await Wait(0.3);
        if (G.Farm.TileNear(Me.GlobalPosition) is { } tile) G.Farm.Request(tile.Key);
        await Wait(0.5);

        // crows in summer: every field full, the scarecrow guards the two north ones
        G.Farm.DebugDemo();
        Farm.CrowChance = 1;
        G.Sky.DayCount = 20;
        await Sleep();
        Farm.CrowChance = 0.3f;

        // courting: not ready at 7 hearts, a bouquet at 8, a pendant at 10, and a villager who isn't for courting
        await Travel("res://scenes/levels/Town.tscn");
        G.Sky.Time = 0.5;
        G.Sky.Push();
        await Wait(1.5);
        var visible = Story.Data.Npcs.Where(n => G.Story.Npcs.TryGetValue(n.Id, out var s) && s.Visible && G.Story.Here(n.Id)).ToList();
        NpcDef? love = null, friend = null;
        foreach (var n in visible.Where(n => n.Romance)) if (love == null && await Approach(n.Id)) love = n;
        foreach (var n in visible.Where(n => !n.Romance)) if (friend == null && await Approach(n.Id)) friend = n;
        GD.Print($"bot: courting {love?.Id ?? "nobody"}, friend {friend?.Id ?? "nobody"}");
        G.Loot.AddItem(1, "bouquet", 3);
        G.Loot.AddItem(1, "pendant", 2);
        if (friend != null) await Give(friend.Id, "bouquet", 10);
        if (love != null)
        {
            await Give(love.Id, "bouquet", 7);
            await Give(love.Id, "bouquet", 8);
            G.Story.Vars[$"{love.Id}_h6"] = 1;
            GD.Print($"bot: start after bouquet {Story.Data.Start(love.Id, G.Story.Vars)}");
            await Give(love.Id, "pendant", 8);
            await Give(love.Id, "pendant", 10);
            await Wait(Wedding.Length + 1); // the ceremony in town; the couple can't walk off meanwhile
            // as if every earlier heart event happened too
            foreach (var v in love.Entry.SelectMany(e => e.If ?? []).Select(c => c.TrimStart('!')).Where(c => c.StartsWith(love.Id + "_")))
                G.Story.Vars[v] = 1;
            GD.Print($"bot: start after wedding {Story.Data.Start(love.Id, G.Story.Vars)}, spouse {G.Marriage.SpouseOf("Farmy")}");
        }


        // a married villager helps out in the morning
        await Travel(FarmBuild.Level);
        await Sleep();
        // professions: reach Farming 5, pick Tiller; a second pick for that path is refused; crops sell for more
        G.Pets.Count(1, "harvest", Skills.Need(Skills.PathLevel1));
        GD.Print($"bot: path pending {Skills.Pending(G.Pets.StatsOf(1))}");
        G.Pets.RpcId(1, "ChoosePath", Skills.Farming, 0, 1);
        G.Pets.RpcId(1, "ChoosePath", Skills.Farming, 0, 2);
        await Wait(0.3);
        var turnip = ItemDef.Get("turnip")!;
        GD.Print($"bot: tiller {G.Pets.Has(1, "tiller")} rancher {G.Pets.Has(1, "rancher")}, 10 turnips pay " +
                 $"{G.Shop.Pay(turnip, 10, G.Pets.StatsOf(1))} instead of {G.Shop.Pay(turnip, 10, new Dictionary<string, int>())}");
        // photo mode hides the HUD and holds you still; the scrapbook kept the sweethearts, the 8-heart event and the wedding
        G.Photo.Toggle();
        await Wait(0.2);
        GD.Print($"bot: photo {PhotoMode.On} chat shown {G.Chat.Visible}, scrapbook {G.Scrapbook.Count}");
        G.Photo.Toggle();
        GD.Print($"bot: photo {PhotoMode.On} chat shown {G.Chat.Visible}");
        GD.Print($"bot: bedtime {Bedtime.Line(G, 0.1f)}"); // married: a note from the spouse
        GD.Print("bot: farm done");
    }

    async Task Give(string npc, string item, int hearts)
    {
        G.Story.Vars[$"hearts_{npc}"] = hearts;
        G.Story.PushVars();
        await Approach(npc);
        G.Loot.RequestUse(item);
        await Wait(0.4);
    }

    /// Stand right next to a villager, on a side where no other villager is closer. False if there's none.
    async Task<bool> Approach(string npc)
    {
        foreach (var dir in new[] { Vector3.Back, Vector3.Forward, Vector3.Left, Vector3.Right })
        {
            Teleport(G.Story.Npcs[npc].GlobalPosition + dir * 0.7f);
            await Wait(0.2);
            if (G.Story.NearestNpc(Me!.GlobalPosition) == npc) return true;
        }

        return false;
    }

    async Task Build(string item, Vector3 offset)
    {
        Teleport(FarmCenter + offset + new Vector3(0, 0, 3));
        await Wait(0.3);
        G.Decorator.DebugBuild(item, offset);
        await Wait(0.3);
    }

    async Task Travel(string level)
    {
        if (G.World.Current != level) G.RequestTravel(level);
        for (var i = 0; i < 30 && G.World.Current != level; i++) await Wait(0.2);
        await Wait(0.5);
    }

    async Task Sleep()
    {
        G.Sky.Time = 0.8;
        G.Sky.Push();
        var bed = G.GetTree().GetNodesInGroup("bed").OfType<Node3D>().First(n => n.IsInsideTree() && G.World.At(n.GlobalPosition) == G.World.Current);
        Teleport(bed.GlobalPosition + bed.GlobalBasis.Z * 1.3f);
        await Wait(0.4);
        var day = G.Sky.DayCount;
        G.Sky.RequestSleep();
        for (var i = 0; i < 30 && G.Sky.DayCount == day; i++) await Wait(0.3);
        await Wait(0.5);
    }

    void Teleport(Vector3 at) => G.Teleport(at with { Y = 0 });
    Task Wait(double s) => ToSignal(GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout).ToTask();
}
