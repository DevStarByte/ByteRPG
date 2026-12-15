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
        new("jam", "pot", "jam", new() { ["strawberry"] = 3 }),
        new("salad", "pot", "salad", new() { ["turnip"] = 1, ["tomato"] = 1, ["apple"] = 1 }),
        new("pie", "pot", "pie", new() { ["pumpkin"] = 1, ["berry"] = 2 }),
        new("soup", "pot", "soup", new() { ["carrot"] = 2, ["snow_radish"] = 1 }),
        new("stick", "bench", "stick", new() { ["goo"] = 6 }),
        new("clover", "bench", "clover", new() { ["goo"] = 4, ["fish"] = 2 }),
        new("feather", "bench", "feather", new() { ["goo"] = 3, ["golden_fish"] = 1 }),
        new("heart", "bench", "heart", new() { ["goo"] = 8, ["berry"] = 2, ["golden_fish"] = 1 }),
        new("lamp", "bench", "lamp", new() { ["goo"] = 3, ["fish"] = 1 }),
        new("rug", "bench", "rug", new() { ["goo"] = 4 }),
        new("planter", "bench", "planter", new() { ["boot"] = 1, ["berry"] = 2 }),
        new("table", "bench", "table", new() { ["goo"] = 5, ["boot"] = 1 }),
        // dye: berry = pink, fish = sky, extra goo = mint
        new("bed_pink", "bench", "bed_pink", new() { ["wood"] = 4, ["goo"] = 2, ["berry"] = 1 }),
        new("bed_sky", "bench", "bed_sky", new() { ["wood"] = 4, ["goo"] = 2, ["fish"] = 1 }),
        new("bed_mint", "bench", "bed_mint", new() { ["wood"] = 4, ["goo"] = 3 }),
        new("chair_pink", "bench", "chair_pink", new() { ["wood"] = 2, ["berry"] = 1 }),
        new("chair_sky", "bench", "chair_sky", new() { ["wood"] = 2, ["fish"] = 1 }),
        new("chair_mint", "bench", "chair_mint", new() { ["wood"] = 2, ["goo"] = 1 }),
        new("cushion_pink", "bench", "cushion_pink", new() { ["goo"] = 2, ["berry"] = 1 }),
        new("cushion_sky", "bench", "cushion_sky", new() { ["goo"] = 2, ["fish"] = 1 }),
        new("cushion_mint", "bench", "cushion_mint", new() { ["goo"] = 3 }),
        new("shelf", "bench", "shelf", new() { ["wood"] = 3 }),
        new("bouquet", "bench", "bouquet", new() { ["flower"] = 4 }),
        new("pendant", "bench", "pendant", new() { ["golden_fish"] = 1, ["crystal"] = 2, ["berry"] = 2 }),
        new("stool", "bench", "stool", new() { ["wood"] = 1 }),
        new("crystal_lamp", "bench", "crystal_lamp", new() { ["crystal"] = 1, ["stone"] = 1 }),
        new("fruit_basket", "bench", "fruit_basket", new() { ["apple"] = 3, ["wood"] = 1 }),
        new("flower_pot", "bench", "flower_pot", new() { ["stone"] = 1, ["berry"] = 1 }),
        new("picture", "bench", "picture", new() { ["wood"] = 1, ["goo"] = 1, ["berry"] = 1 }),
        new("wallpaper_berry", "bench", "wallpaper_berry", new() { ["goo"] = 2, ["berry"] = 1 }),
        new("wallpaper_sky", "bench", "wallpaper_sky", new() { ["goo"] = 2, ["fish"] = 1 }),
        new("wallpaper_mint", "bench", "wallpaper_mint", new() { ["goo"] = 3 }),
        new("wallpaper_cream", "bench", "wallpaper_cream", new() { ["goo"] = 2, ["apple"] = 1 }),
        new("floor_wood", "bench", "floor_wood", new() { ["wood"] = 3 }),
        new("floor_stone", "bench", "floor_stone", new() { ["stone"] = 3 }),
        new("floor_crystal", "bench", "floor_crystal", new() { ["crystal"] = 2 }),
        new("floor_pink", "bench", "floor_pink", new() { ["goo"] = 3, ["berry"] = 1 }),
    };
    public static Recipe? Get(string id) => All.FirstOrDefault(r => r.Id == id);
}
