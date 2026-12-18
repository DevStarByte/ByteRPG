using Godot;

namespace Bytebloom;

/// A snowman villagers build in winter: three snowballs, coal eyes, a carrot nose, a scarf and twig arms.
/// Gone the rest of the year (it rebuilds with the season); always shown in the editor.
[Tool, GlobalClass]
public partial class Snowman : Prop
{
    [Export]
    public Color Scarf
    {
        get => _scarf;
        set
        {
            _scarf = value;
            Rebuild();
        }
    }

    Color _scarf = Toon.Pink;

    protected override void Build(Node3D g)
    {
        AddToGroup("seasonal");
        if (!Engine.IsEditorHint() && TownTree.Season != 3) return;
        Model(g, _scarf);
        Solid(g, new CylinderShape3D { Radius = 0.4f, Height = 1.7f }, Vector3.Up * 0.85f);
    }

    /// Just the look, no collider: also the snowman players roll and place (see HomeSnow).
    public static void Model(Node3D g, Color scarf)
    {
        var snow = new Color("#f4f8ff");
        Toon.Add(g, new SphereMesh { Radius = 0.45f, Height = 0.85f, RadialSegments = 16, Rings = 8 }, snow, Vector3.Up * 0.4f);
        Toon.Add(g, new SphereMesh { Radius = 0.33f, Height = 0.64f, RadialSegments = 16, Rings = 8 }, snow, Vector3.Up * 1.02f);
        Toon.Add(g, new SphereMesh { Radius = 0.25f, Height = 0.5f, RadialSegments = 16, Rings = 8 }, snow, Vector3.Up * 1.48f);
        foreach (var s in new[] { -1, 1 })
        {
            Toon.Add(g, new SphereMesh { Radius = 0.035f, Height = 0.07f, RadialSegments = 6, Rings = 3 }, Toon.Ink, new Vector3(s * 0.09f, 1.54f, -0.22f), false);
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.5f, 0.035f, 0.035f) }, Wood.Darkened(0.35f), new Vector3(s * 0.5f, 1.12f, 0), false)
                .Rotation = new Vector3(0, 0, s * 0.5f); // twig arms, up a little
        }
        Toon.Add(g, new CylinderMesh { TopRadius = 0, BottomRadius = 0.045f, Height = 0.22f, RadialSegments = 8 }, new Color("#ff9a4d"),
            new Vector3(0, 1.48f, -0.33f), false).Rotation = new Vector3(-Mathf.Pi / 2, 0, 0); // carrot nose, pointing forward (-Z)
        Toon.Add(g, new TorusMesh { InnerRadius = 0.2f, OuterRadius = 0.29f, Rings = 16, RingSegments = 8 }, scarf, Vector3.Up * 1.28f);
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.12f, 0.3f, 0.05f) }, scarf, new Vector3(0.14f, 1.15f, -0.27f)); // the loose end
    }
}
