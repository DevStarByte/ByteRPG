using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ByteRPG;

// Editor-friendly town pieces. Each is a [Tool] node that rebuilds its meshes and colliders from its
// exported settings, in the editor and in game. Generated children have no owner, so scenes only save
// the node itself (position + settings), never the meshes.

[Tool]
public partial class Prop : Node3D
{
    Node3D? _gen;

    public override void _Ready() => Rebuild();

    protected void Rebuild()
    {
        if (!IsInsideTree()) return; // setters run during scene load; _Ready builds then
        _gen?.Free();
        _gen = new Node3D { Name = "_generated" };
        AddChild(_gen);
        Build(_gen);
        UseModel(_gen);
    }

    /// Model file that replaces this prop's look: res://assets/props/<ClassName>.glb (see assets/README.md).
    public string ModelPath => $"res://assets/props/{GetType().Name}.glb";

    /// If the model file exists, it takes the place of the meshes Build made; colliders, labels, particles and groups
    /// stay. A prop that built no meshes (a pop-up prop on an off day) stays empty.
    void UseModel(Node3D g)
    {
        if (!ResourceLoader.Exists(ModelPath)) return;
        var meshes = Looks(g).ToList();
        if (meshes.Count == 0) return;
        foreach (var m in meshes) m.Free();
        var model = GD.Load<PackedScene>(ModelPath).Instantiate<Node3D>();
        foreach (var mi in model.FindChildren("*", nameof(MeshInstance3D), true, false).Cast<MeshInstance3D>())
            for (var s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
            {
                // material name "noline" (set by tools/export_props.gd) means no outline, like Toon.Add(..., false)
                var src = mi.GetActiveMaterial(s);
                var albedo = (src as BaseMaterial3D)?.AlbedoColor ?? Colors.White;
                mi.SetSurfaceOverrideMaterial(s, Toon.Mat(albedo, src?.ResourceName != "noline"));
            }
        g.AddChild(model);
    }

    /// The meshes Build made for looks: not ones inside a collider or area.
    static IEnumerable<MeshInstance3D> Looks(Node n)
    {
        foreach (var c in n.GetChildren())
        {
            if (c is CollisionObject3D) continue;
            if (c is MeshInstance3D mi) yield return mi;
            foreach (var m in Looks(c)) yield return m;
        }
    }

    protected virtual void Build(Node3D g)
    {
    }

    /// Seasonal props (group "seasonal") rebuild with the new season's colors.
    public void Reseason() => Rebuild();

    // ---------- shared cozy parts (looks only) ----------

    protected static readonly Color Wood = new("#c9a27e");

    /// A round wooden post with a rounded cap.
    protected static void Post(Node3D g, float r, float h, Vector3 foot, Color? c = null)
    {
        var col = c ?? Wood.Darkened(0.15f);
        Toon.Add(g, new CylinderMesh { TopRadius = r, BottomRadius = r * 1.1f, Height = h, RadialSegments = 12 }, col,
            foot + Vector3.Up * h / 2);
        Toon.Add(g, new SphereMesh { Radius = r * 1.25f, Height = r * 1.6f, RadialSegments = 12, Rings = 6 },
            col.Lightened(0.1f), foot + Vector3.Up * h);
    }

    /// A board with a darker wooden frame around a face (notices, signs, exhibits).
    protected static void Board(Node3D g, Vector2 size, Vector3 center, Color face, Color? frame = null)
    {
        Toon.Add(g, new BoxMesh { Size = new Vector3(size.X + 0.16f, size.Y + 0.16f, 0.1f) },
            frame ?? Wood.Darkened(0.2f), center);
        Toon.Add(g, new BoxMesh { Size = new Vector3(size.X, size.Y, 0.04f) }, face, center + new Vector3(0, 0, 0.05f),
            false);
    }

    /// A round pin holding a note to a board.
    protected static void Pin(Node3D g, Vector3 at, Color c) =>
        Toon.Add(g, new SphereMesh { Radius = 0.035f, Height = 0.07f, RadialSegments = 8, Rings = 4 }, c, at, false);

    /// A striped awning over a stall, with a row of round scallops hanging off its front edge.
    protected static void Awning(Node3D g, float width, float y, float z, float tilt, Color a, Color b, int stripes = 6)
    {
        var w = width / stripes;
        for (var i = 0; i < stripes; i++)
        {
            var x = -width / 2 + w / 2 + i * w;
            var c = i % 2 == 0 ? a : b;
            Toon.Add(g, new BoxMesh { Size = new Vector3(w, 0.06f, 1.3f) }, c, new Vector3(x, y, z)).Rotation =
                new Vector3(tilt, 0, 0);
            // the front edge drops by sin(tilt) * half the depth
            var edge = new Vector3(x, y - Mathf.Sin(tilt) * 0.65f - 0.06f, z + Mathf.Cos(tilt) * 0.65f);
            Toon.Add(g, new SphereMesh { Radius = w / 2, Height = w * 0.7f, RadialSegments = 12, Rings = 6 }, c, edge)
                .Scale = new Vector3(1, 1, 0.25f);
        }
    }

    protected static void Solid(Node3D parent, Shape3D shape, Vector3 pos, uint layer = FollowCam.WorldLayer)
    {
        var body = new StaticBody3D { Position = pos, CollisionLayer = layer, CollisionMask = 0 };
        body.AddChild(new CollisionShape3D { Shape = shape });
        parent.AddChild(body);
    }
}