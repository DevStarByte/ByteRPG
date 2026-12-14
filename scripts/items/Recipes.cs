using System.Collections.Generic;
using System.Linq;

namespace ByteRPG;

/// What each station makes. Station "pot" = cooking, "bench" = crafting.
public record Recipe(string Id, string Station, string Output, Dictionary<string, int> Needs)
{
    public static readonly Recipe[] All =
    {
        new("stew", "pot", "stew", new() { ["fish"] = 2, ["berry"] = 1 }),
        new("jelly", "pot", "jelly", new() { ["goo"] = 3, ["berry"] = 1 }),
        new("sushi", "pot", "sushi", new() { ["golden_fish"] = 1, ["berry"] = 1 }),
        new("stick", "bench", "stick", new() { ["goo"] = 6 }),
        new("clover", "bench", "clover", new() { ["goo"] = 4, ["fish"] = 2 }),
        new("feather", "bench", "feather", new() { ["goo"] = 3, ["golden_fish"] = 1 }),
        new("heart", "bench", "heart", new() { ["goo"] = 8, ["berry"] = 2, ["golden_fish"] = 1 }),
        new("lamp", "bench", "lamp", new() { ["goo"] = 3, ["fish"] = 1 }),
        new("rug", "bench", "rug", new() { ["goo"] = 4 }),
        new("planter", "bench", "planter", new() { ["boot"] = 1, ["berry"] = 2 }),
        new("table", "bench", "table", new() { ["goo"] = 5, ["boot"] = 1 }),
    };
    public static Recipe? Get(string id) => All.FirstOrDefault(r => r.Id == id);
}
