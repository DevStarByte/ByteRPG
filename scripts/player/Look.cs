using Godot;

namespace ByteRPG;

/// A character's appearance and class, sent over the network as Size ints.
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
        Mathf.Clamp(Pet, 0, ByteRPG.Pet.Names.Length - 1), Mathf.Clamp(Eyes, 0, EyeNames.Length - 1),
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

/// Class stats. Attack behavior per class lives in Slimes.Attack.
public record ClassDef(string En, string EnDesc, int MaxHp, float Speed, float Damage, float Range, float Cooldown)
{
    public string Name => L.Or("Class_" + En, En);
    public string Desc => L.Or("Class_" + En + "_Desc", EnDesc);

    public static readonly ClassDef[] All =
    {
        new("Guardian", "Sturdy sword fighter. Hits all around.", 120, 4.6f, 7f, 1.9f, 0.45f),
        new("Mage", "Sparkly bolts that splash.", 70, 5f, 9f, 8f, 0.8f),
        new("Ranger", "Fast on their feet, shoots far.", 85, 5.8f, 5f, 11f, 0.4f),
        new("Healer", "Each cast heals nearby friends.", 90, 5f, 3f, 6f, 0.7f),
    };
}
