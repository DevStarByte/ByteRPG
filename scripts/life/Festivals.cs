using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// A festival in town on the 8th of every season, with a booth by the fountain (FestivalBooth):
///   spring: egg hunt (painted eggs hidden around town; bring 3 for the prize, sell the rest)
///   summer: fishing derby (show any fish; the prize, and coins for how fine it is)
///   autumn: harvest fair (show any crop; the prize, and coins for how fine it is)
///   winter: star night (come after sunset for a gift; shooting stars are everywhere that night)
/// Each player gets each festival's prize once per festival (story var fest_<day>_<name>).
public partial class Festivals : Node
{
    public const int Day = 8;
    public static readonly string[] Prizes = { "egg_basket", "fish_trophy", "blue_ribbon", "star_lantern" };

    Game G => GetParent<Game>();

    public static bool Today(int dayCount) => Calendar.Day(dayCount) == Day;
    public static bool Tomorrow(int dayCount) => Calendar.Day(dayCount + 1) == Day;

    public override void _Ready()
    {
        if (Multiplayer.IsServer()) G.Sky.DayStarted += _ => Morning();
    }

    void Morning()
    {
        if (Tomorrow(G.Sky.DayCount)) G.Mail.SendAll("festival_" + G.Sky.Season, "town");
        if (Today(G.Sky.DayCount)) Rpc(nameof(Announce), G.Sky.Season);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Announce(int season)
    {
        G.Chat.Add(L.T("Festival_Today", L.T("Festival_" + season), L.T("Festival_How_" + season)), Calendar.SeasonColors[season]);
        Audio.Play("fanfare");
    }

    /// Host: a level was loaded; on the egg hunt, hide the eggs in town (once).
    public void OnLevel(string level)
    {
        if (Today(G.Sky.DayCount) && G.Sky.Season == 0 && level == "res://scenes/levels/Town.tscn" &&
            !G.Finds.Made($"{G.Sky.DayCount}|eggs"))
            for (var i = 0; i < 12; i++) G.Finds.Add("egg", "painted_egg", level);
    }

    bool Got(string name) => G.Story.Vars.ContainsKey($"fest_{G.Sky.DayCount}_{name}");
    static bool Evening(double time) => time > 0.75 || time < 0.2;

    public static Node3D? BoothNear(SceneTree tree, Vector3 at) => Shop.Near(tree, "festival", at);

    public void OpenMenu() => G.List.Open("festival", L.T("Festival_" + G.Sky.Season), Calendar.SeasonColors[G.Sky.Season], Rows,
        () => G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString()) is { } me &&
              BoothNear(GetTree(), me.GlobalPosition) != null);

    List<ListUi.Row> Rows()
    {
        var me = Multiplayer.GetUniqueId();
        var name = G.Roster.TryGetValue(me, out var r) ? r.Name : "";
        var season = G.Sky.Season;
        var prize = ItemDef.Get(Prizes[season])!.Name;
        var rows = new List<ListUi.Row> { new(L.T("Festival_How_" + season), Color: Toon.Ink.Lightened(0.3f)) };
        if (Got(name)) rows.Add(new(L.T("Festival_GotPrize", prize), Color: Toon.Pink.Darkened(0.3f)));
        var bag = G.Loot.Bags.GetValueOrDefault(me) ?? new();
        switch (season)
        {
            case 0:
                var eggs = G.Loot.Count(me, "painted_egg");
                if (!Got(name)) rows.Add(new(L.T("Festival_EggTrade", eggs, prize), L.T("Festival_Trade"), eggs >= 3 ? () => Act("") : null));
                if (eggs > 0) rows.Add(new(L.T("Festival_EggSell", eggs), L.T("Festival_Sell"), () => Act("painted_egg")));
                break;
            case 1 or 2:
                if (Got(name)) break;
                var show = bag.Keys.Where(k => season == 1 ? Fishing.Catches.Any(c => c.Item == k && k != "boot") : Crop.Of(k) != null)
                    .OrderByDescending(k => ItemDef.Get(k)!.Value).ToList();
                if (show.Count == 0) rows.Add(new(L.T(season == 1 ? "Festival_NoFish" : "Festival_NoCrop"), Color: Toon.Ink.Lightened(0.45f)));
                foreach (var item in show.Take(6))
                {
                    var it = item;
                    rows.Add(new(L.T("Festival_ShowLine", ItemDef.Get(item)!.Name, ItemDef.Get(item)!.Value * (season + 1)), L.T("Festival_Show"), () => Act(it)));
                }
                break;
            default:
                if (!Got(name)) rows.Add(Evening(G.Sky.Time)
                    ? new(L.T("Festival_StarGift", prize), L.T("Festival_Receive"), () => Act(""))
                    : new(L.T("Festival_ComeBack"), Color: Toon.Ink.Lightened(0.45f)));
                break;
        }

        return rows;
    }

    void Act(string item) => RpcId(1, nameof(Join), item);

    /// Debug: a booth button (see Rows).
    public void DebugAct(string item) => Act(item);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Join(string item)
    {
        if (!Multiplayer.IsServer() || !Today(G.Sky.DayCount)) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        if (G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p || BoothNear(GetTree(), p.GlobalPosition) == null) return;
        var name = G.Roster[id].Name;
        var season = G.Sky.Season;
        if (season == 0 && item == "painted_egg") // sell leftover eggs
        {
            var n = G.Loot.Count(id, item);
            if (n <= 0) return;
            G.Loot.AddItem(id, item, -n);
            G.Loot.AddItem(id, "coin", n * 25);
            return;
        }

        if (Got(name)) return;
        switch (season)
        {
            case 0 when G.Loot.Count(id, "painted_egg") >= 3:
                G.Loot.AddItem(id, "painted_egg", -3);
                break;
            case 1 when Fishing.Catches.Any(c => c.Item == item && item != "boot") && G.Loot.Count(id, item) > 0:
            case 2 when Crop.Of(item) != null && G.Loot.Count(id, item) > 0: // a silver or gold one earns more
                G.Loot.AddItem(id, item, -1);
                G.Loot.AddItem(id, "coin", ItemDef.Get(item)!.Value * (season + 1));
                break;
            case 3 when Evening(G.Sky.Time):
                G.Loot.AddItem(id, "star_fragment", 1);
                break;
            default:
                return;
        }

        G.Loot.AddItem(id, Prizes[season], 1);
        G.Story.Set($"fest_{G.Sky.DayCount}_{name}", 1);
        Rpc(nameof(Won), name, Prizes[season]);
        GD.Print($"festival prize {Prizes[season]} for {name}");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Won(string who, string prize)
    {
        G.Chat.Add(L.T("Festival_Won", who, ItemDef.Get(prize)?.Name), Toon.Butter);
        if (G.Roster.TryGetValue(Multiplayer.GetUniqueId(), out var me) && me.Name == who)
            G.Scrapbook.Add(L.Msg("Scrap_Festival", L.ItemRef(prize)));
        Audio.Play("fanfare");
    }
}
