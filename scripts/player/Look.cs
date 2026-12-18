using Godot;

namespace Bytebloom;

/// A character's appearance (Class is a leftover, always 0), sent over the network as Size ints.
/// Eyes, Marks and Accessory came later: older saves and story NPCs that leave them out get the defaults.
public record struct Look(
    int Species,
    int Color,
    int Hat,
    int Class,
    int Outfit = 0,
    int OutfitColor = 4,
    int Pet = 0,
    int Eyes = 0,
    int Marks = 0,
    int Accessory = 0)
{
    public const int Size = 10;
    public static string[] SpeciesNames => L.T("Look_Species").Split('|');
    public static string[] HatNames => L.T("Look_Hats").Split('|');
    public static string[] OutfitNames => L.T("Look_Outfits").Split('|');
    public static string[] EyeNames => L.T("Look_Eyes").Split('|');
    public static string[] MarkNames => L.T("Look_Marks").Split('|');
    public static string[] AccessoryNames => L.T("Look_Accessories").Split('|');
    public Color AccentColor => Toon.PlayerColors[OutfitColor].Darkened(0.15f);

    public Color BodyColor => Toon.PlayerColors[Color];
    public ClassDef ClassDef => ClassDef.All[Class];

    /// Clamps every field into range; the host runs this on anything a client sends.
    public Look Valid() => new(
        Mathf.Clamp(Species, 0, SpeciesNames.Length - 1), Mathf.Clamp(Color, 0, Toon.PlayerColors.Length - 1),
        Mathf.Clamp(Hat, 0, HatNames.Length - 1), Mathf.Clamp(Class, 0, ClassDef.All.Length - 1),
        Mathf.Clamp(Outfit, 0, OutfitNames.Length - 1), Mathf.Clamp(OutfitColor, 0, Toon.PlayerColors.Length - 1),
        Mathf.Clamp(Pet, 0, Bytebloom.Pet.Names.Length - 1), Mathf.Clamp(Eyes, 0, EyeNames.Length - 1),
        Mathf.Clamp(Marks, 0, MarkNames.Length - 1), Mathf.Clamp(Accessory, 0, AccessoryNames.Length - 1));

    public int[] Pack() => new[] { Species, Color, Hat, Class, Outfit, OutfitColor, Pet, Eyes, Marks, Accessory };

    /// Accepts the full Size ints, or fewer (older saves, story NPCs): missing fields get their defaults.
    public static Look Unpack(int[] a)
    {
        if (a.Length < 4) return default;
        int At(int i, int def) => a.Length > i ? a[i] : def;
        return new Look(a[0], a[1], a[2], a[3], At(4, 0), At(5, 4), At(6, 0), At(7, 0), At(8, 0), At(9, 0)).Valid();
    }
}

/// Everyone's base stats: a sword that hits all around (Slimes.Attack). Characters used to pick one of four classes;
/// professions (Skills.Paths) replaced them, so Look.Class stays in the network/save layout but is always 0.
public record ClassDef(int MaxHp, float Speed, float Damage, float Range, float Cooldown)
{
    public static readonly ClassDef[] All = { new(110, 5f, 7f, 1.9f, 0.45f) };
}
