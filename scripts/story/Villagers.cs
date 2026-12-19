using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Everyday life with the townsfolk, on top of the story: one gift per villager per day (loved, liked, disliked
/// items from data/story/slice.json), hearts (story vars "hearts_<npc>", 0..10, shared by the whole world),
/// birthdays, a fresh line of small talk every day, the good-morning message, and the collection board.
/// The host decides everything.
public partial class Villagers : Node
{
    public const int MaxHearts = 10, DonationReward = 25;
    public const float ChatRange = 4.5f;
    readonly HashSet<string> _gifted = new(); // host: "player|npc" gifted today
    public readonly Dictionary<string, string> Museum = new(); // everyone: item -> donor
    readonly HashSet<string> _greeted = new(); // local: "day|npc" small talk shown
    double _greetT;
    Game G => GetParent<Game>();

    /// Everything the collection board takes: every fish but the boot, every crop, crystal shards, every bug, fossil, shell and valley find.
    public static readonly string[] Collectibles = Fishing.Catches.Select(c => c.Item).Where(i => i != "boot")
        .Concat(Crop.All.Select(c => c.Id)).Append("crystal")
        .Concat(Finds.Bugs.Select(b => b.Item)).Concat(Finds.Fossils).Concat(Finds.Daily.Values.SelectMany(d => d)).ToArray();

    public override void _Ready()
    {
        if (Multiplayer.IsServer()) G.Sky.DayStarted += _ => Morning();
    }

    public static int Hearts(IReadOnlyDictionary<string, int> vars, string npc) =>
        vars.TryGetValue($"hearts_{npc}", out var h) ? h : 0;

    public const int RomanceCap = 8;

    /// The most hearts gifts and favors can reach: a villager you can date stops at 8 until someone dates them.
    /// Never lower than what they already have.
    public static int Cap(IReadOnlyDictionary<string, int> vars, string npc) =>
        Mathf.Max(Hearts(vars, npc), Story.Data.Npc(npc).Romance && !vars.ContainsKey($"dating_{npc}") ? RomanceCap : MaxHearts);

    static bool Birthday(NpcDef n, int dayCount) => n.Birthday is { Length: 2 } b &&
                                                    b[0] == Calendar.Season(dayCount) && b[1] == Calendar.Day(dayCount);

    // ---------- gifts ----------

    /// Host: called when a player clicks an item in their bag. Returns false if no villager is close enough.
    public bool TryGift(long id, string item)
    {
        if (G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p ||
            G.Story.NearestNpc(p.GlobalPosition) is not { } npcId) return false;
        if (G.Quests.TryHandIn(id, npcId, item) || G.Events.TryReturn(id, npcId, item)) return true; // not a gift
        if (item.StartsWith("lost_")) return true; // someone else's lost thing: keep it
        var npc = Story.Data.Npc(npcId);
        var name = G.Roster[id].Name;
        if (!_gifted.Add($"{name}|{npcId}"))
        {
            RpcId(id, nameof(Note), L.Msg("Gift_Already", npc.Name));
            return true;
        }

        G.Loot.AddItem(id, item, -1);
        var plain = Crop.Plain(item);
        var tier = npc.Loves?.Contains(plain) == true ? 3 :
            npc.Likes?.Contains(plain) == true ? 2 :
            npc.Dislikes?.Contains(plain) == true ? -1 : 1;
        if (plain != item && tier is 1 or 2) tier++; // a silver or gold crop is a nicer present
        var bday = Birthday(npc, G.Sky.DayCount);
        var change = bday && tier > 0 ? tier * 2 : tier;
        var before = Hearts(G.Story.Vars, npcId);
        var hearts = Mathf.Clamp(before + change, 0, Cap(G.Story.Vars, npcId));
        G.Story.Vars[$"hearts_{npcId}"] = hearts;
        G.Mail.HeartsChanged(id, npcId, before, hearts);
        if (hearts >= MaxHearts && npc.Thanks is { } thanks && ItemDef.Get(thanks) != null &&
            !G.Story.Vars.ContainsKey($"thanked_{npcId}"))
        {
            G.Story.Vars[$"thanked_{npcId}"] = 1;
            G.Loot.AddItem(id, thanks, 1);
            Rpc(nameof(Thanked), npcId, thanks);
        }

        G.Story.PushVars();
        G.Quests.Check();
        if (tier > 0) G.Pets.Count(id, "gift"); // a disliked gift doesn't win anyone over
        Rpc(nameof(Gifted), npcId, name, item, tier, bday, hearts);
        GD.Print($"gift {item} to {npcId} by {name}: tier {tier}, hearts {hearts}");
        Did("gift");
        return true;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Gifted(string npcId, string from, string item, int tier, bool birthday, int hearts)
    {
        var npc = Story.Data.Npc(npcId);
        var line = tier switch
        {
            3 => L.T("Gift_Love"),
            2 => L.T("Gift_Like"),
            -1 => L.T("Gift_Dislike"),
            _ => L.T("Gift_Neutral"),
        };
        if (birthday && tier > 0) line = L.T("Gift_Birthday") + line;
        Bubble(npcId, line);
        G.Chat.Add(L.T("Gift_Chat", from, npc.Name, ItemDef.Get(item)?.Name, line, hearts, MaxHearts),
            tier > 0 ? Toon.Pink : Toon.Ink.Lightened(0.5f));
        if (G.Story.Npcs.TryGetValue(npcId, out var spot))
        {
            if (tier > 0) Fx.Number(G, spot.GlobalPosition + Vector3.Up * 2.2f, tier >= 3 ? "<3 <3" : "<3", Toon.Pink);
            Audio.PlayAt(spot.GlobalPosition, tier > 0 ? "gift" : "hurt", tier > 0 ? 0 : -6);
            if (tier >= 3 && spot is NpcSpot npcSpot) npcSpot.Hop();
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Thanked(string npcId, string item)
    {
        var npc = Story.Data.Npc(npcId);
        G.Chat.Add(L.T("Gift_BestFriend", npc.Name, ItemDef.Get(item)?.Name), Toon.Butter);
        Audio.Play("levelup");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Note(string text) => G.Chat.Add(text, Toon.Ink.Lightened(0.5f));

    /// A speech bubble above a villager (everyone sees it, but it's local and short-lived).
    void Bubble(string npcId, string text)
    {
        if (G.Story.Npcs.TryGetValue(npcId, out var spot)) Bubble(spot, text);
    }

    /// A speech bubble above any character (a house visitor too).
    public static void Bubble(Node3D spot, string text)
    {
        var l = new Label3D
        {
            // bottom-anchored so wrapped lines grow up, away from the name tag at 1.75
            Text = FirstSentence(text), Position = Vector3.Up * 2.0f, VerticalAlignment = VerticalAlignment.Bottom,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 18,
            OutlineSize = 6, PixelSize = 0.01f, Modulate = Colors.White, OutlineModulate = Toon.Ink, NoDepthTest = true,
            Width = 420, AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        foreach (var old in spot.GetChildren().Where(c => c.HasMeta("bubble"))) old.QueueFree();
        l.SetMeta("bubble", true);
        spot.AddChild(l);
        spot.GetTree().CreateTimer(5).Timeout += () =>
        {
            if (IsInstanceValid(l)) l.QueueFree();
        };
    }

    /// A bubble is a quick glance: only the first sentence ("Hi. How are you?" -> "Hi."), closing quotes kept.
    static string FirstSentence(string text) =>
        System.Text.RegularExpressions.Regex.Match(text, @"^.+?[.!?…][""“”»«']*(?=\s|$)").Value is { Length: > 0 } s ? s : text;

    readonly Dictionary<string, string> _seenLook = new(); // local: npc -> the hat, outfit and accessory they last saw on you

    /// Instead of small talk, a villager may notice something: a new look since they last saw you (this session), or
    /// the rain on some days.
    static string LookKey(Player me) => $"{me.Look.Hat}|{me.Look.Outfit}|{me.Look.OutfitColor}|{me.Look.Accessory}";

    string? Noticed(string npcId, Player me)
    {
        var look = LookKey(me);
        var changed = _seenLook.TryGetValue(npcId, out var was) && was != look;
        _seenLook[npcId] = look;
        var seed = G.Sky.DayCount * 3 + npcId.Sum(c => c);
        if (changed) return L.T($"Villager_NewLook_{seed % 3}");
        if (G.Sky.Raining && seed % 2 == 0) return L.T($"Villager_Rain_{seed / 2 % 3}");
        return null;
    }

    /// Today's small-talk line (Daily_<npc>_<n> in the .resx, else the English line from the story file). Some days
    /// it's about what someone did yesterday instead: always when the villager cares about it (Yesterday_<what>_<npc>),
    /// otherwise about every other day (Yesterday_<what>).
    string DailyLine(string npcId, string[] lines)
    {
        var seed = G.Sky.DayCount * 7 + npcId.Sum(c => c);
        var did = Activities.Where(w => G.Story.Vars.GetValueOrDefault($"yesterday_{w}") > 0).ToList();
        if (did.Select(w => L.Or($"Yesterday_{w}_{npcId}", "")).FirstOrDefault(l => l.Length > 0) is { } mine) return mine;
        if (did.Count > 0 && seed % 2 == 0) return L.T($"Yesterday_{did[seed / 2 % did.Count]}");
        var i = seed % lines.Length;
        return L.Or($"Daily_{npcId}_{i}", lines[i]);
    }

    // ---------- yesterday ----------

    /// What villagers notice (each has a Yesterday_<what> line).
    public static readonly string[] Activities =
        { "fish", "harvest", "donate", "sold", "project", "slime", "mine", "request", "crafted", "gift" };

    /// Host: someone did this today; tomorrow villagers may mention it (story var did_<what>, then yesterday_<what>).
    public void Did(string what)
    {
        if (Multiplayer.IsServer()) G.Story.Vars[$"did_{what}"] = 1;
    }

    /// Host, each morning: today's doings become yesterday's (sent with the next PushVars).
    void Remember()
    {
        foreach (var w in Activities)
        {
            G.Story.Vars[$"yesterday_{w}"] = G.Story.Vars.GetValueOrDefault($"did_{w}");
            G.Story.Vars.Remove($"did_{w}");
        }
    }

    // ---------- days ----------

    /// Host: new day. Gifts reset; tell everyone the date, the weather and whose birthday it is.
    void Morning()
    {
        _gifted.Clear();
        Remember();
        MoveIns();
        if (TownRating.Check(G) is var stars and > 0) Rpc(nameof(TownStar), stars);
        G.Story.PushVars();
        CallDeferred(MethodName.Summary); // after every other morning job (merchant, crops, machines) has run
        var bdays = G.Story.Residents.Where(n => Birthday(n, G.Sky.DayCount)).Select(n => n.Name).ToArray();
        Rpc(nameof(GoodMorning), G.Sky.DayCount, G.Sky.Weather, bdays);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void TownStar(int stars)
    {
        G.Chat.Add(L.T("Town_Rating_Up", stars), Toon.Butter);
        Audio.Play("fanfare");
    }

    /// Host: one line of what's new today, so every morning has a reason to go out.
    void Summary()
    {
        var d = G.Sky.DayCount;
        Rpc(nameof(Today), Festivals.Today(d), Events.MerchantHere(G), G.Makers.ReadyCount(), G.Farm.RipeCount());
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Today(bool festival, bool merchant, int makers, int ripe)
    {
        var parts = new List<string>();
        if (festival) parts.Add(L.T("Today_Festival", L.T("Festival_" + G.Sky.Season)));
        if (merchant) parts.Add(L.T("Today_Merchant"));
        if (makers > 0) parts.Add(L.T("Today_Makers", makers));
        if (ripe > 0) parts.Add(L.T("Today_Ripe", ripe));
        parts.Add(L.T("Today_Requests"));
        G.Chat.Add(L.T("Today_Line", string.Join(" · ", parts)), Toon.Butter.Darkened(0.1f));
        if (Calendar.Weekday(G.Sky.DayCount) == 0) // Mondays: how the town is doing, and what would raise it
        {
            var r = TownRating.Of(G.Story.Vars, G.Story.Residents);
            G.Chat.Add(L.T("Town_Rating_Line", TownRating.Stars(G.Story.Vars), $"{r.Built}/{r.Projects}",
                $"{r.Friends}/{r.Residents}", $"{r.Collected}/{r.Collection}"), Toon.Mint.Darkened(0.2f));
        }
        GD.Print($"today: festival {festival}, merchant {merchant}, makers {makers}, ripe {ripe}");
    }

    /// Host, each morning: a newcomer whose town project is finished moves in, and writes everyone a hello.
    void MoveIns()
    {
        var arrived = Story.Data.Npcs.Where(n =>
            n.MovesIn != null && !Story.Here(G.Story.Vars, n) && Projects.Built(G.Story.Vars, n.MovesIn)).ToList();
        if (arrived.Count == 0) return;
        foreach (var n in arrived)
        {
            G.Story.Vars[$"resident_{n.Id}"] = 1;
            G.Mail.SendAll("movein", n.Id, n.Loves?.FirstOrDefault(i => ItemDef.Get(i) is { Value: > 0 }) ?? "", 1);
            GD.Print($"moved in: {n.Id}");
        }

        G.Story.PushVars();
        Rpc(nameof(MovedIn), arrived.Select(n => n.Id).ToArray());
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void MovedIn(string[] ids)
    {
        foreach (var id in ids) G.Chat.Add(L.T("Villager_MovedIn", Story.Data.Npc(id).Name), Toon.Mint.Darkened(0.1f));
        Audio.Play("fanfare");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void GoodMorning(int dayCount, int weather, string[] birthdays)
    {
        var newSeason = Calendar.Day(dayCount) == 1;
        G.Chat.Add(
            L.T("Villager_Morning", Calendar.Date(dayCount),
                weather == 0 ? L.T("Weather_Sunny") : Sky.WeatherNames[weather]),
            Calendar.SeasonColors[Calendar.Season(dayCount)].Lightened(0.2f));
        if (newSeason)
            G.Chat.Add(L.T("Villager_NewSeason", L.Season(Calendar.Season(dayCount))),
                Calendar.SeasonColors[Calendar.Season(dayCount)]);
        foreach (var b in birthdays) G.Chat.Add(L.T("Villager_Birthday", b), Toon.Pink);
        Audio.Play("morning");
    }

    /// Local: walking up to a villager shows their small talk for today, once.
    public override void _Process(double delta)
    {
        if ((_greetT += delta) < 0.5) return;
        _greetT = 0;
        if (G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString()) is not { } me) return;
        foreach (var (id, spot) in G.Story.Npcs)
        {
            if (!G.Story.Here(id) || !spot.Visible || spot.GlobalPosition.DistanceTo(me.GlobalPosition) > ChatRange) continue;
            if (Story.Data.Npc(id).Daily is not { Length: > 0 } lines ||
                !_greeted.Add($"{G.Sky.DayCount}|{id}|{LookKey(me)}")) continue; // a new look gets noticed the same day
            var npc = Story.Data.Npc(id);
            var line = Birthday(npc, G.Sky.DayCount) ? L.T("Villager_MyBirthday") : Noticed(id, me) ?? DailyLine(id, lines);
            Bubble(id, line);
            Audio.PlayAt(spot.GlobalPosition, "blip", -4);
            GD.Print($"small talk {id}: {line}");
        }
    }

    // ---------- collection board ----------

    public void RequestDonate(string item) => RpcId(1, nameof(Donate), item);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Donate(string item)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        if (G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p ||
            Shop.Near(GetTree(), "museum", p.GlobalPosition) == null) return;
        if (!Collectibles.Contains(item) || Museum.ContainsKey(item) || G.Loot.Count(id, item) <= 0) return;
        G.Loot.AddItem(id, item, -1);
        G.Loot.AddItem(id, "coin", DonationReward);
        var name = G.Roster[id].Name;
        Rpc(nameof(Donated), item, name);
        G.Story.Set("museum_count", Museum.Count);
        if (Museum.Count == Collectibles.Length) G.Story.Set("museum_complete", 1);
        GD.Print($"donated {item} by {name} ({Museum.Count}/{Collectibles.Length})");
        G.Pets.Count(id, "donate");
        Did("donate");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Donated(string item, string by)
    {
        Museum[item] = by;
        G.Chat.Add(
            L.T("Museum_Donated", by, ItemDef.Get(item)?.Name, Museum.Count, Collectibles.Length, DonationReward),
            Toon.Lilac.Lightened(0.3f));
        if (Museum.Count == Collectibles.Length) G.Chat.Add(L.T("Museum_Complete"), Toon.Butter);
        Audio.Play(Museum.Count == Collectibles.Length ? "fanfare" : "donate");
        MuseumChanged?.Invoke();
    }

    public System.Action? MuseumChanged;

    /// Host: send the whole collection (world load, joins).
    public void Push() => Rpc(nameof(SetMuseum), Museum.Keys.ToArray(), Museum.Values.ToArray());

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SetMuseum(string[] items, string[] donors)
    {
        Museum.Clear();
        for (var i = 0; i < items.Length; i++) Museum[items[i]] = donors[i];
        MuseumChanged?.Invoke();
    }

    public void Import(Dictionary<string, string> museum)
    {
        foreach (var (k, v) in museum.Where(m => Collectibles.Contains(m.Key))) Museum[k] = v;
    }
}