using System;
using System.Collections.Generic;
using Godot;

namespace Bytebloom;

/// Drop-in art (see assets/README.md): a .glb or .ogg with the right name replaces the code look or sound, read
/// straight from the file, so it needs no Godot editor or import step. Looked up in order:
/// 1. UserDir (user://assets/): works in the installed game, where the game's own folder is read-only.
/// 2. The project's assets/ folder as plain files (running from source).
/// 3. The imported copy packed into an exported game.
/// Files are read once per game start: restart to see a new or changed file.
public static class Assets
{
    public static readonly string[] Folders =
        { "characters", "cosmetics/hats", "cosmetics/outfits", "cosmetics/accessories", "pets", "props", "audio/sfx", "audio/music" };

    public static string UserDir => ProjectSettings.GlobalizePath("user://assets");

    static readonly Dictionary<string, Func<Node3D>?> Models = new();
    static readonly Dictionary<string, AudioStream?> Sounds = new();

    static IEnumerable<string> Files(string path)
    {
        yield return $"user://assets/{path}";
        yield return $"res://assets/{path}";
    }

    /// Makes the empty folders in UserDir so players can see where files go.
    public static void MakeUserDir()
    {
        foreach (var f in Folders) DirAccess.MakeDirRecursiveAbsolute($"user://assets/{f}");
    }

    /// A new copy of the model at assets/<path>.glb, or null when there is none (keep the code look).
    public static Node3D? Model(string path)
    {
        if (!Models.TryGetValue(path, out var make)) Models[path] = make = FindModel(path + ".glb");
        return make?.Invoke();
    }

    static Func<Node3D>? FindModel(string path)
    {
        foreach (var f in Files(path))
        {
            if (!FileAccess.FileExists(f)) continue;
            var doc = new GltfDocument();
            var state = new GltfState();
            if (doc.AppendFromFile(f, state) == Error.Ok) return () => (Node3D)doc.GenerateScene(state);
            GD.PushWarning($"assets: can't read {f}, is it a valid .glb?");
        }
        var res = $"res://assets/{path}";
        if (!ResourceLoader.Exists(res)) return null;
        var scene = GD.Load<PackedScene>(res);
        return () => scene.Instantiate<Node3D>();
    }

    /// The sound at assets/<path>.ogg, or null when there is none (keep the synthesized one).
    public static AudioStream? Sound(string path)
    {
        if (Sounds.TryGetValue(path, out var s)) return s;
        foreach (var f in Files(path + ".ogg"))
            if (FileAccess.FileExists(f) && (s = AudioStreamOggVorbis.LoadFromFile(f)) != null) break;
        var res = $"res://assets/{path}.ogg";
        if (s == null && ResourceLoader.Exists(res)) s = GD.Load<AudioStream>(res);
        return Sounds[path] = s;
    }
}
