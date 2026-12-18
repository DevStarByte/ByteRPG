using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Letters from the villagers, read at the town mailbox. The host keeps everyone's mail by player name (saved with
/// the world), so letters wait for players who aren't here. A letter is "key|from|item|n": the text is Mail_<key>
/// in the .resx ({0} = sender, {1} = item, {2} = how many), from is a villager id or "town", and the gift is
/// optional. Letters come for a first visit, hearts milestones, festivals, quests, lost things, and now and then
/// just to say hello. A "recipe" letter carries a recipe id with n = 0: taking it writes the dish into your recipe book.
public partial class Mail : Node
{
    readonly Dictionary<string, List<string>> _box = new(); // host: player name -> letters
    List<string> _mine = new(); // local: my letters
    readonly RandomNumberGenerator _rng = new();
    readonly HashSet<long> _tell = new(); // host: who gets a "you've got mail" at the end of this frame
    Game G => GetParent<Game>();

    public int Unread => _mine.Count;

    public override void _Ready()
    {
        if (Multiplayer.IsServer()) G.Sky.DayStarted += _ => Morning();
    }

    // ---------- sending (host) ----------

    public void Send(string name, string key, string from, string item = "", int n = 1)
    {
        var box = _box.TryGetValue(name, out var b) ? b : _box[name] = new();
        if (box.Count >= 30) box.RemoveAt(0); // a full mailbox drops the oldest letter
        box.Add($"{key}|{from}|{item}|{n}");
        if (G.Roster.FirstOrDefault(r => r.Value.Name == name).Key is var id and > 0) Tell(id);
    }

    /// Several letters at once (a new game, a busy morning) make one message, not one each.
    void Tell(long id)
    {
        if (_tell.Count == 0) CallDeferred(MethodName.TellAll);
        _tell.Add(id);
    }

    void TellAll()
    {
        foreach (var id in _tell.Where(G.Roster.ContainsKey))
        {
            SendBox(id);
            RpcId(id, nameof(YouGotMail), _box.GetValueOrDefault(G.Roster[id].Name)?.Count ?? 0);
        }

        _tell.Clear();
    }

    /// To everyone who is here right now.
    public void SendAll(string key, string from, string item = "", int n = 1)
    {
        foreach (var r in G.Roster.Values.ToList()) Send(r.Name, key, from, item, n);
    }

    /// Host: a player joined. A first visit gets a welcome letter with some seeds.
    public void Joined(long id)
    {
        var name = G.Roster[id].Name;
        if (!G.Story.Vars.ContainsKey($"welcomed_{name}"))
        {
            G.Story.Vars[$"welcomed_{name}"] = 1;
            var seeds = Crop.All.FirstOrDefault(c => c.Season == G.Sky.Season)?.Seeds ?? "";
            Send(name, "welcome", "mira", seeds, 5);
        }

        RecipeLetters(id);
        SendBox(id);
        if (_box.GetValueOrDefault(name)?.Count > 0) Tell(id);
    }

    /// Host: each villager at Recipe.BookHearts or more writes their recipe to everyone who hasn't had it yet.
    public void RecipeLetters(long id)
    {
        var name = G.Roster[id].Name;
        foreach (var r in Recipe.Book.Where(r => Villagers.Hearts(G.Story.Vars, r.Teacher) >= Recipe.BookHearts && !Recipe.Knows(G.Pets.StatsOf(id), r)))
            if (G.Story.Vars.TryAdd($"mail_recipe_{r.Id}_{name}", 1))
                Send(name, "recipe", r.Teacher, r.Id, 0);
    }

    /// Host: a villager's hearts went from before to after (gifts, requests): milestone letters with a present.
    public void HeartsChanged(long id, string npcId, int before, int after)
    {
        var npc = Story.Data.Npc(npcId);
        foreach (var (at, key) in new[] { (4, "hearts4"), (7, "hearts7") })
            if (before < at && after >= at && G.Story.Vars.TryAdd($"mail_{key}_{npcId}", 1))
            {
                var gift = (at == 4 ? npc.Likes : npc.Loves)?.FirstOrDefault(i => ItemDef.Get(i) != null) ?? "";
                Send(G.Roster[id].Name, key, npcId, gift, 1);
            }
    }

    /// Host: morning. Now and then a villager who likes you writes just to say hello.
    void Morning()
    {
        foreach (var id in G.Roster.Keys.ToList()) RecipeLetters(id);
        foreach (var r in G.Roster.Values.ToList())
        {
            if (_rng.Randf() > 0.2f) continue;
            var friends = G.Story.Residents.Where(n => Villagers.Hearts(G.Story.Vars, n.Id) >= 3).ToList();
            if (friends.Count == 0) continue;
            var npc = friends[_rng.RandiRange(0, friends.Count - 1)];
            var gifts = (npc.Likes ?? System.Array.Empty<string>()).Where(i => ItemDef.Get(i) is { Value: > 0 }).ToList();
            Send(r.Name, "hello", npc.Id, gifts.Count > 0 ? gifts[_rng.RandiRange(0, gifts.Count - 1)] : "", 1);
        }
    }

    void SendBox(long id) => RpcId(id, nameof(SetMail), (_box.GetValueOrDefault(G.Roster[id].Name) ?? new()).ToArray());

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SetMail(string[] letters)
    {
        _mine = letters.ToList();
        G.List.Refresh();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void YouGotMail(int n)
    {
        G.Chat.Add(L.T("Mail_YouGot", n), Toon.Sky.Darkened(0.1f));
        Audio.Play("blip");
    }

    // ---------- reading ----------

    public static Node3D? BoxNear(SceneTree tree, Vector3 at) => Shop.Near(tree, "mailbox", at);

    static string From(string from) => from == "town" ? L.T("Mail_FromTown") : from.StartsWith('@') ? from[1..] : Story.Data.Npc(from).Name;

    /// A letter's text in my language.
    public static string Text(string letter)
    {
        var p = letter.Split('|');
        if (p.Length < 4) return letter;
        var item = ItemDef.Get(p[2])?.Name ?? "";
        return L.T("Mail_" + p[0], From(p[1]), item, p[3]);
    }

    public void OpenMenu() => G.List.Open("mail", L.T("Mail_Title"), Toon.Sky, Rows,
        () => G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString()) is { } me &&
              BoxNear(GetTree(), me.GlobalPosition) != null);

    List<ListUi.Row> Rows()
    {
        var rows = new List<ListUi.Row> { new(L.T("Mail_Write"), L.T("Mail_WriteBtn"), OpenWrite) };
        if (_mine.Count == 0) rows.Add(new(L.T("Mail_Empty"), Color: Toon.Ink.Lightened(0.4f)));
        for (var i = 0; i < _mine.Count; i++)
        {
            var p = _mine[i].Split('|');
            var gift = p.Length >= 4 && ItemDef.Get(p[2]) is { } d ? $"{d.Name} x{p[3]}" : "";
            var (letter, i0) = (_mine[i], i);
            var button = p[0] == "recipe" ? L.T("Mail_Learn") : gift != "" ? L.T("Mail_Take", gift) : L.T("Mail_Ok");
            rows.Add(new(Text(letter), button, () => RpcId(1, nameof(Take), i0, letter)));
        }

        return rows;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Take(int i, string letter)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        if (!G.Roster.TryGetValue(id, out var r) || !_box.TryGetValue(r.Name, out var box) || i < 0 || i >= box.Count ||
            box[i] != letter) return;
        box.RemoveAt(i);
        G.Pets.Count(id, "mail"); // the guide's first-letter goal
        var p = letter.Split('|');
        if (p.Length >= 4 && ItemDef.Get(p[2]) != null && int.TryParse(p[3], out var n) && n > 0)
            G.Loot.AddItem(id, p[2], Mathf.Min(n, 99));
        if (p[0] == "recipe" && Recipe.Get(p[2]) is { Teacher: not "" } learned)
        {
            G.Pets.Count(id, Recipe.Learned + learned.Id);
            GD.Print($"recipe learned: {learned.Id} by {r.Name}");
        }
        SendBox(id);
    }

    // ---------- letters between players ----------

    /// The set messages a player can write (Mail_player<n>), so every reader gets one in their own language.
    public const int Notes = 4, Full = 30;
    string? _to;
    int _note = -1;

    bool AtBox() => G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString()) is { } me && BoxNear(GetTree(), me.GlobalPosition) != null;
    string MyName => G.Roster.TryGetValue(Multiplayer.GetUniqueId(), out var r) ? r.Name : "";

    /// Everyone I can write to: friends here now, and whoever has a house in Cozy Lane.
    IEnumerable<string> Friends() => G.Roster.Values.Select(r => r.Name).Concat(G.Houses.Styles.Values.Select(s => s.Owner))
        .Where(n => n != MyName).Distinct().OrderBy(n => n);

    void OpenWrite()
    {
        (_to, _note) = (null, -1);
        G.List.Open("mail_write", L.T("Mail_WriteTitle"), Toon.Pink, WriteRows, AtBox);
    }

    /// Who to, then which message, then a gift from the bag (or none).
    List<ListUi.Row> WriteRows()
    {
        var head = Toon.Pink.Darkened(0.45f);
        var rows = new List<ListUi.Row>();
        if (_to == null)
        {
            rows.Add(new(L.T("Mail_WriteTo"), Color: head));
            rows.AddRange(Friends().Select(n => new ListUi.Row(n, L.T("Mail_Pick"), () => { _to = n; G.List.Refresh(); })));
            if (rows.Count == 1) rows.Add(new(L.T("Mail_NoFriends"), Color: Toon.Ink.Lightened(0.4f)));
        }
        else if (_note < 0)
        {
            rows.Add(new(L.T("Mail_WriteWhat", _to), Color: head));
            for (var i = 0; i < Notes; i++)
            {
                var n = i;
                rows.Add(new(L.T($"Mail_player{i}", MyName), L.T("Mail_Pick"), () => { _note = n; G.List.Refresh(); }));
            }
        }
        else
        {
            rows.Add(new(L.T("Mail_WriteGift", _to), Color: head));
            rows.Add(new(L.T("Mail_NoGift"), L.T("Mail_Send"), () => Write("")));
            foreach (var (item, n) in (G.Loot.Bags.GetValueOrDefault(Multiplayer.GetUniqueId()) ?? new())
                     .Where(b => b.Key != "coin" && ItemDef.Get(b.Key) != null).OrderBy(b => ItemDef.Get(b.Key)!.Name))
                rows.Add(new($"{ItemDef.Get(item)!.Name} x{n}", L.T("Mail_Send"), () => Write(item)));
        }

        rows.Add(new("", L.T("Mail_Back"), OpenMenu));
        return rows;
    }

    void Write(string gift)
    {
        if (_to != null && _note >= 0) RequestPost(_to, _note, gift);
        OpenMenu();
    }

    public void RequestPost(string to, int note, string gift) => RpcId(1, nameof(Post), to, note, gift);

    /// Host: a player posts a letter at the mailbox; a gift leaves their bag now and waits in the letter.
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Post(string to, int note, string gift)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        if (!G.Roster.TryGetValue(id, out var r) || note < 0 || note >= Notes || to == r.Name || G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p ||
            BoxNear(GetTree(), p.GlobalPosition) == null) return;
        if (!G.Roster.Values.Any(o => o.Name == to) && !G.Houses.Styles.Values.Any(s => s.Owner == to) && !_box.ContainsKey(to)) return;
        if (gift != "" && (gift == "coin" || ItemDef.Get(gift) == null || G.Loot.Count(id, gift) < 1)) return;
        if (_box.GetValueOrDefault(to)?.Count >= Full) // a full box would drop its oldest letter, maybe with a gift in it
        {
            RpcId(id, nameof(Note), L.Msg("Mail_Full", to));
            return;
        }

        if (gift != "") G.Loot.AddItem(id, gift, -1);
        Send(to, $"player{note}", "@" + r.Name.Replace("|", "/"), gift, 1);
        RpcId(id, nameof(Note), L.Msg("Mail_Sent", to));
        GD.Print($"letter from {r.Name} to {to}: player{note}, gift {(gift == "" ? "none" : gift)}");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Note(string text) => G.Chat.Add(text, Toon.Ink.Lightened(0.5f));

    /// Debug: take every letter in my box.
    public void DebugTakeAll()
    {
        for (var i = _mine.Count - 1; i >= 0; i--) RpcId(1, nameof(Take), i, _mine[i]);
    }

    // ---------- save ----------

    public Dictionary<string, List<string>> Export() => _box.ToDictionary(b => b.Key, b => b.Value.ToList());

    public void Import(Dictionary<string, List<string>> box)
    {
        foreach (var (name, letters) in box) _box[name] = letters.Where(l => l.Split('|').Length == 4).Take(30).ToList();
    }
}
