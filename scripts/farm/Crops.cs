using System.Linq;
using Godot;

namespace ByteRPG;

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
    public static Crop? Get(string id) => All.FirstOrDefault(c => c.Id == id);
    public static Crop? FromSeeds(string item) => All.FirstOrDefault(c => c.Seeds == item);
}