using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ByteRPG;

/// Item table. Slot "" = material or consumable. Bonuses stack across equipped items.
public record ItemDef(string Id, string Name, string Slot, Color Color, float DmgPct = 0, int Hp = 0, float SpeedPct = 0, int Heal = 0, float DropChance = 0)
{
    public static readonly ItemDef[] All =
    {
        new("goo", "Slime Goo", "", Toon.Mint, DropChance: 0.55f),
        new("berry", "Berry", "", new Color("#ff6f9f"), Heal: 30, DropChance: 0.15f),
        new("fish", "Fish", "", Toon.Sky, Heal: 10),
        new("golden_fish", "Golden Fish", "", Toon.Butter, Heal: 25),
        new("boot", "Old Boot", "", Toon.Ink.Lightened(0.3f)),
        new("stick", "Sparkle Stick", "weapon", Toon.Lilac, DmgPct: 0.15f, DropChance: 0.05f),
        new("blade", "Star Blade", "weapon", Toon.Butter, DmgPct: 0.30f, DropChance: 0.015f),
        new("clover", "Clover Charm", "charm", Toon.Grass.Darkened(0.2f), Hp: 15, DropChance: 0.05f),
        new("feather", "Feather Charm", "charm", Toon.Sky, SpeedPct: 0.12f, DropChance: 0.04f),
        new("heart", "Heart Charm", "charm", Toon.Pink, Hp: 30, DropChance: 0.015f),
    };
    static readonly Dictionary<string, ItemDef> ById = All.ToDictionary(i => i.Id);
    public static ItemDef? Get(string id) => ById.GetValueOrDefault(id);
    public static readonly string[] Slots = { "weapon", "charm" };
}
