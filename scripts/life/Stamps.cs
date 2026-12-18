using System.Collections.Generic;
using System.Linq;

namespace Bytebloom;

/// The stamp book: long goals for each player, shown under the quests in the quest log (J). Most count a stat the
/// host already keeps per player (Pets.Count); "catalog" counts furniture ever owned and "married" is a wedding.
/// An earned stamp is the stat "stamp_<id>" (saved with the character, like the catalog's "cat_<item>"), and pays
/// coins once.
public static class Stamps
{
    public record Stamp(string Id, string Stat, int Need, int Coins);

    public static readonly Stamp[] All =
    {
        new("chatty", "talk", 30, 100),
        new("generous", "gift", 25, 150),
        new("farmer", "harvest", 50, 150),
        new("harvest_moon", "harvest", 300, 500),
        new("angler", "fish", 25, 150),
        new("master_angler", "fish", 100, 400),
        new("forager", "gather", 50, 150),
        new("rancher", "pet_animal", 50, 200),
        new("slime_buster", "slime", 100, 200),
        new("miner", "mine", 50, 200),
        new("merchant", "sell", 200, 200),
        new("donor", "donate", 15, 250),
        new("builder", "build", 25, 200),
        new("collector", "catalog", 25, 300),
        new("married", "married", 1, 500),
    };

    /// Stats only the stamps count (the rest already count for pets, skills or the guide).
    public static readonly HashSet<string> Stats = new() { "donate", "build" };

    public const string Earned = "stamp_", Owned = "cat_";

    /// How far along a stamp is for these stats (married: whether the player has a spouse).
    public static int Progress(Stamp s, IReadOnlyDictionary<string, int> stats, bool married) => s.Stat switch
    {
        "catalog" => stats.Keys.Count(k => k.StartsWith(Owned)),
        "married" => married ? 1 : 0,
        _ => stats.GetValueOrDefault(s.Stat),
    };

    public static bool Has(IReadOnlyDictionary<string, int> stats, Stamp s) => stats.ContainsKey(Earned + s.Id);

    /// Things that go in the catalog once owned: furniture, wallpaper, floors and outdoor decor.
    public static bool Catalogs(string item) => ItemDef.Get(item) is { Value: > 0, Slot: "furniture" or "wallpaper" or "floor" or "yard" };
}
