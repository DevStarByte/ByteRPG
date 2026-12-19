using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// The request board in town: every day three villagers ask for something that fits the season (crops, fish,
/// bugs, ore, animal goods, things from gathering). Anyone can bring it: the bringer gets coins and the villager
/// one heart. The day's requests come from the date, so every peer lists the same ones; story variable
/// req_<day>_<i> marks one as done.
public partial class Requests : Node
{
    public record Req(string Npc, string Item, int N, int Coins);

    Game G => GetParent<Game>();

    public override void _Ready()
    {
        if (Multiplayer.IsServer()) G.Sky.DayStarted += _ => Morning();
    }

    /// Today's three requests (four once the bell tower rings).
    public static List<Req> Today(int day, IReadOnlyDictionary<string, int> vars)
    {
        var season = Calendar.Season(day);
        var pool = Crop.All.Where(c => c.Season == season).Select(c => c.Id)
            .Concat(Fishing.Catches.Where(c => (c.Seasons >> season & 1) == 1 && c.Water != 3 && c.Item is not ("boot" or "golden_fish" or "koi" or "swordfish")).Select(c => c.Item))
            .Concat(Finds.Bugs.Where(b => (b.Seasons >> season & 1) == 1).Select(b => b.Item))
            .Concat(new[] { "wood", "stone", "apple", "flower", "egg", "milk", "wool", "copper_ore", "iron_ore" })
            .Distinct().ToList();
        var rng = new RandomNumberGenerator { Seed = (ulong)(day * 4241 + 99) };
        var npcs = Story.Data.Npcs.Where(n => Story.Here(vars, n)).ToArray();
        var list = new List<Req>();
        while (list.Count < (Projects.Built(vars, "belltower") ? 4 : 3) && pool.Count > 0)
        {
            var item = pool[rng.RandiRange(0, pool.Count - 1)];
            pool.Remove(item);
            var value = ItemDef.Get(item)?.Value ?? 10;
            var n = value <= 15 ? rng.RandiRange(3, 6) : value <= 60 ? rng.RandiRange(1, 3) : 1;
            var npc = npcs[rng.RandiRange(0, npcs.Length - 1)].Id;
            list.Add(new Req(npc, item, n, value * n * 2 + 40));
        }

        return list;
    }

    bool Done(int i) => G.Story.Vars.ContainsKey($"req_{G.Sky.DayCount}_{i}");

    public static Node3D? BoardNear(SceneTree tree, Vector3 at) => Shop.Near(tree, "request_board", at);

    public void OpenMenu() => G.List.Open("board", L.T("Board_Title"), Toon.Butter, Rows,
        () => G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString()) is { } me &&
              BoardNear(GetTree(), me.GlobalPosition) != null);

    List<ListUi.Row> Rows()
    {
        var me = Multiplayer.GetUniqueId();
        var rows = new List<ListUi.Row>
        {
            new(G.Sky.Forecast, Color: Toon.Sky.Darkened(0.4f)), new(L.T("Board_Intro"), Color: Toon.Ink.Lightened(0.3f))
        };
        foreach (var (r, i) in Today(G.Sky.DayCount, G.Story.Vars).Select((r, i) => (r, i)))
        {
            var text = L.T("Board_Line", Story.Data.Npc(r.Npc).Name, r.N, ItemDef.Get(r.Item)?.Name, r.Coins);
            var i0 = i;
            rows.Add(Done(i)
                ? new(text + "  ✓", Color: Toon.Ink.Lightened(0.45f))
                : new(text + $" ({G.Loot.Have(me, r.Item)}/{r.N})", L.T("Board_Deliver"),
                    G.Loot.Have(me, r.Item) >= r.N ? () => RpcId(1, nameof(Deliver), i0) : null));
        }

        return rows;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Deliver(int i)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        var today = Today(G.Sky.DayCount, G.Story.Vars);
        if (i < 0 || i >= today.Count || Done(i) || G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p ||
            BoardNear(GetTree(), p.GlobalPosition) == null) return;
        var r = today[i];
        if (G.Loot.Have(id, r.Item) < r.N) return;
        G.Loot.Take(id, r.Item, r.N);
        G.Loot.AddItem(id, "coin", r.Coins);
        var vars = G.Story.Vars;
        vars[$"req_{G.Sky.DayCount}_{i}"] = 1;
        vars[$"hearts_{r.Npc}"] = Mathf.Min(Villagers.Hearts(vars, r.Npc) + 1, Villagers.Cap(vars, r.Npc));
        G.Story.PushVars();
        G.Quests.Check();
        Rpc(nameof(Delivered), G.Roster[id].Name, r.Npc, r.Item, r.N, r.Coins);
        GD.Print($"request done: {r.N} {r.Item} for {r.Npc} by {id}");
        G.Villagers.Did("request");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Delivered(string who, string npc, string item, int n, int coins)
    {
        G.Chat.Add(L.T("Board_Done", who, Story.Data.Npc(npc).Name, n, ItemDef.Get(item)?.Name, coins), Toon.Butter);
        Audio.Play("coins");
    }

    /// Debug: the board's Bring button.
    public void DebugDeliver(int i) => RpcId(1, nameof(Deliver), i);

    /// Host: forget the done-marks of earlier days.
    void Morning()
    {
        foreach (var key in G.Story.Vars.Keys.Where(k => k.StartsWith("req_") && !k.StartsWith($"req_{G.Sky.DayCount}_")).ToList())
            G.Story.Vars.Remove(key);
    }
}
