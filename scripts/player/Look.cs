using Godot;

namespace ByteRPG;

/// A character's appearance and class, sent over the network as Size ints.
public record struct Look(int Species, int Color, int Hat, int Class, int Outfit = 0, int OutfitColor = 4, int Pet = 0)
{
    public const int Size = 7;
    public static string[] SpeciesNames => L.T("Look_Species").Split('|');
    public static string[] HatNames => L.T("Look_Hats").Split('|');
    public static string[] OutfitNames => L.T("Look_Outfits").Split('|');
    public Color AccentColor => Toon.PlayerColors[OutfitColor].Darkened(0.15f);

    public Color BodyColor => Toon.PlayerColors[Color];
    public ClassDef ClassDef => ClassDef.All[Class];

    /// Clamps every field into range; the host runs this on anything a client sends.
    public Look Valid() => new(
        Mathf.Clamp(Species, 0, SpeciesNames.Length - 1), Mathf.Clamp(Color, 0, Toon.PlayerColors.Length - 1),
        Mathf.Clamp(Hat, 0, HatNames.Length - 1), Mathf.Clamp(Class, 0, ClassDef.All.Length - 1),
        Mathf.Clamp(Outfit, 0, OutfitNames.Length - 1), Mathf.Clamp(OutfitColor, 0, Toon.PlayerColors.Length - 1),
        Mathf.Clamp(Pet, 0, ByteRPG.Pet.Names.Length - 1));

    public int[] Pack() => new[] { Species, Color, Hat, Class, Outfit, OutfitColor, Pet };

    /// Accepts the full Size ints, or the first 4 (story NPCs may leave out outfit fields).
    public static Look Unpack(int[] a) =>
        a.Length >= 4 ? new Look(a[0], a[1], a[2], a[3], a.Length > 4 ? a[4] : 0, a.Length > 5 ? a[5] : 4, a.Length > 6 ? a[6] : 0).Valid() : default;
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
