using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Pickups in the world plus every player's inventory and gear. The host owns all of it.
public partial class Loot : Node3D
{
    public const float PickupRange = 1.0f, Lifetime = 60;

    record Drop(int Id, string Item, Vector3 Pos, double Expires);

    readonly Dictionary<int, Drop> _drops = new(); // host
    readonly Dictionary<int, Node3D> _views = new(); // everyone

    public readonly Dictionary<long, Dictionary<string, int>>
        Bags = new(); // host: everyone's bag; clients: only their own

    public readonly Dictionary<long, Dictionary<string, string>> Gear = new(); // everyone: slot -> item id
    readonly RandomNumberGenerator _rng = new();
    int _next;
    public System.Action? Changed;
    Game G => GetParent<Game>();
    static double Now => Time.GetTicksMsec() / 1000.0;

    public readonly Dictionary<long, (float Dmg, float Speed, double Until)> Buffs = new(); // everyone, local clock

    (float Dmg, float Speed) Buff(long id) =>
        Buffs.TryGetValue(id, out var b) && Now < b.Until ? (b.Dmg, b.Speed) : (0, 0);

    public float DamageMult(long id) => 1 + Equipped(id).Sum(i => i.DmgPct) + Buff(id).Dmg;
    public int BonusHp(long id) => Equipped(id).Sum(i => i.Hp);
    public float SpeedMult(long id) => 1 + Equipped(id).Sum(i => i.SpeedPct) + Buff(id).Speed;

    IEnumerable<ItemDef> Equipped(long id) => Gear.TryGetValue(id, out var g)
        ? g.Values.Select(ItemDef.Get).OfType<ItemDef>()
        : Enumerable.Empty<ItemDef>();

    /// Host: a slime popped; roll each item's drop chance.
    public void RollDrops(Vector3 pos)
    {
        foreach (var item in ItemDef.All.Where(i => _rng.Randf() < i.DropChance)) DropItem(item.Id, pos);
    }

    /// Host only.
    public void DropItem(string item, Vector3 pos)
    {
        var p = pos + new Vector3(_rng.RandfRange(-0.8f, 0.8f), 0, _rng.RandfRange(-0.8f, 0.8f));
        var d = new Drop(_next++, item, p, Now + Lifetime);
        _drops[d.Id] = d;
        Rpc(nameof(Spawned), d.Id, d.Item, d.Pos);
    }

    /// Host: nobody is in this level any more; its drops go away.
    public void ClearDrops(string level)
    {
        foreach (var d in _drops.Values.Where(d => G.World.At(d.Pos) == level).ToList())
        {
            _drops.Remove(d.Id);
            Rpc(nameof(Gone), d.Id);
        }
    }

    /// Host: show a player who just arrived the drops lying around there.
    public void SyncDrops(long id)
    {
        foreach (var d in _drops.Values) RpcId(id, nameof(Spawned), d.Id, d.Item, d.Pos);
    }

    public override void _Process(double delta)
    {
        foreach (var v in _views.Values) v.RotateY((float)delta * 2);
        if (!Multiplayer.IsServer()) return;
        var players = G.Players.GetChildren().Cast<Player>().ToList();
        foreach (var d in _drops.Values.ToList())
        {
            var who = players.FirstOrDefault(p => p.GlobalPosition.DistanceTo(d.Pos) < PickupRange);
            if (who == null && Now < d.Expires) continue;
            _drops.Remove(d.Id);
            Rpc(nameof(Gone), d.Id);
            if (who != null) AddItem(who.PeerId, d.Item, 1);
        }
    }

    /// Host only.
    public void AddItem(long id, string item, int n)
    {
        var bag = Bags.TryGetValue(id, out var b) ? b : Bags[id] = new();
        bag[item] = bag.GetValueOrDefault(item) + n;
        if (bag[item] <= 0) bag.Remove(item);
        if (n > 0 && id == Multiplayer.GetUniqueId()) Audio.Play("pickup", -3);
        SendBag(id);
        if (n > 0) GD.Print($"picked up {item} by {id}");
        if (n > 0 && Multiplayer.IsServer()) G.Pets.Own(id, item); // the catalog remembers it
    }

    public int Count(long id, string item) => Bags.TryGetValue(id, out var b) ? b.GetValueOrDefault(item) : 0;

    /// Like Count, but silver and gold crops count as the plain crop (recipes, requests, quests).
    public int Have(long id, string item) => (Crop.Get(item)?.Kinds ?? new[] { item }).Sum(k => Count(id, k));

    /// Host: take n of an item, plain crops first, then silver, then gold. Check Have first.
    public void Take(long id, string item, int n)
    {
        foreach (var k in Crop.Get(item)?.Kinds ?? new[] { item })
            if (Mathf.Min(n, Count(id, k)) is var m and > 0)
            {
                AddItem(id, k, -m);
                n -= m;
            }
    }

    void SendBag(long id)
    {
        var bag = Bags.GetValueOrDefault(id) ?? new();
        if (id == Multiplayer.GetUniqueId()) Changed?.Invoke(); // host's own bag is already up to date
        else RpcId(id, nameof(SetBag), bag.Keys.ToArray(), bag.Values.ToArray());
    }

    /// Host: a joining player's saved bag and gear.
    public void Restore(long id, Dictionary<string, int> bag, Dictionary<string, string> gear)
    {
        Bags[id] = bag;
        Gear[id] = gear;
        SendBag(id);
        foreach (var item in bag.Keys.Concat(gear.Values).ToList()) G.Pets.Own(id, item); // what you bring counts as owned
        Rpc(nameof(SetGear), id, gear.Keys.ToArray(), gear.Values.ToArray());
    }

    /// Host: catch a (new) peer up on drops and everyone's gear.
    public void SyncAll()
    {
        foreach (var d in _drops.Values) Rpc(nameof(Spawned), d.Id, d.Item, d.Pos);
        foreach (var (id, g) in Gear) Rpc(nameof(SetGear), id, g.Keys.ToArray(), g.Values.ToArray());
    }

    public void PeerLeft(long id)
    {
        Bags.Remove(id);
        Gear.Remove(id);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Spawned(int id, string item, Vector3 pos)
    {
        if (_views.ContainsKey(id) || ItemDef.Get(item) is not { } def || G.World.At(pos) != G.World.Current) return;
        var v = new Node3D { Position = pos + Vector3.Up * 0.35f };
        var mesh = def.Slot == ""
            ? (PrimitiveMesh)new SphereMesh { Radius = 0.16f, Height = 0.32f, RadialSegments = 8, Rings = 4 }
            : new PrismMesh { Size = new Vector3(0.3f, 0.36f, 0.12f) };
        Toon.Add(v, mesh, def.Color, Vector3.Zero);
        AddChild(v);
        _views[id] = v;
        Fx.Land(v);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Gone(int id)
    {
        if (_views.Remove(id, out var v)) v.QueueFree();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SetBag(string[] items, int[] counts)
    {
        var old = Bags.GetValueOrDefault(Multiplayer.GetUniqueId());
        var bag = Bags[Multiplayer.GetUniqueId()] = new();
        for (var i = 0; i < items.Length; i++) bag[items[i]] = counts[i];
        if (old != null && bag.Any(x => x.Value > old.GetValueOrDefault(x.Key)))
            Audio.Play("pickup", -3); // not on the first bag after joining
        Changed?.Invoke();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SetGear(long id, string[] slots, string[] items)
    {
        Gear[id] = slots.Zip(items).ToDictionary(x => x.First, x => x.Second);
        Changed?.Invoke();
        G.RefreshHud();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SetBuff(long id, float dmg, float speed, float secs)
    {
        Buffs[id] = (dmg, speed, Now + secs);
        G.Players.GetNodeOrNull<Player>(id.ToString())?.Chibi.Bump();
        if (id == Multiplayer.GetUniqueId()) Audio.Play("eat");
        if (id == Multiplayer.GetUniqueId())
            G.Chat.Add(
                L.T("Loot_Yum", (dmg > 0 ? L.T("Loot_Dmg", dmg) : "") + (speed > 0 ? L.T("Loot_Speed", speed) : ""),
                    secs), Toon.Peach);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Hint(string text) => G.Chat.Add(text, Toon.Ink.Lightened(0.5f));

    public void RequestCraft(string recipe) => RpcId(1, nameof(Craft), recipe);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Craft(string recipeId)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        var p = G.Players.GetNodeOrNull<Player>(id.ToString());
        var r = Recipe.Get(recipeId);
        if (p == null || r == null) return;
        // the home kitchen is a placed piece (its view may not exist on the host's screen), and it cooks pot recipes too
        var atStation = GetTree().GetNodesInGroup("station").OfType<CraftStation>()
            .Any(s => s.Kind == r.Station && s.IsInsideTree() &&
                      s.GlobalPosition.DistanceTo(p.GlobalPosition) < CraftStation.Range + 0.5f)
            || r.Station is "pot" or Recipe.Kitchen && G.Home.Positions(Recipe.Kitchen, G.LevelOf(id)).Any(k => k.DistanceTo(p.GlobalPosition) < CraftStation.Range + 0.5f);
        if (!atStation || !Recipe.Knows(G.Pets.StatsOf(id), r) || r.Needs.Any(n => Have(id, n.Key) < n.Value)) return;
        foreach (var (item, n) in r.Needs) Take(id, item, n);
        AddItem(id, r.Output, 1);
        RpcId(id, nameof(Crafted));
        GD.Print($"crafted {r.Output} by {id}");
        G.Villagers.Did("crafted");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Crafted() => Audio.Play("craft");

    /// Local player clicked an item in the bag: equip it, unequip it, or eat it.
    public void RequestUse(string item) => RpcId(1, nameof(Use), item);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Use(string item)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        if (ItemDef.Get(item) is not { } def || !G.Roster.ContainsKey(id)) return;
        var gear = Gear.TryGetValue(id, out var g) ? g : Gear[id] = new();
        if (def.Slot != "" && gear.GetValueOrDefault(def.Slot) == item)
        {
            gear.Remove(def.Slot); // unequip: item goes back in the bag
            AddItem(id, item, 1);
        }
        else if (Count(id, item) <= 0) return;
        else if (item is "pendant" or "bouquet")
        {
            G.Marriage.Offer(id, item);
            return;
        }
        else if (item == "coin") return;
        else if (def.Slot == "tool")
        {
            RpcId(id, nameof(Hint), L.Msg("Loot_ToolHint"));
            return;
        }
        else if (Crop.FromSeeds(item) != null && G.Farm.PlantFromBag(id, item)) return;
        else if (item == "sprinkler")
        {
            if (!G.Farm.PlaceSprinkler(id)) RpcId(id, nameof(Hint), L.Msg("Loot_SprinklerHint"));
            return;
        }
        else if (item == "fertilizer")
        {
            if (!G.Farm.Fertilize(id)) RpcId(id, nameof(Hint), L.Msg("Loot_FertilizerHint"));
            return;
        }
        else if (def.Slot == "farm")
        {
            RpcId(id, nameof(Hint), L.Msg("Loot_BuildHint"));
            return;
        }
        else if (Band.Is(item))
        {
            G.Band.Play(id, item);
            return;
        }
        else if (item == Hangout.Rocket)
        {
            if (!G.Hangout.Launch(id)) RpcId(id, nameof(Hint), L.Msg("Firework_Outdoors"));
            return;
        }
        else if (G.Villagers.TryGift(id, item)) return; // next to a villager: any item from the bag is a gift
        else if (Crop.FromSeeds(item) != null)
        {
            RpcId(id, nameof(Hint), L.Msg("Loot_SeedsHint"));
            return;
        }
        else if (def.Slot is "wallpaper" or "floor")
        {
            RpcId(id, nameof(Hint), L.Msg("Loot_DecorHint"));
            return;
        }
        else if (def.Slot == "furniture")
        {
            if (G.Home.Place(id, item)) AddItem(id, item, -1);
            else RpcId(id, nameof(Hint), L.Msg("Loot_FurnitureHint"));
            return;
        }
        else if (def.Slot != "")
        {
            if (gear.TryGetValue(def.Slot, out var old)) AddItem(id, old, 1);
            gear[def.Slot] = item;
            AddItem(id, item, -1);
        }
        else if (def.Heal > 0)
        {
            AddItem(id, item, -1);
            G.HealPlayer(id, def.Heal);
            if (def.BuffSecs > 0) Rpc(nameof(SetBuff), id, def.BuffDmg, def.BuffSpeed, def.BuffSecs);
            foreach (var f in G.Hangout.Picnic(id, item)) // friends on the same picnic blanket get a share
            {
                G.HealPlayer(f, def.Heal / 2);
                if (def.BuffSecs > 0) Rpc(nameof(SetBuff), f, def.BuffDmg, def.BuffSpeed, def.BuffSecs);
            }
            return;
        }
        else return; // materials do nothing on their own (crafting comes later)

        Rpc(nameof(SetGear), id, gear.Keys.ToArray(), gear.Values.ToArray());
        G.ClampHp(id);
    }
}
