using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Bytebloom;

/// Your character: saved on your own computer and brought into any game you join.
/// Stats: what counts toward befriending pets (Pet.Goals). Pets: the ones befriended (null in saves from before that).
public record CharacterSave(
    string Name,
    int[] Look,
    int Level,
    int Xp,
    Dictionary<string, int> Bag,
    Dictionary<string, string> Gear,
    Dictionary<string, int>? Stats = null,
    int[]? Pets = null
);

/// The host's world: story progress, home furniture and where the party was.
/// Day/Time: the calendar. Crops: the farm. Crate: coins waiting for players who weren't there at payout. Museum: item -> donor.
/// Mail: player name -> letters waiting at the mailbox (see Mail).
/// Farmhands: friends' characters made in this world, by "steam:<id>" or "name:<name>" (see Game.Register).
public record WorldSave(
    Dictionary<string, int> Vars,
    List<FurnitureSave> Furniture,
    string Level,
    List<HouseSave>? Houses = null,
    Dictionary<string, string>? Spouses = null,
    Dictionary<string, string>? Sweethearts = null,
    int Day = 0,
    double Time = 0.3,
    List<CropSave>? Crops = null,
    Dictionary<string, int>? Crate = null,
    Dictionary<string, string>? Museum = null,
    Dictionary<string, List<string>>? Mail = null,
    Dictionary<string, CharacterSave>? Farmhands = null
);

public record CropSave(string Tile, string Crop, int Age, bool Watered, bool Dry = false);

public record HouseSave(
    int Plot,
    string Owner,
    int Wall,
    int Roof,
    int Door,
    bool Round,
    string? Wallpaper = null,
    string? Floor = null,
    int Tier = 0
);

public record FurnitureSave(
    string Item,
    float X,
    float Y,
    float Z,
    float Rot,
    string Level = "res://scenes/levels/Town.tscn",
    string? Placer = null,
    int Day = 0, // farm pieces: the day it was placed (fruit trees grow from it)
    int Picked = -1, // fruit trees: the day they were last picked
    Dictionary<string, int>? Stash = null // chests: what's inside
);

/// JSON save files in user://. Writes go to a temp file first and are then swapped in, so a crash mid-save
/// never destroys the previous save. Disabled with `--no-save` (tests and bots).
/// One scrapbook page: a memory (wedding, festival win, heart event) or a photo, on a game day. Text is an L.Msg.
public record Memory(int Day, string Text, string? Photo = null);

public static class Save
{
    public static bool Enabled = true;
    public const int MaxCoins = 9_999_999;
    public const int StarterCoins = 200;

    /// Which save the character and world are read from and written to; endings are shared by all slots.
    public static int Slot = 1;

    // slot 1 keeps the original file names, so saves from before slots existed load as slot 1
    static string SlotPath(int slot, string name) => slot == 1 ? $"user://{name}.json" : $"user://slot{slot}_{name}.json";
    static string CharacterPath => SlotPath(Slot, "character");
    static string WorldPath => SlotPath(Slot, "world");
    const string EndingsPath = "user://endings.json";

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, IncludeFields = true };

    static T? Read<T>(string path) where T : class
    {
        if (!Enabled || !FileAccess.FileExists(path)) return null;
        try
        {
            return JsonSerializer.Deserialize<T>(FileAccess.GetFileAsString(path), Json);
        }
        catch (System.Exception e)
        {
            GD.PrintErr($"save: could not read {path}: {e.Message}");
            return null;
        }
    }

    static void Write<T>(string path, T data)
    {
        if (!Enabled) return;
        var tmp = path + ".tmp";
        using (var f = FileAccess.Open(tmp, FileAccess.ModeFlags.Write))
        {
            if (f == null)
            {
                GD.PrintErr($"save: could not write {path}: {FileAccess.GetOpenError()}");
                return;
            }

            f.StoreString(JsonSerializer.Serialize(data, Json));
        }

        var err = DirAccess.RenameAbsolute(tmp, path);
        if (err != Error.Ok) GD.PrintErr($"save: could not replace {path}: {err}");
    }

    public static CharacterSave? LoadCharacter() => Read<CharacterSave>(CharacterPath);
    public static CharacterSave? PeekCharacter(int slot) => Read<CharacterSave>(SlotPath(slot, "character"));

    /// Every slot that has a character saved, in order (no limit, like Stardew's load list).
    public static List<int> UsedSlots() =>
        DirAccess.GetFilesAt("user://").Select(f => f == "character.json" ? 1
                : f.StartsWith("slot") && f.EndsWith("_character.json") && int.TryParse(f[4..f.IndexOf('_')], out var n) ? n
                : 0)
            .Where(n => n > 0).Distinct().Order().ToList();
    public static void SaveCharacter(CharacterSave c) => Write(CharacterPath, c);
    public static WorldSave? LoadWorld() => Read<WorldSave>(WorldPath);
    public static void SaveWorld(WorldSave w) => Write(WorldPath, w);

    /// Removes a slot's character and world for good (the menu asks twice first).
    public static void DeleteSlot(int slot)
    {
        if (!Enabled) return;
        foreach (var name in new[] { "character", "world", "scrapbook" })
            if (FileAccess.FileExists(SlotPath(slot, name)))
                DirAccess.RemoveAbsolute(SlotPath(slot, name));
        if (DirAccess.DirExistsAbsolute(PhotoDir(slot)))
            foreach (var f in DirAccess.GetFilesAt(PhotoDir(slot))) DirAccess.RemoveAbsolute($"{PhotoDir(slot)}/{f}");
    }

    public static void DeleteWorld()
    {
        if (Enabled && FileAccess.FileExists(WorldPath))
            DirAccess.RemoveAbsolute(WorldPath);
    }

    /// The scrapbook is this computer's own (like the character), so a guest keeps the photos they took.
    public static List<Memory> LoadScrapbook() => Read<List<Memory>>(SlotPath(Slot, "scrapbook")) ?? new();
    public static void SaveScrapbook(List<Memory> pages) => Write(SlotPath(Slot, "scrapbook"), pages);
    public static string PhotoDir(int slot) => $"user://photos/slot{slot}";

    public static HashSet<string> SeenEndings() => Read<HashSet<string>>(EndingsPath) ?? new();

    public static void MarkEndingSeen(string id)
    {
        var seen = SeenEndings();
        if (seen.Add(id))
            Write(EndingsPath, seen);
    }

    /// Host: clamp a joining player's saved progress to sane values (friends' saves are trusted, but not broken data).
    public static (int Level, int Xp, Dictionary<string, int> Bag, Dictionary<string, string> Gear) Sanitize(
        CharacterSave? c)
    {
        if (c == null)
            return (1, 0, new() { ["coin"] = StarterCoins }, new()); // a brand-new character gets a little pocket money
        var bag = (c.Bag ?? new()).Where(b => ItemDef.Get(b.Key) != null && b.Value > 0).ToDictionary(b => b.Key, b => Mathf.Min(b.Value, b.Key == "coin" ? MaxCoins : 999));
        var gear = (c.Gear ?? new()).Where(g => ItemDef.Get(g.Value)?.Slot == g.Key).ToDictionary(g => g.Key, g => g.Value);
        return (
            Mathf.Clamp(c.Level, 1, 99),
            Mathf.Clamp(c.Xp, 0, 100000),
            bag,
            gear
        );
    }
}
