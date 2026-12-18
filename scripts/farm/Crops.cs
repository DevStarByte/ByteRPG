using System.Linq;
using Godot;

namespace Bytebloom;

/// What grows on the farm. Each crop is also an item (Id) and has a seed item (Seeds) sold at the shop in its season.
/// Days: watered days until ripe. Regrow: after harvest it ripens again this many days later (0 = gone after harvest).
/// Crops not in season when a new season starts wither.
public record Crop(
    string Id,
    string En,
    int Season,
    int Days,
    int Regrow,
    int SeedPrice,
    int Value,
    Color Color,
    int Heal = 10,
    bool Big = false
)
{
    public string Name => L.Or("Item_" + Id, En);

    public static readonly Crop[] All =
    {
        new("turnip", "Turnip", 0, 4, 0, 20, 45, new Color("#f1dcff")),
        new("strawberry", "Strawberry", 0, 6, 3, 60, 70, new Color("#ff5c7a"), 15),
        new("tomato", "Tomato", 1, 5, 3, 40, 50, new Color("#ff6f5c")),
        new("melon", "Melon", 1, 8, 0, 80, 230, new Color("#9be07a"), 30, Big: true),
        new("carrot", "Carrot", 2, 4, 0, 25, 55, new Color("#ff9b54")),
        new("pumpkin", "Pumpkin", 2, 8, 0, 100, 270, new Color("#ff9a3c"), 30, Big: true),
        new("snow_radish", "Snow Radish", 3, 5, 0, 30, 70, new Color("#fbe8ff")),
    };

    public string Seeds => Id + "_seeds";
    // quality: a silver or gold crop is its own item, worth more, and counts as the plain one anywhere a crop is asked for
    public string Silver => Id + "_silver";
    public string Gold => Id + "_gold";
    public string[] Kinds => new[] { Id, Silver, Gold };
    public static Crop? Get(string id) => All.FirstOrDefault(c => c.Id == id);

    /// The crop an item is any quality of (a gold pumpkin is a pumpkin), or null.
    public static Crop? Of(string item) => All.FirstOrDefault(c => c.Kinds.Contains(item));

    /// The plain item for a silver or gold crop; anything else stays as it is.
    public static string Plain(string item) => Of(item)?.Id ?? item;

    /// Harvest quality, 0 normal, 1 silver, 2 gold, from a roll r in [0,1). Care only ever helps: a crop that went
    /// dry some days is never worse than normal, fertilizer and every farming level make silver and gold likelier,
    /// and a crop watered every single day gets a bit more.
    public static int Quality(float r, bool fertilized, int farming, bool neverDry)
    {
        var gold = 0.02f * farming + (fertilized ? 0.15f : 0) + (neverDry ? 0.05f : 0);
        var silver = gold + 0.1f + 0.03f * farming + (fertilized ? 0.2f : 0) + (neverDry ? 0.1f : 0);
        return r < gold ? 2 : r < silver ? 1 : 0;
    }
    public static Crop? FromSeeds(string item) => All.FirstOrDefault(c => c.Seeds == item);
}