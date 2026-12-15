using System.Collections.Generic;
using System.Linq;

namespace ByteRPG;

/// Skills grow from what you already do: each one sums a few of the stats the host counts for pets (Pets.Count),
/// so they live in the character save and need no extra syncing. Every level gives a small perk (see Perk).
public static class Skills
{
    public const int Farming = 0, Fishing = 1, Gathering = 2, Combat = 3, Max = 10;

    public static readonly (string Id, string[] Stats)[] All =
    {
        ("farming", new[] { "harvest", "pet_animal" }),
        ("fishing", new[] { "fish" }),
        ("gathering", new[] { "gather", "dig", "mine", "bug" }),
        ("combat", new[] { "slime" }),
    };

    public static readonly HashSet<string> Stats = All.SelectMany(s => s.Stats).ToHashSet();

    /// Points needed to reach a level: 10, 30, 60, 100, ... 550 for level 10.
    public static int Need(int level) => 5 * level * (level + 1);

    public static int Points(IReadOnlyDictionary<string, int> stats, int skill) =>
        All[skill].Stats.Sum(s => stats.GetValueOrDefault(s));

    public static int Level(IReadOnlyDictionary<string, int> stats, int skill)
    {
        var (p, lv) = (Points(stats, skill), 0);
        while (lv < Max && p >= Need(lv + 1)) lv++;
        return lv;
    }

    public static string Name(int skill) => L.T("Skill_" + All[skill].Id);

    /// What a level gives, for the level-up message and the bag.
    public static string Perk(int skill, int level) => skill switch
    {
        Farming => L.T("Perk_Farming", 20 + 5 * level),
        Fishing => L.T("Perk_Fishing", level * 4),
        Gathering => L.T("Perk_Gathering", level * 4),
        _ => L.T("Perk_Combat", level * 2),
    };

    /// "Farming 2 · Fishing 0 · ...", for the bag.
    public static string Summary(IReadOnlyDictionary<string, int> stats) =>
        string.Join("  ", Enumerable.Range(0, All.Length).Select(k => $"{Name(k)} {Level(stats, k)}"));
}

/// Tools are bag items that work just by being carried; upgrades are made at the anvil and use up the old tool.
public static class Tools
{
    /// 0 = waters one tile, 1 = a row of three, 2 = a 3x3 square.
    public static int Can(Loot loot, long id) => loot.Count(id, "can_gold") > 0 ? 2 : loot.Count(id, "can_copper") > 0 ? 1 : 0;

    /// Hardest ore you can break: 0 copper (bare hands), 1 iron, 2 gold.
    public static int Pick(Loot loot, long id) => loot.Count(id, "pick_iron") > 0 ? 2 : loot.Count(id, "pick_copper") > 0 ? 1 : 0;

    public static bool Rod(Loot loot, long id) => loot.Count(id, "rod_copper") > 0;
}
