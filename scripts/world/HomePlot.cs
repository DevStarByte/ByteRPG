using Godot;

namespace ByteRPG;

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
        var wood = new Color("#e8c9a0");
        Toon.Add(g, new BoxMesh { Size = new Vector3(Size, 0.06f, Size) }, wood, Vector3.Up * 0.03f, false);
        var h = Size / 2;
        foreach (var (pos, along) in new[]
                 {
                     (new Vector3(0, 0, -h), true), (new Vector3(-h, 0, 0), false), (new Vector3(h, 0, 0), false)
                 }) // open toward the plaza (+Z)
        {
            Toon.Add(g,
                new BoxMesh { Size = along ? new Vector3(Size, 0.08f, 0.08f) : new Vector3(0.08f, 0.08f, Size) },
                Toon.Cream, pos + Vector3.Up * 0.6f);
            for (var i = -h; i <= h + 0.01f; i += 1)
                Toon.Add(g, new BoxMesh { Size = new Vector3(0.1f, 0.8f, 0.1f) }, Toon.Cream,
                    pos + (along ? new Vector3(i, 0.4f, 0) : new Vector3(0, 0.4f, i)));
        }

        Toon.Add(g, new BoxMesh { Size = new Vector3(1.2f, 0.5f, 0.08f) }, Toon.Pink, new Vector3(-h + 0.9f, 1.3f, h));
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.08f, 1.1f, 0.08f) }, new Color("#c9a27e"),
            new Vector3(-h + 0.9f, 0.55f, h));
        g.AddChild(new Label3D
        {
            Text = L.T("Sign_OurHome"), Position = new Vector3(-h + 0.9f, 1.3f, h + 0.05f), FontSize = 24,
            PixelSize = 0.008f, Modulate = Toon.Ink, OutlineSize = 0
        });
    }
}