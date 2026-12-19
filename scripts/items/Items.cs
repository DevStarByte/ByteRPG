using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Item table. Slot "" = material or consumable. Bonuses stack across equipped items.
/// Food can also give a timed buff (BuffDmg / BuffSpeed for BuffSecs). Slot "furniture" items are placed in the home.
/// Value: coins the sell crate pays for one (0 = can't be sold); the shop charges more (see Shop).
public record ItemDef(string Id, string En, string Slot, Color Color, float DmgPct = 0, int Hp = 0, float SpeedPct = 0, int Heal = 0, float DropChance = 0,
    float BuffDmg = 0, float BuffSpeed = 0, float BuffSecs = 0, int Value = 0)
{
    /// Name in the player's language (Item_<id> in data/lang/Strings.*.resx); En is the English name and the fallback.
    public string Name => L.Or("Item_" + Id, En);

    public static readonly ItemDef[] All = new ItemDef[]
    {
        new("goo", "Slime Goo", "", Toon.Mint, DropChance: 0.55f, Value: 4),
        new("berry", "Berry", "", new Color("#ff6f9f"), Heal: 30, DropChance: 0.15f, Value: 10),
        new("fish", "Fish", "", Toon.Sky, Heal: 10, Value: 30),
        new("golden_fish", "Golden Fish", "", Toon.Butter, Heal: 25, Value: 150),
        new("boot", "Old Boot", "", Toon.Ink.Lightened(0.3f), Value: 1),
        new("stew", "Fish Stew", "", Toon.Peach, Heal: 40, BuffDmg: 0.2f, BuffSecs: 90, Value: 90),
        new("jelly", "Goo Jelly", "", Toon.Mint, Heal: 15, BuffSpeed: 0.2f, BuffSecs: 90, Value: 40),
        new("sushi", "Golden Sushi", "", Toon.Butter, Heal: 80, BuffDmg: 0.2f, BuffSpeed: 0.2f, BuffSecs: 60, Value: 240),
        new("lamp", "Star Lamp", "furniture", Toon.Butter, Value: 60),
        new("bed_pink", "Pink Bed", "furniture", Toon.Pink, Value: 120), new("bed_sky", "Sky Bed", "furniture", Toon.Sky, Value: 120), new("bed_mint", "Mint Bed", "furniture", Toon.Mint, Value: 120),
        new("chair_pink", "Pink Chair", "furniture", Toon.Pink, Value: 50), new("chair_sky", "Sky Chair", "furniture", Toon.Sky, Value: 50), new("chair_mint", "Mint Chair", "furniture", Toon.Mint, Value: 50),
        new("cushion_pink", "Pink Cushion", "furniture", Toon.Pink, Value: 40), new("cushion_sky", "Sky Cushion", "furniture", Toon.Sky, Value: 40), new("cushion_mint", "Mint Cushion", "furniture", Toon.Mint, Value: 40),
        new("shelf", "Wood Shelf", "furniture", new Color("#c9a27e"), Value: 45), new("stool", "Little Stool", "furniture", new Color("#c9a27e"), Value: 15),
        new("chest", "Storage Chest", "furniture", new Color("#c9a27e"), Value: 60),
        new("crystal_lamp", "Crystal Lamp", "furniture", Toon.Lilac, Value: 110), new("fruit_basket", "Fruit Basket", "furniture", new Color("#ff8a8a"), Value: 70),
        new("flower_pot", "Flower Pot", "furniture", Toon.Pink, Value: 35), new("picture", "Picture Frame", "furniture", Toon.Sky, Value: 40),
        new("wallpaper_berry", "Berry Wallpaper", "wallpaper", new Color("#ffd3e4"), Value: 40), new("wallpaper_sky", "Sky Wallpaper", "wallpaper", new Color("#d3ebff"), Value: 40),
        new("wallpaper_mint", "Mint Wallpaper", "wallpaper", new Color("#d6f5e0"), Value: 40), new("wallpaper_cream", "Cream Wallpaper", "wallpaper", new Color("#fff5e1"), Value: 40),
        new("floor_wood", "Wood Floor", "floor", new Color("#e8c9a0"), Value: 45), new("floor_stone", "Stone Floor", "floor", new Color("#cfc8db"), Value: 45),
        new("floor_crystal", "Crystal Floor", "floor", new Color("#e3d6ff"), Value: 90), new("floor_pink", "Pink Tiles", "floor", new Color("#ffd9e8"), Value: 45),
        new("rug", "Fluffy Rug", "furniture", Toon.Pink, Value: 50),
        new("planter", "Boot Planter", "furniture", Toon.Grass.Darkened(0.2f), Value: 30),
        new("table", "Cozy Table", "furniture", new Color("#c9a27e"), Value: 75),
        new("wood", "Wood", "", new Color("#c9a27e"), Value: 3),
        new("stone", "Stone", "", new Color("#b8b0c8"), Value: 3),
        new("crystal", "Crystal Shard", "", Toon.Lilac, Value: 40),
        new("apple", "Apple", "", new Color("#ff8a8a"), Heal: 15, Value: 12),
        new("flower", "Flower", "", Toon.Pink.Lightened(0.1f), Value: 8),
        new("bouquet", "Bouquet", "", Toon.Pink, Value: 45),
        new("pendant", "Promise Pendant", "", Toon.Pink.Lightened(0.2f), Value: 300),
        new("stick", "Sparkle Stick", "weapon", Toon.Lilac, DmgPct: 0.15f, DropChance: 0.05f, Value: 80),
        new("blade", "Star Blade", "weapon", Toon.Butter, DmgPct: 0.30f, DropChance: 0.015f, Value: 400),
        new("clover", "Clover Charm", "charm", Toon.Grass.Darkened(0.2f), Hp: 15, DropChance: 0.05f, Value: 90),
        new("feather", "Feather Charm", "charm", Toon.Sky, SpeedPct: 0.12f, DropChance: 0.04f, Value: 150),
        new("heart", "Heart Charm", "charm", Toon.Pink, Hp: 30, DropChance: 0.015f, Value: 400),
        new("coin", "Coins", "", Toon.Butter),
        // seasonal fish (see Fishing.Catches)
        new("carp", "Pond Carp", "", new Color("#c9b48a"), Heal: 12, Value: 40),
        new("koi", "Blossom Koi", "", new Color("#ffb3a1"), Heal: 20, Value: 180),
        new("sunfish", "Sunny Perch", "", new Color("#ffd36b"), Heal: 12, Value: 55),
        new("catfish", "Moon Catfish", "", new Color("#8f86b8"), Heal: 18, Value: 90),
        new("salmon", "Maple Salmon", "", new Color("#ff9a7a"), Heal: 20, Value: 75),
        new("trout", "Misty Trout", "", new Color("#a9c4d8"), Heal: 15, Value: 50),
        new("icefish", "Frost Fish", "", new Color("#dff2ff"), Heal: 15, Value: 60),
        // the sea at Sunny Shore (summer)
        new("sardine", "Silver Sardine", "", new Color("#c8d8e8"), Heal: 10, Value: 35),
        new("crab", "Beach Crab", "", new Color("#ff8a6a"), Heal: 15, Value: 70),
        new("pufferfish", "Puffy Pufferfish", "", new Color("#f5e08a"), Value: 110),
        new("octopus", "Night Octopus", "", new Color("#c98ad6"), Heal: 20, Value: 140),
        new("swordfish", "Swordfish", "", new Color("#7fa8d6"), Heal: 30, Value: 260),
        // farm cooking (see Recipes)
        new("jam", "Strawberry Jam", "", new Color("#ff5c7a"), Heal: 40, BuffSpeed: 0.15f, BuffSecs: 90, Value: 260),
        new("salad", "Garden Salad", "", Toon.Mint, Heal: 50, BuffDmg: 0.1f, BuffSecs: 90, Value: 160),
        new("pie", "Pumpkin Pie", "", new Color("#ff9a3c"), Heal: 90, BuffDmg: 0.2f, BuffSecs: 90, Value: 380),
        new("soup", "Cozy Soup", "", Toon.Peach, Heal: 60, BuffDmg: 0.1f, BuffSpeed: 0.1f, BuffSecs: 90, Value: 220),
        // the kitchen at home and its recipe book (see Recipe.Book)
        new("stove", "Little Kitchen", "furniture", Toon.Peach, Value: 150),
        new("shortcake", "Strawberry Shortcake", "", new Color("#ff8fa8"), Heal: 80, BuffSpeed: 0.2f, BuffSecs: 120, Value: 330),
        new("tomato_omelet", "Tomato Omelet", "", new Color("#ff8a6a"), Heal: 70, BuffDmg: 0.15f, BuffSecs: 120, Value: 190),
        new("sorbet", "Melon Sorbet", "", new Color("#bdf0a0"), Heal: 60, BuffSpeed: 0.25f, BuffSecs: 120, Value: 300),
        new("fish_pie", "Fisher's Pie", "", new Color("#e8c08a"), Heal: 100, BuffDmg: 0.2f, BuffSecs: 120, Value: 260),
        new("carrot_cake", "Carrot Cake", "", new Color("#ffb070"), Heal: 90, BuffDmg: 0.1f, BuffSpeed: 0.15f, BuffSecs: 120, Value: 310),
        new("hotpot", "Snowy Hotpot", "", new Color("#f4e6ff"), Heal: 110, BuffDmg: 0.2f, BuffSpeed: 0.1f, BuffSecs: 120, Value: 290),
        // tools: carried in the bag, they work on their own (see Tools)
        new("net", "Bug Net", "tool", new Color("#d6f5e0")),
        new("shovel", "Shovel", "tool", new Color("#c9a27e")),
        new("can_copper", "Copper Watering Can", "tool", new Color("#e0a070")),
        new("can_gold", "Gold Watering Can", "tool", Toon.Butter),
        new("pick_copper", "Copper Pickaxe", "tool", new Color("#e0a070")),
        new("pick_iron", "Iron Pickaxe", "tool", new Color("#c8cfe0")),
        new("rod_copper", "Copper Fishing Rod", "tool", new Color("#e0a070")),
        // the mine (see Mine)
        new("copper_ore", "Copper Ore", "", new Color("#e0a070"), Value: 8),
        new("iron_ore", "Iron Ore", "", new Color("#c8cfe0"), Value: 16),
        new("gold_ore", "Gold Ore", "", Toon.Butter, Value: 30),
        // gear tiers, made at the anvil
        new("copper_sword", "Copper Sword", "weapon", new Color("#e0a070"), DmgPct: 0.25f, Value: 120),
        new("iron_sword", "Iron Sword", "weapon", new Color("#c8cfe0"), DmgPct: 0.4f, Value: 260),
        new("gold_sword", "Gold Sword", "weapon", Toon.Butter, DmgPct: 0.6f, Value: 520),
        new("star_wand", "Star Wand", "weapon", Toon.Lilac.Lightened(0.2f), DmgPct: 0.45f, SpeedPct: 0.1f, Value: 600),
        new("sweater", "Cozy Sweater", "outfit", Toon.Pink.Lightened(0.2f), Hp: 15, SpeedPct: 0.05f, Value: 90),
        new("copper_vest", "Copper Vest", "outfit", new Color("#e0a070"), Hp: 25, Value: 110),
        new("iron_vest", "Iron Vest", "outfit", new Color("#c8cfe0"), Hp: 45, Value: 240),
        new("gold_vest", "Gold Vest", "outfit", Toon.Butter, Hp: 70, Value: 480),
        // farm animals (see Animals)
        new("egg", "Egg", "", Toon.Cream, Heal: 10, Value: 25),
        new("golden_egg", "Golden Egg", "", Toon.Butter, Heal: 30, Value: 120),
        new("milk", "Milk", "", Colors.White, Heal: 15, Value: 40),
        new("wool", "Wool", "", Toon.Cream.Lightened(0.3f), Value: 50),
        new("omelet", "Fluffy Omelet", "", Toon.Butter, Heal: 50, BuffDmg: 0.1f, BuffSecs: 90, Value: 110),
        new("pancakes", "Berry Pancakes", "", Toon.Peach, Heal: 70, BuffSpeed: 0.15f, BuffSecs: 90, Value: 200),
        new("cheese", "Little Cheese", "", Toon.Butter.Lightened(0.2f), Heal: 45, Value: 150),
        new("wool_blanket", "Wool Blanket", "furniture", Toon.Cream, Value: 140),
        new("cloth", "Soft Cloth", "", Toon.Lilac.Lightened(0.3f), Value: 140), // loom (see Makers)
        new("smoked_fish", "Smoked Fish", "", new Color("#d49a6a"), Heal: 40, Value: 85), // smoker
        // bugs (see Finds.Bugs) and fossils from digging spots
        new("butterfly", "Pastel Butterfly", "", Toon.Pink.Lightened(0.2f), Value: 40),
        new("ladybug", "Ladybug", "", new Color("#ff6f6f"), Value: 30),
        new("firefly", "Firefly", "", Toon.Butter, Value: 60),
        new("beetle", "Shiny Beetle", "", new Color("#7f8fd6"), Value: 70),
        new("dragonfly", "Dragonfly", "", Toon.Sky, Value: 55),
        new("cricket", "Cricket", "", Toon.Grass.Darkened(0.2f), Value: 45),
        new("moth", "Moon Moth", "", Toon.Lilac, Value: 65),
        new("frost_moth", "Frost Moth", "", new Color("#dff2ff"), Value: 90),
        new("fossil_shell", "Spiral Shell Fossil", "", new Color("#e8d8c0"), Value: 80),
        new("fossil_leaf", "Leaf Fossil", "", new Color("#c8d8b0"), Value: 80),
        new("fossil_claw", "Tiny Claw Fossil", "", new Color("#d8c8b8"), Value: 120),
        new("fossil_egg", "Fossil Egg", "", new Color("#e0d0c8"), Value: 150),
        new("fossil_skull", "Little Skull Fossil", "", new Color("#ece4d8"), Value: 200),
        // shells on the beach (see Finds.Shells)
        new("seashell", "Pink Seashell", "", Toon.Pink.Lightened(0.2f), Value: 20),
        new("conch", "Spiral Conch", "", Toon.Peach, Value: 45),
        new("starfish", "Starfish", "", new Color("#ffb070"), Value: 35),
        new("sand_dollar", "Sand Dollar", "", Toon.Cream.Darkened(0.05f), Value: 40),
        new("coral", "Coral Twig", "", new Color("#ff8fa8"), Value: 60),
        new("pearl", "Pearl", "", new Color("#f4f0ff"), Value: 300),
        // Lantern Vale, after the ending (see Finds.Daily, Fishing.Catches)
        new("moonpetal", "Moonpetal", "", new Color("#d6c2ff"), Value: 70),
        new("glowcap", "Glowcap", "", new Color("#9fe8d8"), Heal: 15, Value: 60),
        new("starmoss", "Starmoss", "", new Color("#b8e6a8"), Value: 50),
        new("moonstone", "Moonstone", "", new Color("#eef0ff"), Value: 500),
        new("starfin", "Starfin", "", new Color("#ffe9a8"), Heal: 40, Value: 400),
        // festivals, wishes and the traveling merchant
        new("painted_egg", "Painted Egg", "", Toon.Mint.Lightened(0.2f), Value: 10),
        new("star_fragment", "Star Fragment", "", Toon.Butter.Lightened(0.3f), Value: 100),
        new("egg_basket", "Egg Basket", "furniture", Toon.Mint, Value: 150),
        new("fish_trophy", "Fishing Trophy", "furniture", Toon.Butter, Value: 150),
        new("blue_ribbon", "Blue Ribbon", "furniture", Toon.Sky, Value: 150),
        new("star_lantern", "Star Lantern", "furniture", Toon.Butter.Lightened(0.2f), Value: 150),
        new("teapot", "Teapot", "furniture", Toon.Mint.Lightened(0.1f), Value: 180),
        new("tv", "Forecast TV", "furniture", Toon.Lilac, Value: 120), // F: tomorrow's weather
        new("music_box", "Music Box", "furniture", Toon.Pink, Value: 260),
        new("flute", "Flute", "", new Color("#c9a27e"), Value: 80),
        new("drum", "Drum", "", Toon.Peach, Value: 80),
        new("lute", "Lute", "", Toon.Butter, Value: 120),
        // hanging out together (see Hangout)
        new("marshmallow", "Marshmallow", "", Toon.Cream, Heal: 5, Value: 5),
        new("toasted_marshmallow", "Toasted Marshmallow", "", new Color("#e8b07a"), Heal: 25, BuffSpeed: 0.1f, BuffSecs: 60, Value: 20),
        new("firework", "Firework", "", Toon.Pink.Lightened(0.1f), Value: 10),
        new("campfire", "Campfire", "yard", new Color("#ff9a3c"), Value: 50),
        new("picnic_blanket", "Picnic Blanket", "yard", Toon.Pink, Value: 45),
        new("globe", "Little Globe", "furniture", Toon.Sky, Value: 220),
        new("slime_plush", "Slime Plush", "furniture", Toon.Mint, Value: 200),
        // one-time lost things to bring back (see Events)
        new("lost_scarf", "Mira's Scarf", "", Toon.Pink),
        new("lost_hammer", "Barnaby's Hammer", "", new Color("#c9a27e")),
        new("lost_kite", "Pip's Kite", "", Toon.Sky),
        new("lost_locket", "Willow's Locket", "", Toon.Lilac),
        new("sprinkler", "Sprinkler", "", Toon.Sky, Value: 60),
        new("fertilizer", "Fertilizer", "", new Color("#a07a5a"), Value: 8),
        new("cherry", "Cherry", "", new Color("#ff5c7a"), Heal: 12, Value: 30),
        new("peach", "Peach", "", new Color("#ffb38a"), Heal: 15, Value: 40),
        // built on the farm (see FarmBuild)
        new("fence", "Fence", "farm", new Color("#c9a27e"), Value: 3),
        new("stone_path", "Stone Path", "farm", Toon.Path.Darkened(0.15f), Value: 3),
        new("scarecrow", "Scarecrow", "farm", Toon.Butter, Value: 25),
        new("cherry_sapling", "Cherry Sapling", "farm", new Color("#ff5c7a"), Value: 100),
        new("peach_sapling", "Peach Sapling", "farm", new Color("#ffb38a"), Value: 120),
        new("apple_sapling", "Apple Sapling", "farm", new Color("#ff8a8a"), Value: 110),
        new("coop", "Coop", "farm", Toon.Cream),
        new("barn", "Barn", "farm", new Color("#ff9e9e")),
        new("silo", "Silo", "farm", Toon.Lilac),
        // outdoor decor: town, your plot and the farm (decorating mode, B)
        new("flower_bed", "Flower Bed", "yard", Toon.Pink, Value: 40),
        new("hedge", "Hedge", "yard", Toon.Grass.Darkened(0.25f), Value: 25),
        new("garden_lamp", "Garden Lamp", "yard", Toon.Butter, Value: 60),
        new("park_bench", "Park Bench", "yard", new Color("#c9a27e"), Value: 70),
        new("birdbath", "Birdbath", "yard", Toon.Sky, Value: 55),
        new("wood_path", "Wood Path", "yard", new Color("#c9a27e"), Value: 5),
        new("snowman", "Snowman", "yard", new Color("#f4f8ff")), // rolled from snow in winter (see HomeSnow), never sold
        // preserves from the jar on the farm (see Makers): worth twice the fruit or vegetable, and a bit more
        new("jar_berry", "Berry Preserves", "", new Color("#ff6f9f"), Heal: 40, Value: 45),
        new("jar_apple", "Apple Preserves", "", new Color("#ff8a8a"), Heal: 40, Value: 50),
    }.Concat(Crop.All.Select(c => new ItemDef($"jar_{c.Id}", $"{c.En} Preserves", "", c.Color, Heal: c.Heal * 2, Value: c.Value * 2 + 25))).Concat(Crop.All.SelectMany(c => new ItemDef[]
    {
        new(c.Id, c.En, "", c.Color, Heal: c.Heal, Value: c.Value),
        new(c.Seeds, $"{c.En} Seeds", "", c.Color.Lerp(new Color("#c9a27e"), 0.6f), Value: c.SeedPrice / 2),
        new(c.Silver, $"Silver {c.En}", "", c.Color.Lightened(0.15f), Heal: c.Heal + 5, Value: c.Value * 5 / 4),
        new(c.Gold, $"Gold {c.En}", "", c.Color.Lerp(Toon.Butter, 0.35f), Heal: c.Heal + 10, Value: c.Value * 3 / 2),
    })).ToArray();
    static readonly Dictionary<string, ItemDef> ById = All.ToDictionary(i => i.Id);
    public static ItemDef? Get(string id) => ById.GetValueOrDefault(id);
    public static readonly string[] Slots = { "weapon", "outfit", "charm" };
    public bool IsFood => Slot == "" && Heal > 0;

    /// What the bag groups by, in bag order (header Kind_<kind>).
    public static readonly string[] Kinds = { "tool", "gear", "crop", "seeds", "fish", "food", "find", "other", "decor" };

    public string Kind =>
        Slot == "tool" ? "tool" :
        Slots.Contains(Slot) ? "gear" :
        Slot != "" ? "decor" : // furniture, wallpaper, floor, farm buildings, yard decor
        Crop.Of(Id) != null || Id == "berry" || FarmBuild.Trees.Any(t => t.Fruit == Id) ? "crop" :
        Crop.FromSeeds(Id) != null ? "seeds" :
        Fishing.Catches.Any(c => c.Item == Id) ? "fish" :
        Finds.Bugs.Any(b => b.Item == Id) || Finds.Fossils.Contains(Id) || Finds.Daily.Values.Any(d => d.Contains(Id)) ? "find" :
        IsFood ? "food" : "other";
}
