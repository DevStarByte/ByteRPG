using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Pets are befriended while playing, not picked at the start. The host counts what each player does
/// (Pet.Goals: harvests, slimes, gifts, fish, gathering); when a goal is reached that pet is theirs. It joins
/// them right away if they had none, and from then on they can switch pets in the bag or the character menu.
/// Progress lives in each player's own character save (CharacterSave.Stats and Pets), like their level.
public partial class Pets : Node
{
    Game G => GetParent<Game>();

    /// --easy-pets (tests): every goal needs just 1.
    public static bool Easy;

    public static int Need(int pet) => Easy ? 1 : Pet.Goals[pet].Need;

    // host: everyone's progress
    readonly Dictionary<long, Dictionary<string, int>> _stats = new();
    readonly Dictionary<long, HashSet<int>> _owned = new();

    /// Mine, on every peer: what the bag shows and what my character save keeps.
    public Dictionary<string, int> MyStats { get; private set; } = new();

    public HashSet<int> MyPets { get; private set; } = new();
    public event Action? Changed;

    /// Pets whose goal these numbers reach.
    public static IEnumerable<int> Reached(IReadOnlyDictionary<string, int> stats) =>
        Enumerable.Range(1, Pet.Goals.Length - 1).Where(p => stats.GetValueOrDefault(Pet.Goals[p].Stat) >= Need(p));

    /// What a character save has befriended. Characters from before pets were earned keep the pet they had.
    public static HashSet<int> Owned(CharacterSave? saved)
    {
        var owned = new HashSet<int>((saved?.Pets ?? Array.Empty<int>()).Where(p => p > 0 && p < Pet.Goals.Length));
        if (saved != null && saved.Pets == null && saved.Look != null &&
            Look.Unpack(saved.Look).Pet is > 0 and var old) owned.Add(old);
        foreach (var p in Reached(saved?.Stats ?? new())) owned.Add(p);
        return owned;
    }

    /// "Frog: catch fish (3/8)": how to befriend a pet, with progress.
    public static string Hint(int pet, IReadOnlyDictionary<string, int> stats) =>
        L.T("Pet_Hint", Pet.Names[pet], L.T("Pet_Goal_" + Pet.Goals[pet].Stat),
            Mathf.Min(stats.GetValueOrDefault(Pet.Goals[pet].Stat), Need(pet)), Need(pet));

    /// The not-yet-befriended pet I'm closest to, if any.
    public int? NextGoal() => Enumerable.Range(1, Pet.Goals.Length - 1).Where(p => !MyPets.Contains(p))
        .OrderByDescending(p => (float)MyStats.GetValueOrDefault(Pet.Goals[p].Stat) / Need(p)).Cast<int?>()
        .FirstOrDefault();

    /// Host: a player joined with this save. Returns their look, minus a pet they haven't befriended.
    public Look Restore(long id, CharacterSave? saved, Look look)
    {
        _stats[id] = (saved?.Stats ?? new()).Where(s => Pet.Goals.Any(g => g.Stat == s.Key) || Skills.Stats.Contains(s.Key) || Guide.Stats.Contains(s.Key)
                                                        || Stamps.Stats.Contains(s.Key) || s.Key.StartsWith(Stamps.Earned) || s.Key.StartsWith(Stamps.Owned) || s.Key.StartsWith("prof_"))
            .ToDictionary(s => s.Key, s => Mathf.Clamp(s.Value, 0, 1_000_000));
        _owned[id] = Owned(saved);
        Sync(id);
        return _owned[id].Contains(look.Pet) ? look : look with { Pet = 0 };
    }

    /// Host: a player's pet and skill progress, for saving their character.
    public (Dictionary<string, int> Stats, int[] Pets)? Progress(long id) =>
        _stats.TryGetValue(id, out var s) ? (new(s), _owned[id].OrderBy(p => p).ToArray()) : null;

    public void PeerLeft(long id)
    {
        _stats.Remove(id);
        _owned.Remove(id);
    }

    static readonly Dictionary<string, int> NoStats = new();

    /// Host: a player's counted stats (empty if unknown), for profession bonuses.
    public IReadOnlyDictionary<string, int> StatsOf(long id) => _stats.TryGetValue(id, out var s) ? s : NoStats;

    /// Host: whether a player picked this profession (Skills.Paths).
    public bool Has(long id, string prof) => Skills.Has(StatsOf(id), prof);

    /// Mine: open the window to pick the next profession I've reached, if any.
    public void OpenPath()
    {
        if (Skills.Pending(MyStats) is not var (skill, tier)) return;
        G.List.Open("path", L.T("Path_Title", Skills.Name(skill)), Toon.Butter, () =>
        {
            var rows = new List<ListUi.Row> { new(L.T("Path_Pick")) };
            for (var c = 1; c <= 2; c++)
            {
                var (choice, prof) = (c, Skills.Paths[skill][tier][c - 1]);
                rows.Add(new($"{Skills.PathName(prof)}: {Skills.PathDesc(prof)}", L.T("Path_Choose"), () =>
                {
                    RpcId(1, nameof(ChoosePath), skill, tier, choice);
                    G.List.Close();
                }));
            }
            return rows;
        });
    }

    /// Host: a player picks a profession. Only once per path, and only once the level is reached.
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void ChoosePath(int skill, int tier, int choice)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        if (!_stats.TryGetValue(id, out var stats) || skill < 0 || skill >= Skills.All.Length || tier is < 0 or > 1 ||
            choice is < 1 or > 2 || Skills.Pick(stats, skill, tier) != null ||
            Skills.Level(stats, skill) < (tier == 0 ? Skills.PathLevel1 : Skills.PathLevel2)) return;
        stats[Skills.PathKey(skill, tier)] = choice;
        var prof = Skills.Paths[skill][tier][choice - 1];
        GD.Print($"profession {prof} for {G.Roster[id].Name}");
        G.ClampHp(id);
        Sync(id);
        RpcId(id, nameof(PathChosen), prof);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void PathChosen(string prof)
    {
        G.Chat.Add(L.T("Path_Chosen", Skills.PathName(prof)), Toon.Butter);
        Audio.Play("fanfare");
    }

    /// Host: a player's skill level (Skills.Farming, ...).
    public int Skill(long id, int skill) => _stats.TryGetValue(id, out var s) ? Skills.Level(s, skill) : 0;

    /// Host: a player did something that counts toward a pet, a skill and the party's quests.
    public void Count(long id, string stat, int n = 1)
    {
        if (!Multiplayer.IsServer() || !_stats.TryGetValue(id, out var stats) || !G.Roster.ContainsKey(id)) return;
        var before = Enumerable.Range(0, Skills.All.Length).Select(k => Skills.Level(stats, k)).ToArray();
        stats[stat] = stats.GetValueOrDefault(stat) + n;
        for (var k = 0; k < Skills.All.Length; k++)
            if (Skills.Level(stats, k) > before[k])
                RpcId(id, nameof(SkillUp), k, Skills.Level(stats, k));
        G.Quests.OnStat(stat, n);
        var owned = _owned[id];
        foreach (var pet in Reached(stats).Where(p => owned.Add(p)).ToList())
        {
            GD.Print($"pet befriended: {Pet.Goals[pet].Stat} pet {pet} by {G.Roster[id].Name}");
            Rpc(nameof(Befriended), G.Roster[id].Name, pet);
            if (G.Roster[id].Look.Pet == 0) G.SetPet(id, pet); // a first friend tags along at once
        }

        CheckStamps(id);
        Sync(id);
    }

    /// Host: remember that a player owned this item once (the catalog), if it goes in the catalog.
    public void Own(long id, string item)
    {
        if (!Multiplayer.IsServer() || !Stamps.Catalogs(item) || !_stats.TryGetValue(id, out var stats) ||
            !stats.TryAdd(Stamps.Owned + item, 1)) return;
        CheckStamps(id);
        Sync(id);
    }

    /// Host: hand out any stamp the player has just reached. Call Sync after (Count and Own do).
    public void CheckStamps(long id)
    {
        if (!_stats.TryGetValue(id, out var stats) || !G.Roster.TryGetValue(id, out var r)) return;
        var married = G.Marriage.SpouseOf(r.Name) != null;
        foreach (var s in Stamps.All.Where(s => !Stamps.Has(stats, s) && Stamps.Progress(s, stats, married) >= s.Need))
        {
            stats[Stamps.Earned + s.Id] = 1;
            G.Loot.AddItem(id, "coin", s.Coins);
            Rpc(nameof(Stamped), r.Name, s.Id, s.Coins);
            GD.Print($"stamp {s.Id} for {r.Name}");
        }
    }

    /// Host: something outside the stats changed (a wedding): check that player's stamps now.
    public void Recheck(long id)
    {
        if (!_stats.ContainsKey(id)) return;
        CheckStamps(id);
        Sync(id);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Stamped(string name, string stamp, int coins)
    {
        var me = G.Roster.TryGetValue(Multiplayer.GetUniqueId(), out var r) && r.Name == name;
        var title = L.T("Stamp_" + stamp);
        G.Chat.Add(me ? L.T("Stamp_EarnedYou", title, coins) : L.T("Stamp_Earned", name, title), Toon.Butter);
        if (me) Audio.Play("fanfare");
    }

    void Sync(long id)
    {
        var stats = _stats[id];
        RpcId(id, nameof(Mine), _owned[id].ToArray(), stats.Keys.ToArray(), stats.Values.ToArray());
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Mine(int[] pets, string[] keys, int[] values)
    {
        MyPets = new HashSet<int>(pets);
        MyStats = keys.Zip(values).ToDictionary(kv => kv.First, kv => kv.Second);
        Changed?.Invoke();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Befriended(string name, int pet)
    {
        var me = G.Roster.TryGetValue(Multiplayer.GetUniqueId(), out var r) && r.Name == name;
        G.Chat.Add(me ? L.T("Pet_BefriendedYou", Pet.Names[pet]) : L.T("Pet_Befriended", name, Pet.Names[pet]),
            Toon.Pink.Darkened(0.2f));
        if (me) Audio.Play("levelup");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SkillUp(int skill, int level)
    {
        G.Chat.Add(L.T("Skill_Up", Skills.Name(skill), level, Skills.Perk(skill, level)), Toon.Butter);
        Audio.Play("levelup");
        GD.Print($"skill up: {Skills.All[skill].Id} {level}");
        if (level is Skills.PathLevel1 or Skills.PathLevel2) G.Chat.Add(L.T("Path_Ready", Skills.Name(skill)), Toon.Butter);
    }

    /// Bag: switch to the next pet I've befriended (or none).
    public void Cycle()
    {
        var choices = new List<int> { 0 };
        choices.AddRange(MyPets.OrderBy(p => p));
        var now = G.Roster.TryGetValue(Multiplayer.GetUniqueId(), out var r) ? r.Look.Pet : 0;
        RpcId(1, nameof(Choose), choices[(choices.IndexOf(now) + 1) % choices.Count]);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Choose(int pet)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        if (pet == 0 || (_owned.TryGetValue(id, out var owned) && owned.Contains(pet))) G.SetPet(id, pet);
    }
}
