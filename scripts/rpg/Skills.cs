using System.Collections.Generic;
using System.Linq;

namespace Bytebloom;

/// Skills grow from what you already do: each one sums a few of the stats the host counts for pets (Pets.Count),
/// so they live in the character save and need no extra syncing. Every level gives a small perk (see Perk);
/// levels 5 and 10 each let the player pick one of two professions (Paths), stored as prof_<skill>_<tier> stats.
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

    // ---------- professions: at levels 5 and 10 each skill offers two paths; the pick is kept for good ----------

    public const int PathLevel1 = 5, PathLevel2 = 10;

    /// Two choices per skill and path level, in Skills order: [skill][0] at level 5, [skill][1] at level 10.
    public static readonly string[][][] Paths =
    {
        new[] { new[] { "tiller", "rancher" }, new[] { "artisan", "grower" } },
        new[] { new[] { "angler", "steady" }, new[] { "lucky", "netter" } },
        new[] { new[] { "forager", "miner" }, new[] { "botanist", "prospector" } },
        new[] { new[] { "fighter", "scout" }, new[] { "brute", "defender" } },
    };

    /// Stat key holding the pick (1 or 2) for a skill's path level, kept in the character save.
    public static string PathKey(int skill, int tier) => $"prof_{All[skill].Id}_{tier}";

    public static string? Pick(IReadOnlyDictionary<string, int> stats, int skill, int tier) =>
        stats.GetValueOrDefault(PathKey(skill, tier)) is var c and (1 or 2) ? Paths[skill][tier][c - 1] : null;

    public static bool Has(IReadOnlyDictionary<string, int> stats, string prof) =>
        Enumerable.Range(0, All.Length).Any(k => Pick(stats, k, 0) == prof || Pick(stats, k, 1) == prof);

    /// The first path a player has reached but not picked yet: (skill, tier), or null.
    public static (int Skill, int Tier)? Pending(IReadOnlyDictionary<string, int> stats)
    {
        for (var k = 0; k < All.Length; k++)
        for (var t = 0; t < 2; t++)
            if (Level(stats, k) >= (t == 0 ? PathLevel1 : PathLevel2) && Pick(stats, k, t) == null)
                return (k, t);
        return null;
    }

    public static string PathName(string prof) => L.T("Prof_" + prof);
    public static string PathDesc(string prof) => L.T("Prof_" + prof + "_Desc");

    public static readonly string[] Forage = { "wood", "apple", "stone", "flower", "crystal", "berry" };

    /// Sell price multiplier from professions for one item.
    public static float SellMult(IReadOnlyDictionary<string, int> stats, string item)
    {
        var m = 1f;
        if (Has(stats, "tiller") && (Crop.Get(item) != null || FarmBuild.Trees.Any(t => t.Fruit == item))) m += 0.1f;
        if (Has(stats, "rancher") && Animals.Kinds.Any(k => k.Product == item)) m += 0.2f;
        if (Has(stats, "artisan") && Makers.Outputs.Contains(item)) m += 0.25f;
        if (Has(stats, "angler") && Bytebloom.Fishing.Catches.Any(c => c.Item == item)) m += 0.25f;
        if (Has(stats, "botanist") && Forage.Contains(item)) m += 0.25f;
        return m;
    }

    /// Extra max HP and damage factor from the combat paths.
    public static int BonusHp(IReadOnlyDictionary<string, int> stats) =>
        (Has(stats, "fighter") ? 20 : 0) + (Has(stats, "defender") ? 30 : 0);

    public static float DamageMult(IReadOnlyDictionary<string, int> stats) =>
        (Has(stats, "scout") ? 1.1f : 1f) * (Has(stats, "brute") ? 1.15f : 1f);

    /// "Farming 2 · Fishing 0 · ...", for the bag.
    public static string Summary(IReadOnlyDictionary<string, int> stats) =>
        string.Join("  ", Enumerable.Range(0, All.Length).Select(k => $"{Name(k)} {Level(stats, k)}" +
            string.Concat(new[] { Pick(stats, k, 0), Pick(stats, k, 1) }.OfType<string>().Select(p => $" ({PathName(p)})"))));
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
