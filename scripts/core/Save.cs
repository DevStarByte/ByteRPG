using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

namespace ByteRPG;

/// Your character: saved on your own computer and brought into any game you join.
public record CharacterSave(string Name, int[] Look, int Level, int Xp, Dictionary<string, int> Bag, Dictionary<string, string> Gear);

/// The host's world: story progress, home furniture and where the party was.
public record WorldSave(Dictionary<string, int> Vars, List<FurnitureSave> Furniture, string Level, List<HouseSave>? Houses = null, Dictionary<string, string>? Spouses = null, Dictionary<string, string>? Sweethearts = null);
public record HouseSave(int Plot, string Owner, int Wall, int Roof, int Door, bool Round, string? Wallpaper = null, string? Floor = null, int Tier = 0);
public record FurnitureSave(string Item, float X, float Y, float Z, float Rot, string Level = "res://levels/Town.tscn", string? Placer = null);

/// JSON save files in user://. Writes go to a temp file first and are then swapped in, so a crash mid-save
/// never destroys the previous save. Disabled with `--no-save` (tests and bots).
public static class Save
{
    public static bool Enabled = true;
    const string CharacterPath = "user://character.json", WorldPath = "user://world.json", EndingsPath = "user://endings.json";
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, IncludeFields = true };

    static T? Read<T>(string path) where T : class
    {
        if (!Enabled || !FileAccess.FileExists(path)) return null;
        try { return JsonSerializer.Deserialize<T>(FileAccess.GetFileAsString(path), Json); }
        catch (System.Exception e) { GD.PrintErr($"save: could not read {path}: {e.Message}"); return null; }
    }

    static void Write<T>(string path, T data)
    {
        if (!Enabled) return;
        var tmp = path + ".tmp";
        using (var f = FileAccess.Open(tmp, FileAccess.ModeFlags.Write))
        {
            if (f == null) { GD.PrintErr($"save: could not write {path}: {FileAccess.GetOpenError()}"); return; }
            f.StoreString(JsonSerializer.Serialize(data, Json));
        }
        var err = DirAccess.RenameAbsolute(tmp, path);
        if (err != Error.Ok) GD.PrintErr($"save: could not replace {path}: {err}");
    }

    public static CharacterSave? LoadCharacter() => Read<CharacterSave>(CharacterPath);
    public static void SaveCharacter(CharacterSave c) => Write(CharacterPath, c);
    public static WorldSave? LoadWorld() => Read<WorldSave>(WorldPath);
    public static void SaveWorld(WorldSave w) => Write(WorldPath, w);
    public static void DeleteWorld() { if (Enabled && FileAccess.FileExists(WorldPath)) DirAccess.RemoveAbsolute(WorldPath); }

    public static HashSet<string> SeenEndings() => Read<HashSet<string>>(EndingsPath) ?? new();
    public static void MarkEndingSeen(string id)
    {
        var seen = SeenEndings();
        if (seen.Add(id)) Write(EndingsPath, seen);
    }

    /// Host: clamp a joining player's saved progress to sane values (friends' saves are trusted, but not broken data).
    public static (int Level, int Xp, Dictionary<string, int> Bag, Dictionary<string, string> Gear) Sanitize(CharacterSave? c)
    {
        if (c == null) return (1, 0, new(), new());
        var bag = (c.Bag ?? new()).Where(b => ItemDef.Get(b.Key) != null && b.Value > 0).ToDictionary(b => b.Key, b => Mathf.Min(b.Value, 999));
        var gear = (c.Gear ?? new()).Where(g => ItemDef.Get(g.Value)?.Slot == g.Key).ToDictionary(g => g.Key, g => g.Value);
        return (Mathf.Clamp(c.Level, 1, 99), Mathf.Clamp(c.Xp, 0, 100000), bag, gear);
    }
}
