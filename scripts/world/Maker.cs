using Godot;

namespace ByteRPG;

/// An overnight machine on the farm (see Makers): a preserves jar or a cheese press. It fills up while working and
/// sparkles when it's ready. Give every Maker its own node name, without underscores: its state is saved by name.
[Tool, GlobalClass]
public partial class Maker : Prop
{
    string _kind = "jar";
    string _look = "";
    double _t;

    [Export(PropertyHint.Enum, "jar,press")]
    public string Kind
    {
        get => _kind;
        set
        {
            _kind = value;
            Rebuild();
        }
    }

    public string Title => L.T(Kind == "jar" ? "Maker_Jar" : "Maker_Press");

    static Game? Game(Node n) => n.GetTree()?.Root.GetNodeOrNull<Game>("Main/Game");

    /// Redraw when this machine's state changes (empty, working, ready).
    public override void _Process(double delta)
    {
        if (Engine.IsEditorHint() || (_t += delta) < 0.5) return;
        _t = 0;
        var look = Look();
        if (look == _look) return;
        _look = look;
        Rebuild();
    }

    string Look()
    {
        if (Game(this) is not { } g) return "";
        var s = Makers.State(g.Story.Vars, Name);
        return s.Out == null ? "" : g.Sky.DayCount > s.Day ? "ready:" + s.Out : "work:" + s.Out;
    }

    protected override void Build(Node3D g)
    {
        AddToGroup("maker");
        var look = Engine.IsEditorHint() ? "" : Look();
        var fill = look.Split(':') is [_, var item] && ItemDef.Get(item) is { } def ? def.Color : (Color?)null;
        var wood = new Color("#c9a27e");
        if (Kind == "jar")
        {
            Toon.Add(g, new CylinderMesh { TopRadius = 0.38f, BottomRadius = 0.42f, Height = 0.9f, RadialSegments = 12 },
                new Color("#d8ecf4"), Vector3.Up * 0.45f);
            if (fill is { } c)
                Toon.Add(g, new CylinderMesh { TopRadius = 0.34f, BottomRadius = 0.36f, Height = 0.6f, RadialSegments = 12 },
                    c, Vector3.Up * 0.35f, false);
            Toon.Add(g, new CylinderMesh { TopRadius = 0.3f, BottomRadius = 0.4f, Height = 0.14f, RadialSegments = 12 },
                Toon.Pink, Vector3.Up * 0.97f); // lid
        }
        else
        {
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.9f, 0.7f, 0.7f) }, wood, Vector3.Up * 0.35f);
            if (fill is { } c)
                Toon.Add(g, new CylinderMesh { TopRadius = 0.25f, BottomRadius = 0.25f, Height = 0.2f, RadialSegments = 10 },
                    c, Vector3.Up * 0.8f);
            foreach (var x in new[] { -0.35f, 0.35f })
                Toon.Add(g, new BoxMesh { Size = new Vector3(0.08f, 1.0f, 0.08f) }, wood.Darkened(0.2f), new Vector3(x, 0.9f, 0));
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.9f, 0.1f, 0.2f) }, wood.Darkened(0.2f), Vector3.Up * 1.4f);
            Toon.Add(g, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.04f, Height = 0.5f, RadialSegments = 6 },
                Toon.Ink.Lightened(0.3f), Vector3.Up * 1.15f);
        }

        if (look.StartsWith("ready"))
            g.AddChild(new Label3D
            {
                Text = "✦", Position = Vector3.Up * 1.6f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = 40, OutlineSize = 8, PixelSize = 0.01f, Modulate = Toon.Butter, OutlineModulate = Toon.Ink,
            });
        Solid(g, new CylinderShape3D { Radius = 0.45f, Height = 1 }, Vector3.Up * 0.5f);
    }
}
