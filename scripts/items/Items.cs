using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ByteRPG;

/// Item table. Slot "" = material or consumable. Bonuses stack across equipped items.
/// Food can also give a timed buff (BuffDmg / BuffSpeed for BuffSecs). Slot "furniture" items are placed in the home.
public record ItemDef(string Id, string Name, string Slot, Color Color, float DmgPct = 0, int Hp = 0, float SpeedPct = 0, int Heal = 0, float DropChance = 0,
    float BuffDmg = 0, float BuffSpeed = 0, float BuffSecs = 0)
{
    public static readonly ItemDef[] All =
    {
        new("goo", "Slime Goo", "", Toon.Mint, DropChance: 0.55f),
        new("berry", "Berry", "", new Color("#ff6f9f"), Heal: 30, DropChance: 0.15f),
        new("fish", "Fish", "", Toon.Sky, Heal: 10),
        new("golden_fish", "Golden Fish", "", Toon.Butter, Heal: 25),
        new("boot", "Old Boot", "", Toon.Ink.Lightened(0.3f)),
        new("stew", "Fish Stew", "", Toon.Peach, Heal: 40, BuffDmg: 0.2f, BuffSecs: 90),
        new("jelly", "Goo Jelly", "", Toon.Mint, Heal: 15, BuffSpeed: 0.2f, BuffSecs: 90),
        new("sushi", "Golden Sushi", "", Toon.Butter, Heal: 80, BuffDmg: 0.2f, BuffSpeed: 0.2f, BuffSecs: 60),
        new("lamp", "Star Lamp", "furniture", Toon.Butter),
        new("rug", "Fluffy Rug", "furniture", Toon.Pink),
        new("planter", "Boot Planter", "furniture", Toon.Grass.Darkened(0.2f)),
        new("table", "Cozy Table", "furniture", new Color("#c9a27e")),
        new("wood", "Wood", "", new Color("#c9a27e")),
        new("stone", "Stone", "", new Color("#b8b0c8")),
        new("crystal", "Crystal Shard", "", Toon.Lilac),
        new("apple", "Apple", "", new Color("#ff8a8a"), Heal: 15),
        new("stick", "Sparkle Stick", "weapon", Toon.Lilac, DmgPct: 0.15f, DropChance: 0.05f),
        new("blade", "Star Blade", "weapon", Toon.Butter, DmgPct: 0.30f, DropChance: 0.015f),
        new("clover", "Clover Charm", "charm", Toon.Grass.Darkened(0.2f), Hp: 15, DropChance: 0.05f),
        new("feather", "Feather Charm", "charm", Toon.Sky, SpeedPct: 0.12f, DropChance: 0.04f),
        new("heart", "Heart Charm", "charm", Toon.Pink, Hp: 30, DropChance: 0.015f),
    };
    static readonly Dictionary<string, ItemDef> ById = All.ToDictionary(i => i.Id);
    public static ItemDef? Get(string id) => ById.GetValueOrDefault(id);
    public static readonly string[] Slots = { "weapon", "charm" };
    public bool IsFood => Slot == "" && Heal > 0;
}
