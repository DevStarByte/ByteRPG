using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Opt-in relationships between players, in two steps, each needing a special item given to someone next to you:
/// a Bouquet makes you sweethearts (♡), then a Promise Pendant (sweethearts only) gets you married (♥).
/// The other player always chooses; nothing happens without a yes. Married players share one house.
/// Kept by character name on the host and saved with the world.
/// Villagers with Romance in the story file can be courted too: a Bouquet at 8 hearts, a Promise Pendant at 10. They
/// answer at once, and stand in the same lists as "npc:<id>". A villager spouse helps out some mornings.
public partial class Marriage : CanvasLayer
{
    public const float Range = 3.5f;
    public readonly Dictionary<string, string> Spouses = new(); // everyone: name -> partner (both directions)
    public readonly Dictionary<string, string> Sweethearts = new(); // everyone: name -> sweetheart (both directions)
    readonly Dictionary<long, (long From, string Item)> _offers = new(); // host: target peer -> offer
    long _from;
    string _item = "";
    PanelContainer _popup = null!;
    Label _question = null!;
    StickerTab _tab = null!;
    Button _yes = null!;
    Game G => GetParent<Game>();

    public const string NpcMark = "npc:";
    public static bool IsNpc(string partner) => partner.StartsWith(NpcMark);

    /// A partner's name for messages: a player's name, or the villager's.
    public static string NameOf(string partner) => IsNpc(partner) ? Story.Data.Npc(partner[NpcMark.Length..]).Name : partner;

    public string? SpouseOf(string name) => Spouses.GetValueOrDefault(name);
    public string? SweetheartOf(string name) => Sweethearts.GetValueOrDefault(name);

    public override void _Ready()
    {
        _popup = new PanelContainer
            { Visible = false, Theme = Ui.Cute(10) };
        Ui.Window(_popup, Ui.Paper);
        AddChild(_popup);
        _tab = StickerTab.For(_popup, "", Ui.Bubblegum);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 4);
        _popup.AddChild(col);
        col.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
        _question = new Label
            { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(200, 0) };
        col.AddChild(_question);
        var row = new HBoxContainer();
        col.AddChild(row);
        _yes = new Button { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _yes.Pressed += () => Answer(true);
        if (Multiplayer.IsServer()) G.Sky.DayStarted += _ => CallDeferred(MethodName.SpouseMorning); // after the farm's own morning
        var no = new Button { Text = L.T("Marry_NotNow"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        no.Pressed += () => Answer(false);
        row.AddChild(_yes);
        row.AddChild(no);
    }

    long Sender()
    {
        var id = Multiplayer.GetRemoteSenderId();
        return id == 0 ? 1 : id;
    }

    Player? P(long id) => G.Players.GetNodeOrNull<Player>(id.ToString());

    /// Host: someone used a Bouquet or Promise Pendant from their bag.
    public void Offer(long from, string item)
    {
        if (!G.Roster.TryGetValue(from, out var me) || P(from) is not { } p) return;
        var target = G.Players.GetChildren().OfType<Player>()
            .Where(o => o != p && o.GlobalPosition.DistanceTo(p.GlobalPosition) < Range)
            .OrderBy(o => o.GlobalPosition.DistanceTo(p.GlobalPosition)).FirstOrDefault();
        if (target == null && G.Story.NearestNpc(p.GlobalPosition) is { } npc)
        {
            OfferNpc(from, me.Name, npc, item);
            return;
        }

        var why =
            SpouseOf(me.Name) != null
                ? L.Msg("Marry_AlreadyMarried")
                :
                target == null
                    ? L.Msg("Marry_StandNext")
                    :
                    SpouseOf(target.PlayerName) != null
                        ? L.Msg("Marry_TargetMarried", target.PlayerName)
                        :
                        item == "bouquet" && SweetheartOf(me.Name) is { } s1
                            ? (s1 == target.PlayerName
                                ? L.Msg("Marry_AlreadySweethearts")
                                : L.Msg("Marry_AlreadySweetheartsWith", NameOf(s1)))
                            :
                            item == "bouquet" && SweetheartOf(target.PlayerName) != null
                                ?
                                L.Msg("Marry_TargetHasSweetheart", target.PlayerName)
                                :
                                item == "pendant" && SweetheartOf(me.Name) != target.PlayerName
                                    ? L.Msg("Marry_BouquetFirst", target.PlayerName)
                                    :
                                    null;
        if (why != null)
        {
            Tell(from, why);
            return;
        }

        _offers[target!.PeerId] = (from, item);
        RpcId(target.PeerId, nameof(Ask), from, me.Name, item);
        Tell(from,
            item == "bouquet"
                ? L.Msg("Marry_GaveBouquet", target.PlayerName)
                : L.Msg("Marry_OfferedPendant", target.PlayerName));
    }

    void Tell(long id, string text) => RpcId(id, nameof(Note), text);

    /// Host: a Bouquet or Promise Pendant given to the villager next to you. They decide right away.
    void OfferNpc(long from, string me, string npcId, string item)
    {
        var n = Story.Data.Npc(npcId);
        var key = NpcMark + npcId;
        var hearts = Villagers.Hearts(G.Story.Vars, npcId);
        var mine = SweetheartOf(me) == key;
        var why =
            SpouseOf(me) != null ? L.Msg("Marry_AlreadyMarried")
            : !n.Romance ? L.Msg("Marry_NpcFriends", n.Name)
            : SpouseOf(key) != null || (SweetheartOf(key) is { } s && s != me) ? L.Msg("Marry_NpcTaken", n.Name)
            : item == "bouquet"
                ? (mine ? L.Msg("Marry_AlreadySweethearts")
                    : SweetheartOf(me) is { } other ? L.Msg("Marry_AlreadySweetheartsWith", NameOf(other))
                    : hearts < Villagers.RomanceCap ? L.Msg("Marry_NpcNotYet", n.Name, Villagers.RomanceCap) : null)
            : !mine ? L.Msg("Marry_BouquetFirst", n.Name)
            : hearts < Villagers.MaxHearts ? L.Msg("Marry_NpcNotYet", n.Name, Villagers.MaxHearts) : null;
        if (why != null)
        {
            Tell(from, why);
            return;
        }

        G.Loot.AddItem(from, item, -1);
        if (item == "bouquet")
        {
            G.Story.Vars[$"dating_{npcId}"] = 1;
            G.Story.PushVars();
            Rpc(nameof(SetPair), "sweet", me, key);
            Rpc(nameof(Celebrate), from, from, L.Msg("Marry_NpcSweethearts", me, n.Name), 1);
            GD.Print($"dating: {me} + {npcId}");
            return;
        }

        G.Story.Vars[$"married_{npcId}"] = 1;
        G.Story.PushVars();
        Rpc(nameof(SetPair), "sweet", me, "");
        Rpc(nameof(SetPair), "spouse", me, key);
        G.Wedding.Start(from, 0, npcId, L.Msg("Marry_NpcMarried", me, n.Name)); // "just married" comes at the kiss
        G.Pets.Recheck(from);
        G.Mail.Send(me, "spouse_wedding", npcId, n.Loves?.FirstOrDefault(i => ItemDef.Get(i) is { Value: > 0 }) ?? "");
        GD.Print($"married: {me} + {npcId}");
    }

    public static readonly string[] Breakfasts = { "omelet", "pancakes", "pie", "soup", "salad" };
    readonly RandomNumberGenerator _rng = new();

    /// Host, mornings: each villager spouse may water the farm (not on rainy days, the rain does that) or leave
    /// breakfast in the mailbox.
    void SpouseMorning()
    {
        foreach (var (player, partner) in Spouses.Where(x => !IsNpc(x.Key) && IsNpc(x.Value)).ToList())
        {
            var npcId = partner[NpcMark.Length..];
            var roll = _rng.Randf();
            if (roll < 0.4f && !G.Sky.Raining && G.Farm.WaterEverything() > 0)
                Rpc(nameof(Note), L.Msg("Marry_SpouseWatered", Story.Data.Npc(npcId).Name));
            else if (roll < 0.75f)
                G.Mail.Send(player, "spouse_breakfast", npcId, Breakfasts[_rng.RandiRange(0, Breakfasts.Length - 1)]);
            GD.Print($"spouse morning: {npcId} for {player}, roll {roll:0.00}");
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Note(string text)
    {
        G.Chat.Add(text, Ui.Bubblegum.Lightened(0.2f));
        GD.Print($"note: {L.Show(text)}");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Ask(long from, string name, string item)
    {
        (_from, _item) = (from, item);
        _tab.Text = item == "bouquet" ? L.T("Marry_BouquetTab") : L.T("Marry_ProposalTab");
        _question.Text = item == "bouquet"
            ? L.T("Marry_BouquetAsk", name)
            : L.T("Marry_PendantAsk", name);
        _yes.Text = item == "bouquet" ? L.T("Marry_Yes") : L.T("Marry_SayYes");
        _popup.Visible = true;
        Ui.Place(_popup, Control.LayoutPreset.Center);
        Ui.FocusFirst(_popup);
    }

    public void Answer(bool yes)
    {
        _popup.Visible = false;
        if (_from != 0) RpcId(1, nameof(Reply), _from, _item, yes);
        _from = 0;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Reply(long from, string item, bool yes)
    {
        var me = Sender();
        if (!Multiplayer.IsServer() || !_offers.Remove(me, out var offer) || offer.From != from ||
            offer.Item != item) return;
        if (!G.Roster.TryGetValue(from, out var a) || !G.Roster.TryGetValue(me, out var b) ||
            G.Loot.Count(from, item) <= 0) return;
        if (!yes)
        {
            Tell(from, L.Msg("Marry_SaidNotNow", b.Name));
            return;
        }

        G.Loot.AddItem(from, item, -1);
        if (item == "bouquet")
        {
            if (SweetheartOf(a.Name) != null || SweetheartOf(b.Name) != null) return;
            Rpc(nameof(SetPair), "sweet", a.Name, b.Name);
            Rpc(nameof(Celebrate), from, me, L.Msg("Marry_Sweethearts", a.Name, b.Name), 1);
            return;
        }

        if (SpouseOf(a.Name) != null || SpouseOf(b.Name) != null || SweetheartOf(a.Name) != b.Name) return;
        G.Houses.MergeForWedding(a.Name, b.Name, me);
        Rpc(nameof(SetPair), "sweet", a.Name, "");
        Rpc(nameof(SetPair), "spouse", a.Name, b.Name);
        G.Wedding.Start(from, me, "", L.Msg("Marry_Married", a.Name, b.Name));
        G.Pets.Recheck(from);
        G.Pets.Recheck(me);
        GD.Print($"married: {a.Name} + {b.Name}");
    }

    /// kind "spouse" or "sweet"; b == "" removes a's pair.
    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SetPair(string kind, string a, string b)
    {
        var d = kind == "spouse" ? Spouses : Sweethearts;
        if (b == "")
        {
            if (d.Remove(a, out var old)) d.Remove(old);
        }
        else
        {
            d[a] = b;
            d[b] = a;
        }

        foreach (var p in G.Players.GetChildren().OfType<Player>()) RefreshTag(p);
        GD.Print(
            $"{kind}: {string.Join(", ", d.Select(x => $"{x.Key}->{x.Value}"))}; my house: {G.Houses.Mine?.ToString() ?? "none"}");
    }

    public void RefreshTag(Player p) =>
        p.RefreshTag(SpouseOf(p.PlayerName) != null ? "♥" : SweetheartOf(p.PlayerName) != null ? "♡" : "");

    /// Host: the kiss at the wedding (Wedding): the "just married" line, bells and stars for everyone.
    public void Cheer(long a, long b, string text) => Rpc(nameof(Celebrate), a, b, text, 4);

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Celebrate(long a, long b, string text, int bursts)
    {
        G.Chat.Add(text, Ui.Bubblegum);
        Audio.Play(bursts > 1 ? "wedding" : "revive");
        if (Multiplayer.GetUniqueId() is var me && (me == a || me == b)) G.Scrapbook.Add(text);
        GD.Print(L.Show(text));
        foreach (var p in new[] { P(a), P(b) }.OfType<Player>())
        {
            for (var i = 0; i < bursts; i++)
                Fx.Stars(G, p.GlobalPosition + new Vector3(Mathf.Cos(i * 1.6f), 1.2f, Mathf.Sin(i * 1.6f)),
                    i % 2 == 0 ? Toon.Pink : Toon.Butter);
            p.Say("<3");
        }
    }

    /// Local: "Separate" at the mailbox (ends a marriage or a sweetheart pair).
    public void RequestSeparate() => RpcId(1, nameof(Separate));

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Separate()
    {
        if (!Multiplayer.IsServer() || !G.Roster.TryGetValue(Sender(), out var r)) return;
        var partner = SpouseOf(r.Name) ?? SweetheartOf(r.Name);
        if (partner == null) return;
        if (IsNpc(partner))
        {
            // a villager takes it hard: back to good friends, and the courting starts over
            var npcId = partner[NpcMark.Length..];
            G.Story.Vars.Remove($"dating_{npcId}");
            G.Story.Vars.Remove($"married_{npcId}");
            G.Story.Vars[$"hearts_{npcId}"] = Mathf.Min(Villagers.Hearts(G.Story.Vars, npcId), 5);
            G.Story.PushVars();
        }
        else if (SpouseOf(r.Name) != null) G.Houses.SplitAfterSeparation(r.Name, partner);
        Rpc(nameof(SetPair), "spouse", r.Name, "");
        Rpc(nameof(SetPair), "sweet", r.Name, "");
        Rpc(nameof(Note), L.Msg("Marry_Separated", r.Name, NameOf(partner)));
    }

    /// Host: send pairs to everyone (joiners, world load).
    public void SyncAll()
    {
        foreach (var (kind, d) in new[] { ("spouse", Spouses), ("sweet", Sweethearts) })
        foreach (var (a, b) in d.Where(x => string.CompareOrdinal(x.Key, x.Value) < 0))
            Rpc(nameof(SetPair), kind, a, b);
    }

    public void Import(Dictionary<string, string> spouses, Dictionary<string, string> sweethearts)
    {
        foreach (var (a, b) in spouses) Spouses[a] = b;
        foreach (var (a, b) in sweethearts) Sweethearts[a] = b;
    }
}
