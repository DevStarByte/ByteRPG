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
    }

    protected virtual void Build(Node3D g)
    {
    }

    /// Seasonal props (group "seasonal") rebuild with the new season's colors.
    public void Reseason() => Rebuild();

    protected static void Solid(Node3D parent, Shape3D shape, Vector3 pos, uint layer = FollowCam.WorldLayer)
    {
        var body = new StaticBody3D { Position = pos, CollisionLayer = layer, CollisionMask = 0 };
        body.AddChild(new CollisionShape3D { Shape = shape });
        parent.AddChild(body);
    }
}