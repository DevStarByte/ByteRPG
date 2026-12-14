using Godot;

namespace ByteRPG;

/// A character's appearance and class, sent over the network as four ints.
public record struct Look(int Species, int Color, int Hat, int Class)
{
    public static readonly string[] SpeciesNames = { "Bear", "Bunny", "Cat", "Pup" };
    public static readonly string[] HatNames = { "None", "Bow", "Flower", "Crown", "Sprout" };

    public Color BodyColor => Toon.PlayerColors[Color];
    public ClassDef ClassDef => ClassDef.All[Class];

    /// Clamps every field into range; the host runs this on anything a client sends.
    public Look Valid() => new(
        Mathf.Clamp(Species, 0, SpeciesNames.Length - 1), Mathf.Clamp(Color, 0, Toon.PlayerColors.Length - 1),
        Mathf.Clamp(Hat, 0, HatNames.Length - 1), Mathf.Clamp(Class, 0, ClassDef.All.Length - 1));

    public int[] Pack() => new[] { Species, Color, Hat, Class };
    public static Look Unpack(int[] a) => a.Length == 4 ? new Look(a[0], a[1], a[2], a[3]).Valid() : default;
}

/// Class stats. Attack behavior per class lives in Slimes.Attack.
public record ClassDef(string Name, string Desc, int MaxHp, float Speed, float Damage, float Range, float Cooldown)
{
    public static readonly ClassDef[] All =
    {
        new("Guardian", "Sturdy sword fighter. Hits all around.", 120, 4.6f, 7f, 1.9f, 0.45f),
        new("Mage", "Sparkly bolts that splash.", 70, 5f, 9f, 8f, 0.8f),
        new("Ranger", "Fast on their feet, shoots far.", 85, 5.8f, 5f, 11f, 0.4f),
        new("Healer", "Each cast heals nearby friends.", 90, 5f, 3f, 6f, 0.7f),
    };
}
