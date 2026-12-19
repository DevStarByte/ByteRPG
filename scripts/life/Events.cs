using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Cozy surprises, decided by the host:
///   - a traveling merchant with rare things visits town on random days (story var merchant_day)
///   - one-time lost things: a villager loses something in another area; find it and give it back for hearts and
///     a reward (story var lost_<item>: 1 = lost, 2 = found, 3 = returned)
///   - shooting stars on clear nights (every night of the winter festival): press F while one falls to wish,
///     and a star fragment lands in your bag
public partial class Events : Node
{
    public const double StarSecs = 4;

    /// The one-time lost things: item, owner, where it was lost, reward coins.
    public static readonly (string Item, string Npc, string Level, int Coins)[] Lost =
    {
        ("lost_scarf", "mira", "res://scenes/levels/Forest.tscn", 300),
        ("lost_hammer", "barnaby", "res://scenes/levels/Meadow.tscn", 300),
        ("lost_kite", "pip", "res://scenes/levels/Farm.tscn", 300),
        ("lost_locket", "willow", "res://scenes/levels/Cave.tscn", 400),
    };

    public static readonly string[] Rare = { "teapot", "music_box", "globe", "slime_plush" };

    readonly RandomNumberGenerator _rng = new();
    readonly HashSet<long> _wished = new(); // host: who wished on the current star
    double _starUntil, _starCheck; // host and local: when the current star is gone
    int _showerStars; // host: stars so far in meteor showers; wishes come back every 10th, not every star
    Game G => GetParent<Game>();
    static double Now => Time.GetTicksMsec() / 1000.0;
    Dictionary<string, int> Vars => G.Story.Vars;

    public override void _Ready()
    {
        if (Multiplayer.IsServer()) G.Sky.DayStarted += _ => Morning();
    }

    // ---------- the merchant ----------

    public static bool MerchantHere(Game g) => g.Story.Vars.GetValueOrDefault("merchant_day", -1) == g.Sky.DayCount;

    /// What the merchant sells today: rare furniture and seeds from other seasons, at merchant prices.
    public static List<(string Item, int Price)> Stock(int day)
    {
        var rng = new RandomNumberGenerator { Seed = (ulong)(day * 6151 + 5) };
        var list = Rare.OrderBy(_ => rng.Randi()).Take(3).Select(i => (i, ItemDef.Get(i)!.Value * 3 / 2)).ToList();
        list.AddRange(Crop.All.Where(c => c.Season != Calendar.Season(day)).OrderBy(_ => rng.Randi()).Take(2)
            .Select(c => (c.Seeds, c.SeedPrice * 2)));
        return list;
    }

    public static Node3D? CartNear(SceneTree tree, Vector3 at) => Shop.Near(tree, "merchant", at);

    public void OpenMerchant() => G.List.Open("merchant", L.T("Sign_Merchant"), Toon.Lilac, () =>
        {
            var me = Multiplayer.GetUniqueId();
            var rows = new List<ListUi.Row> { new(L.T("Merchant_Hello"), Color: Toon.Ink.Lightened(0.3f)) };
            foreach (var (item, price) in Stock(G.Sky.DayCount))
            {
                var it = item;
                rows.Add(new(L.T("Merchant_Line", ItemDef.Get(item)?.Name, price), L.T("Merchant_Buy"),
                    G.Loot.Count(me, "coin") >= price ? () => RpcId(1, nameof(Buy), it) : null));
            }

            return rows;
        },
        () => G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString()) is { } me && CartNear(GetTree(), me.GlobalPosition) != null);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Buy(string item)
    {
        if (!Multiplayer.IsServer() || !MerchantHere(G)) return;
        var id = Sender();
        if (G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p || CartNear(GetTree(), p.GlobalPosition) == null) return;
        var offer = Stock(G.Sky.DayCount).FirstOrDefault(s => s.Item == item);
        if (offer.Item == null || G.Loot.Count(id, "coin") < offer.Price) return;
        G.Loot.AddItem(id, "coin", -offer.Price);
        G.Loot.AddItem(id, item, 1);
        RpcId(id, nameof(Note), L.Msg("Shop_Bought", L.ItemRef(item), offer.Price));
        GD.Print($"merchant sold {item} for {offer.Price}");
    }

    // ---------- mornings ----------

    void Morning()
    {
        var day = G.Sky.DayCount;
        if (!Festivals.Today(day) && Vars.GetValueOrDefault("merchant_day", -1) != day - 1 &&
            _rng.Randf() < TownRating.MerchantChance(Vars))
        {
            G.Story.Set("merchant_day", day);
            Rpc(nameof(Note), L.Msg("Merchant_Arrived"));
        }

        // a villager loses something, now and then, until every lost thing has been found once
        if (day >= 3 && !Lost.Any(l => Vars.GetValueOrDefault(l.Item) is 1 or 2) && _rng.Randf() < 0.3f &&
            Lost.FirstOrDefault(l => !Vars.ContainsKey(l.Item)) is { Item: not null } lost)
        {
            G.Story.Set(lost.Item, 1);
            G.Mail.SendAll("lost_" + lost.Item, lost.Npc);
            Rpc(nameof(Note), L.Msg("Lost_News", Story.Data.Npc(lost.Npc).Name, L.ItemRef(lost.Item), L.Ref("Place_" + System.IO.Path.GetFileNameWithoutExtension(lost.Level))));
            GD.Print($"lost: {lost.Item} in {lost.Level}");
        }
    }

    /// Host: a level was loaded; a lost thing waits there until somebody picks it up.
    public void OnLevel(string level)
    {
        foreach (var l in Lost.Where(l => Vars.GetValueOrDefault(l.Item) == 1 && l.Level == level))
            if (!G.Finds.AnyIn(level, "lost", l.Item))
                G.Finds.Add("lost", l.Item, l.Level);
    }

    /// Host: somebody picked up a lost thing (see Finds).
    public void Found(string item) => G.Story.Set(item, 2);

    /// Host: called when a player gives an item to a villager; true if it was that villager's lost thing.
    public bool TryReturn(long id, string npcId, string item)
    {
        if (Lost.FirstOrDefault(l => l.Item == item) is not { Item: not null } l || l.Npc != npcId) return false;
        G.Loot.AddItem(id, item, -1);
        G.Loot.AddItem(id, "coin", l.Coins);
        var before = Villagers.Hearts(Vars, npcId);
        Vars[$"hearts_{npcId}"] = Mathf.Min(before + 2, Villagers.Cap(Vars, npcId));
        Vars[item] = 3;
        G.Story.PushVars();
        G.Mail.HeartsChanged(id, npcId, before, Villagers.Hearts(Vars, npcId));
        Rpc(nameof(Note), L.Msg("Lost_Returned", G.Roster[id].Name, Story.Data.Npc(npcId).Name, L.ItemRef(item), l.Coins));
        GD.Print($"returned {item} to {npcId}");
        return true;
    }

    // ---------- shooting stars ----------

    public bool StarActive => Now < _starUntil;

    public override void _Process(double delta)
    {
        var shower = G.Sky.Weather == Sky.Meteors;
        if (!Multiplayer.IsServer() || (_starCheck += delta) < (shower ? 12 : 60)) return; // about 1-2 stars on a clear night, dozens in a shower
        _starCheck = 0;
        var night = G.Sky.Time > 0.8 || G.Sky.Time < 0.2;
        var chance = shower ? 0.7f : Festivals.Today(G.Sky.DayCount) && G.Sky.Season == 3 ? 0.6f : G.Projects.Built("well") ? 0.25f : 0.12f;
        var outside = G.Roster.Keys.Any(id => G.World.LevelNode(G.LevelOf(id)) is { Indoor: false }); // somebody can see the sky
        if (!night || G.Sky.Weather is not (0 or Sky.Meteors) || !outside || StarActive || _rng.Randf() > chance) return;
        var say = !shower || _showerStars++ % 10 == 0; // a shower speaks up only now and then, not every star
        if (say) _wished.Clear();
        Rpc(nameof(Star), _rng.Randf(), say ? shower ? "Star_Shower" : "Star_Falling" : "");
    }

    /// line: the chat line to show ("" in the middle of a shower).
    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Star(float seed, string line)
    {
        _starUntil = Now + StarSecs;
        Audio.Play("sparkle");
        GD.Print("shooting star");
        // a bright streak across the sky in front of the camera
        if (G.GetViewport().GetCamera3D() is not { } cam || G.World.Level is not { Indoor: false }) return;
        var basis = cam.GlobalBasis;
        var from = cam.GlobalPosition - basis.Z * 30 + basis.Y * 14 + basis.X * (seed * 24 - 12);
        var star = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.25f, Height = 0.5f, RadialSegments = 6, Rings = 3 },
            MaterialOverride = new StandardMaterial3D
                { AlbedoColor = Toon.Butter.Lightened(0.5f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
        };
        G.AddChild(star);
        star.GlobalPosition = from;
        var t = star.CreateTween();
        t.TweenProperty(star, "global_position", from + basis.X * (seed < 0.5f ? 18 : -18) - basis.Y * 7, StarSecs * 0.6);
        t.TweenCallback(Callable.From(star.QueueFree));
        if (line != "") G.Chat.Add(L.T(line), Toon.Butter);
    }

    public void Wish() => RpcId(1, nameof(MakeWish));

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void MakeWish()
    {
        if (!Multiplayer.IsServer() || !StarActive) return;
        var id = Sender();
        if (!G.Roster.ContainsKey(id) || !_wished.Add(id)) return;
        G.Loot.AddItem(id, "star_fragment", 1);
        RpcId(id, nameof(Note), L.Msg("Star_Wished"));
        GD.Print($"wished: star fragment for {id}");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Note(string text) => G.Chat.Add(text, Toon.Lilac.Lightened(0.2f));

    long Sender()
    {
        var id = Multiplayer.GetRemoteSenderId();
        return id == 0 ? 1 : id;
    }

    /// Debug: the merchant's Buy button.
    public void DebugBuy(string item) => RpcId(1, nameof(Buy), item);

    /// Debug: start a shooting star now (host).
    public void DebugStar()
    {
        _wished.Clear();
        Rpc(nameof(Star), 0.3f, "Star_Falling");
    }
}
