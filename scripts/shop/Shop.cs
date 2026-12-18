using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Coins, the town shop and the sell crate. Coins are the "coin" item in your bag, so they are saved with your
/// character and can be traded. The host owns everything: the shop's stock follows the season and changes every
/// day; what goes in the sell crate is paid out the next morning to whoever put it there.
public partial class Shop : Node
{
    public const float Range = 2.4f;
    readonly Dictionary<string, int> _crate = new(); // host: player name -> coins due next morning
    Game G => GetParent<Game>();

    public override void _Ready()
    {
        if (Multiplayer.IsServer()) G.Sky.DayStarted += _ => PayOut();
    }

    public static Node3D? Near(SceneTree tree, string group, Vector3 at) => tree.GetNodesInGroup(group).OfType<Node3D>()
        .FirstOrDefault(n => n.IsInsideTree() && (n.GlobalPosition with { Y = at.Y }).DistanceTo(at) < Range);

    /// The day's stock: this season's seeds, plus a few pieces of furniture and decor that change daily.
    public static List<(string Item, int Price)> Stock(int dayCount)
    {
        var season = Calendar.Season(dayCount);
        var list = Crop.All.Where(c => c.Season == season).Select(c => (c.Seeds, c.SeedPrice)).ToList();
        var rng = new RandomNumberGenerator { Seed = (ulong)(dayCount * 7919 + 17) };

        IEnumerable<ItemDef> Pick(string slot, int n) =>
            ItemDef.All.Where(i => i.Slot == slot && i.Value > 0 && !Festivals.Prizes.Contains(i.Id) && !Events.Rare.Contains(i.Id))
                .OrderBy(_ => rng.Randi()).Take(n); // festival prizes and the merchant's rare things aren't sold here

        foreach (var d in Pick("furniture", 4).Concat(Pick("wallpaper", 1)).Concat(Pick("floor", 1)).Concat(Pick("yard", 2)))
            list.Add((d.Id, Price(d)));
        foreach (var t in FarmBuild.Trees) list.Add((t.Sapling, ItemDef.Get(t.Sapling)!.Value * 4)); // fruit trees, all year
        list.Add(("fertilizer", 30));
        list.Add(("net", 150)); // the basic tools are always on the shelf
        list.Add(("shovel", 150));
        list.Add(("marshmallow", 20)); // for the campfire
        return list;
    }

    // ---------- buying ----------

    /// What the shop (and the catalog) charges for decor.
    public static int Price(ItemDef d) => Mathf.CeilToInt(d.Value * 3 / 10f) * 10;

    public void RequestBuy(string item) => RpcId(1, nameof(Buy), item);

    /// Catalog: order anything you have owned once, at the shop, any day, for the shop's price.
    public void RequestOrder(string item) => RpcId(1, nameof(Order), item);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Order(string item)
    {
        if (!Multiplayer.IsServer()) return;
        var id = Sender();
        if (G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p || Near(GetTree(), "shop", p.GlobalPosition) == null ||
            !Stamps.Catalogs(item) || G.Pets.Progress(id) is not { } prog || !prog.Stats.ContainsKey(Stamps.Owned + item)) return;
        var price = Price(ItemDef.Get(item)!);
        if (G.Loot.Count(id, "coin") < price)
        {
            RpcId(id, nameof(Note), L.Msg("Shop_NotEnough"));
            return;
        }

        G.Loot.AddItem(id, "coin", -price);
        G.Loot.AddItem(id, item, 1);
        RpcId(id, nameof(Bought), item, price);
        GD.Print($"ordered {item} for {price}");
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Buy(string item)
    {
        if (!Multiplayer.IsServer()) return;
        var id = Sender();
        if (G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p ||
            Near(GetTree(), "shop", p.GlobalPosition) == null) return;
        var offer = Stock(G.Sky.DayCount).FirstOrDefault(s => s.Item == item);
        if (offer.Item == null) return;
        if (G.Loot.Count(id, "coin") < offer.Price)
        {
            RpcId(id, nameof(Note), L.Msg("Shop_NotEnough"));
            return;
        }

        G.Loot.AddItem(id, "coin", -offer.Price);
        G.Loot.AddItem(id, item, 1);
        RpcId(id, nameof(Bought), item, offer.Price);
        GD.Print($"bought {item} for {offer.Price}");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Bought(string item, int price)
    {
        Audio.Play("buy");
        G.Chat.Add(L.T("Shop_Bought", ItemDef.Get(item)?.Name, price), Toon.Butter);
    }

    // ---------- selling ----------

    public void RequestSell(string item, int n) => RpcId(1, nameof(Sell), item, n);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Sell(string item, int n)
    {
        if (!Multiplayer.IsServer()) return;
        var id = Sender();
        if (G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p ||
            Near(GetTree(), "sell_crate", p.GlobalPosition) == null) return;
        if (ItemDef.Get(item) is not { Value: > 0 } def || item == "coin" || n <= 0 ||
            G.Loot.Count(id, item) < n) return;
        G.Loot.AddItem(id, item, -n);
        var name = G.Roster[id].Name;
        var pay = Pay(def, n, G.Pets.StatsOf(id));
        _crate[name] = _crate.GetValueOrDefault(name) + pay;
        RpcId(id, nameof(Sold), item, n, pay, _crate[name]);
        GD.Print($"sold {item} x{n} for {pay} by {name}");
        G.Villagers.Did("sold");
        G.Pets.Count(id, "sell");
    }

    /// What the crate pays a player (their stats, for professions) for n of an item; the town's market stall adds 10%.
    public int Pay(ItemDef def, int n, IReadOnlyDictionary<string, int> stats) =>
        Mathf.RoundToInt(def.Value * n * (G.Projects.Built("market") ? 1.1f : 1f) * Skills.SellMult(stats, def.Id));

    public int InCrate(string name) => _crate.GetValueOrDefault(name);

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Sold(string item, int n, int coins, int total)
    {
        Audio.Play("drop");
        Pending = total;
        G.Chat.Add(L.T("Shop_IntoCrate", ItemDef.Get(item)?.Name, n, coins, total), Toon.Butter.Lightened(0.2f));
    }

    /// Local: coins waiting in my crate (as last told by the host).
    public int Pending;

    /// Host: morning payout to everyone here; players who are away get theirs on a later morning.
    void PayOut()
    {
        foreach (var (id, r) in G.Roster.ToList())
        {
            if (!_crate.Remove(r.Name, out var coins) || coins <= 0) continue;
            G.Loot.AddItem(id, "coin", coins);
            RpcId(id, nameof(Paid), coins);
            GD.Print($"payout {coins} to {r.Name}");
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Paid(int coins)
    {
        Pending = 0;
        Audio.Play("coins");
        G.Chat.Add(L.T("Shop_Paid", coins), Toon.Butter);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Note(string text) => G.Chat.Add(text, Toon.Ink.Lightened(0.5f));

    long Sender()
    {
        var id = Multiplayer.GetRemoteSenderId();
        return id == 0 ? 1 : id;
    }

    public Dictionary<string, int> Export() => new(_crate);

    public void Import(Dictionary<string, int> crate)
    {
        foreach (var (k, v) in crate.Where(c => c.Value > 0)) _crate[k] = Mathf.Min(v, Save.MaxCoins);
    }
}