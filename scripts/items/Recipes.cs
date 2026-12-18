using System.Collections.Generic;
using System.Linq;

namespace Bytebloom;

/// What each station makes. Station "pot" = cooking, "bench" = crafting, "anvil" = tools and gear from ore.
/// Coins count like any other item, and an upgrade uses up the tool it improves.
/// Station "stove" = the kitchen at home (a placed Little Kitchen), which also cooks every pot recipe. Its own dishes
/// are in the recipe book: each is taught by a villager (Teacher), whose letter comes at BookHearts hearts.
public record Recipe(string Id, string Station, string Output, Dictionary<string, int> Needs, string Teacher = "")
{
    public const string Kitchen = "stove";
    public const int BookHearts = 3;
    public const string Learned = "recipe_"; // + recipe id: a stat, so each character keeps their own book

    public static bool Knows(IReadOnlyDictionary<string, int> stats, Recipe r) => r.Teacher == "" || stats.GetValueOrDefault(Learned + r.Id) > 0;
    public static IEnumerable<Recipe> Book => All.Where(r => r.Teacher != "");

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
        new("chest", "bench", "chest", new() { ["wood"] = 4, ["goo"] = 1 }),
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
        new("omelet", "pot", "omelet", new() { ["egg"] = 2 }),
        new("pancakes", "pot", "pancakes", new() { ["egg"] = 1, ["milk"] = 1, ["berry"] = 1 }),
        new("cheese", "pot", "cheese", new() { ["milk"] = 2 }),
        new("sweater", "bench", "sweater", new() { ["wool"] = 3 }),
        new("wool_blanket", "bench", "wool_blanket", new() { ["wool"] = 2, ["wood"] = 1 }),
        new("can_copper", "anvil", "can_copper", new() { ["coin"] = 300, ["copper_ore"] = 6 }),
        new("can_gold", "anvil", "can_gold", new() { ["can_copper"] = 1, ["coin"] = 1000, ["gold_ore"] = 6 }),
        new("sprinkler", "anvil", "sprinkler", new() { ["coin"] = 100, ["copper_ore"] = 3, ["iron_ore"] = 2 }),
        // the farm: build it yourself (decorating mode, B, on the farm)
        new("fence", "bench", "fence", new() { ["wood"] = 1 }),
        new("stone_path", "bench", "stone_path", new() { ["stone"] = 1 }),
        new("scarecrow", "bench", "scarecrow", new() { ["wood"] = 3, ["goo"] = 2 }),
        new("fertilizer", "bench", "fertilizer", new() { ["goo"] = 2 }),
        new("flower_bed", "bench", "flower_bed", new() { ["flower"] = 3, ["wood"] = 1 }),
        new("hedge", "bench", "hedge", new() { ["wood"] = 2, ["goo"] = 1 }),
        new("garden_lamp", "bench", "garden_lamp", new() { ["stone"] = 2, ["goo"] = 2 }),
        new("park_bench", "bench", "park_bench", new() { ["wood"] = 4 }),
        new("birdbath", "bench", "birdbath", new() { ["stone"] = 4 }),
        new("wood_path", "bench", "wood_path", new() { ["wood"] = 1 }),
        new("coop", "bench", "coop", new() { ["coin"] = 1500, ["wood"] = 40, ["stone"] = 15 }),
        new("barn", "bench", "barn", new() { ["coin"] = 3000, ["wood"] = 60, ["stone"] = 30 }),
        new("silo", "bench", "silo", new() { ["coin"] = 800, ["stone"] = 40, ["copper_ore"] = 4 }),
        new("pick_copper", "anvil", "pick_copper", new() { ["coin"] = 200, ["copper_ore"] = 5 }),
        new("pick_iron", "anvil", "pick_iron", new() { ["pick_copper"] = 1, ["coin"] = 600, ["iron_ore"] = 5 }),
        new("rod_copper", "anvil", "rod_copper", new() { ["coin"] = 300, ["copper_ore"] = 4, ["fish"] = 1 }),
        new("copper_sword", "anvil", "copper_sword", new() { ["copper_ore"] = 6, ["wood"] = 2 }),
        new("iron_sword", "anvil", "iron_sword", new() { ["copper_sword"] = 1, ["iron_ore"] = 6 }),
        new("gold_sword", "anvil", "gold_sword", new() { ["iron_sword"] = 1, ["gold_ore"] = 6 }),
        new("copper_vest", "anvil", "copper_vest", new() { ["copper_ore"] = 5, ["goo"] = 3 }),
        new("iron_vest", "anvil", "iron_vest", new() { ["copper_vest"] = 1, ["iron_ore"] = 5 }),
        new("gold_vest", "anvil", "gold_vest", new() { ["iron_vest"] = 1, ["gold_ore"] = 5 }),
        new("star_wand", "anvil", "star_wand", new() { ["star_fragment"] = 3, ["gold_ore"] = 2 }),
        new("tv", "bench", "tv", new() { ["wood"] = 4, ["copper_ore"] = 2, ["crystal"] = 1 }),
        new("stove", "bench", "stove", new() { ["wood"] = 6, ["stone"] = 6, ["copper_ore"] = 2 }),
        new("flute", "bench", "flute", new() { ["wood"] = 2, ["berry"] = 1 }),
        new("drum", "bench", "drum", new() { ["wood"] = 2, ["goo"] = 2 }),
        new("lute", "bench", "lute", new() { ["wood"] = 3, ["goo"] = 2, ["crystal"] = 1 }),
        new("campfire", "bench", "campfire", new() { ["wood"] = 3, ["stone"] = 4 }),
        new("picnic_blanket", "bench", "picnic_blanket", new() { ["goo"] = 3, ["flower"] = 2 }),
        new("firework", "bench", "firework", new() { ["goo"] = 2, ["stone"] = 1 }),
        // the recipe book: cooked in the kitchen at home
        new("shortcake", Kitchen, "shortcake", new() { ["strawberry"] = 2, ["egg"] = 1, ["milk"] = 1 }, "mira"),
        new("tomato_omelet", Kitchen, "tomato_omelet", new() { ["tomato"] = 1, ["egg"] = 2 }, "barnaby"),
        new("sorbet", Kitchen, "sorbet", new() { ["melon"] = 1, ["berry"] = 2 }, "pip"),
        new("fish_pie", Kitchen, "fish_pie", new() { ["fish"] = 2, ["carrot"] = 1, ["egg"] = 1 }, "willow"),
        new("carrot_cake", Kitchen, "carrot_cake", new() { ["carrot"] = 2, ["egg"] = 1, ["milk"] = 1 }, "hazel"),
        new("hotpot", Kitchen, "hotpot", new() { ["snow_radish"] = 2, ["turnip"] = 1, ["fish"] = 1 }, "gus"),
    };
    public static Recipe? Get(string id) => All.FirstOrDefault(r => r.Id == id);
}
