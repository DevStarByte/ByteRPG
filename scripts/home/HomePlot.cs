using Godot;

namespace Bytebloom;

/// The party's shared home: furniture can be placed anywhere inside this square.
[Tool, GlobalClass]
public partial class HomePlot : Prop
{
    [Export(PropertyHint.Range, "3,12,0.5")]
    public float Size
    {
        get => _size;
        set
        {
            _size = value;
            Rebuild();
        }
    }

    float _size = 6;

    public bool Contains(Vector3 p)
    {
        var local = ToLocal(p);
        return Mathf.Abs(local.X) < Size / 2 - 0.3f && Mathf.Abs(local.Z) < Size / 2 - 0.3f;
    }

    protected override void Build(Node3D g)
    {
        AddToGroup("home_plot");
        var deck = new Color("#e8c9a0");
        Toon.Add(g, new BoxMesh { Size = new Vector3(Size, 0.06f, Size) }, deck, Vector3.Up * 0.03f, false);
        var h = Size / 2;
        for (var i = -h + 0.5f; i < h; i += 0.5f) // deck boards
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.015f, 0.065f, Size) }, deck.Darkened(0.12f),
                new Vector3(i, 0.035f, 0), false);
        foreach (var (pos, along) in new[]
                 {
                     (new Vector3(0, 0, -h), true), (new Vector3(-h, 0, 0), false), (new Vector3(h, 0, 0), false)
                 }) // open toward the plaza (+Z)
        {
            foreach (var y in new[] { 0.35f, 0.62f }) // two rails
                Toon.Add(g,
                    new BoxMesh { Size = along ? new Vector3(Size, 0.07f, 0.06f) : new Vector3(0.06f, 0.07f, Size) },
                    Toon.Cream, pos + Vector3.Up * y);
            for (var i = -h; i <= h + 0.01f; i += 0.5f) // round-topped pickets
            {
                var at = pos + (along ? new Vector3(i, 0, 0) : new Vector3(0, 0, i));
                Toon.Add(g, new BoxMesh { Size = new Vector3(0.12f, 0.7f, 0.05f) }, Toon.Cream, at + Vector3.Up * 0.35f)
                    .Rotation = along ? Vector3.Zero : new Vector3(0, Mathf.Pi / 2, 0);
                Toon.Add(g, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.06f, Height = 0.05f, RadialSegments = 12 },
                        Toon.Cream, at + Vector3.Up * 0.7f).Rotation =
                    along ? new Vector3(Mathf.Pi / 2, 0, 0) : new Vector3(0, 0, Mathf.Pi / 2);
            }
        }

        Post(g, 0.05f, 1.1f, new Vector3(-h + 0.9f, 0, h));
        Board(g, new Vector2(1.1f, 0.42f), new Vector3(-h + 0.9f, 1.3f, h), Toon.Pink);
        g.AddChild(new Label3D
        {
            Text = L.T("Sign_OurHome"), Position = new Vector3(-h + 0.9f, 1.3f, h + 0.09f), FontSize = 24,
            PixelSize = 0.008f, Modulate = Toon.Ink, OutlineSize = 0
        });
    }
}