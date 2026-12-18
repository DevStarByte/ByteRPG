using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Pastel palette and cached toon materials shared by everything in the world.
public static class Toon
{
    public static readonly Color Pink = new("#ffb3d1");
    public static readonly Color Peach = new("#ffd1b3");
    public static readonly Color Butter = new("#fff1a8");
    public static readonly Color Mint = new("#b8f0c8");
    public static readonly Color Sky = new("#b3dcff");
    public static readonly Color Lilac = new("#d6c2ff");
    public static readonly Color Cream = new("#fff8ec");
    public static readonly Color Grass = new("#a8e6a1");
    public static readonly Color Path = new("#f3dfc1");
    public static readonly Color Ink = new("#4a3a5c");
    public static readonly Color[] PlayerColors = { Pink, Peach, Butter, Mint, Sky, Lilac, Cream, new("#ffc8e8") };

    static readonly Shader ToonShader = GD.Load<Shader>("res://assets/shaders/toon.gdshader");
    static readonly Shader OutlineShader = GD.Load<Shader>("res://assets/shaders/outline.gdshader");
    static readonly Dictionary<(Color, bool), ShaderMaterial> Cache = new();

    /// Drop the cached materials before the engine shuts down (#41: Godot objects held by static C# fields
    /// during .NET shutdown crash the exit).
    public static void Release()
    {
        foreach (var m in Cache.Values) m.Dispose();
        Cache.Clear();
    }

    public static ShaderMaterial Mat(Color c, bool outline = true)
    {
        if (Cache.TryGetValue((c, outline), out var m)) return m;
        m = new ShaderMaterial { Shader = ToonShader };
        m.SetShaderParameter("albedo", c);
        if (outline)
        {
            var o = new ShaderMaterial { Shader = OutlineShader };
            o.SetShaderParameter("color", c.Darkened(0.55f));
            m.NextPass = o;
        }

        return Cache[(c, outline)] = m;
    }

    /// The ground: stronger painted variation plus soft dabs (grass, snow, cave floor). Not cached: one per level.
    public static ShaderMaterial Ground(Color c)
    {
        var m = new ShaderMaterial { Shader = ToonShader };
        m.SetShaderParameter("albedo", c);
        m.SetShaderParameter("grain", 0.14f);
        m.SetShaderParameter("dabs", 0.1f);
        return m;
    }

    /// Drop-in model (Assets.Model, assets/<path>.glb): adds it to parent in the toon look and returns it, else null
    /// (the caller then builds its code look). See assets/README.md for every path.
    public static Node3D? Model(string path, Node parent, Dictionary<string, Color>? tints = null)
    {
        var model = Assets.Model(path);
        if (model == null) return null;
        Restyle(model, tints);
        parent.AddChild(model);
        return model;
    }

    /// Gives every surface of an imported model (assets/*.glb) the toon look, keeping its base color. A material named
    /// "noline" gets no outline; a material named in tints gets that color instead (characters: "Body", "Accent").
    public static void Restyle(Node model, Dictionary<string, Color>? tints = null)
    {
        foreach (var mi in model.FindChildren("*", nameof(MeshInstance3D), true, false).Cast<MeshInstance3D>())
            for (var s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
            {
                var src = mi.GetActiveMaterial(s);
                var name = src?.ResourceName ?? "";
                var c = tints != null && tints.TryGetValue(name, out var t) ? t : (src as BaseMaterial3D)?.AlbedoColor ?? Colors.White;
                mi.SetSurfaceOverrideMaterial(s, Mat(c, name != "noline"));
            }
    }

    /// Adds a primitive mesh with a toon material as a child of parent.
    public static MeshInstance3D Add(Node3D parent, PrimitiveMesh mesh, Color c, Vector3 pos, bool outline = true)
    {
        mesh.Material = Mat(c, outline);
        var mi = new MeshInstance3D { Mesh = mesh, Position = pos };
        parent.AddChild(mi);
        return mi;
    }
}
