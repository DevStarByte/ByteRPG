using System;
using Godot;

namespace ByteRPG;

/// Title screen and character creator: name, species, color, hat, class, then Solo / Host / Join.
public partial class Menu : Control
{
    public Action<string, string, Look, string>? Start; // mode, name, look, ip
    public string Status = "";
    public static string LastName = "Bun";
    public static Look LastLook;
    LineEdit _name = null!, _ip = null!;
    Look _look = LastLook;
    Label _classDesc = null!;
    readonly Button[] _swatches = new Button[Toon.PlayerColors.Length];
    Node3D _stage = null!;
    Chibi? _preview;

    public override void _Ready()
    {
        Theme = new Theme { DefaultFontSize = 11 };
        AddChild(new ColorRect { Color = new Color("#cfe8ff") });
        GetChild<Control>(0).SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddPreview();

        var box = new VBoxContainer { Position = new Vector2(16, 10), CustomMinimumSize = new Vector2(200, 0) };
        box.AddThemeConstantOverride("separation", 3);
        AddChild(box);
        var title = new Label { Text = "ByteRPG" };
        title.AddThemeFontSizeOverride("font_size", 22);
        title.AddThemeColorOverride("font_color", Toon.Ink);
        box.AddChild(title);
        if (Status != "")
        {
            var status = new Label { Text = Status };
            status.AddThemeColorOverride("font_color", new Color("#c0446e"));
            box.AddChild(status);
        }

        _name = new LineEdit { PlaceholderText = "Your name", MaxLength = Game.MaxName, Text = LastName };
        box.AddChild(_name);
        box.AddChild(Cycler("Look", Look.SpeciesNames, () => _look.Species, v => _look = _look with { Species = v }));
        var colors = new HBoxContainer();
        colors.AddThemeConstantOverride("separation", 4);
        box.AddChild(colors);
        for (var i = 0; i < _swatches.Length; i++)
        {
            var idx = i;
            var b = _swatches[i] = new Button { CustomMinimumSize = new Vector2(19, 14) };
            b.Pressed += () => { _look = _look with { Color = idx }; Changed(); };
            colors.AddChild(b);
        }
        box.AddChild(Cycler("Hat", Look.HatNames, () => _look.Hat, v => _look = _look with { Hat = v }));
        var classNames = Array.ConvertAll(ClassDef.All, c => c.Name);
        box.AddChild(Cycler("Class", classNames, () => _look.Class, v => _look = _look with { Class = v }));
        _classDesc = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(200, 26) };
        _classDesc.AddThemeColorOverride("font_color", Toon.Ink);
        box.AddChild(_classDesc);

        var row = new HBoxContainer();
        box.AddChild(row);
        row.AddChild(Btn("Solo", () => Go("solo")));
        row.AddChild(Btn("Host", () => Go("host")));
        var join = new HBoxContainer();
        box.AddChild(join);
        _ip = new LineEdit { Text = "127.0.0.1", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        join.AddChild(_ip);
        join.AddChild(Btn("Join", () => Go("join")));
        Changed();
    }

    /// Right half: a small 3D stage in its own world showing the chibi turning slowly.
    void AddPreview()
    {
        // UI is laid out at 480x270 and scaled up; render the preview at real window pixels so it stays sharp.
        // shortcut: size is fixed when the menu opens, resizing the window while in the menu leaves it soft
        var s = Mathf.Max(1f, DisplayServer.WindowGetSize().Y / 270f);
        var holder = new SubViewportContainer { Position = new Vector2(240, 0), Scale = Vector2.One / s };
        AddChild(holder);
        var vp = new SubViewport { OwnWorld3D = true, TransparentBg = true, Size = (Vector2I)(new Vector2(240, 270) * s), Msaa3D = Viewport.Msaa.Msaa2X };
        holder.AddChild(vp);
        _stage = new Node3D();
        vp.AddChild(_stage);
        var env = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.ClearColor, AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("#b9a8e0"), AmbientLightEnergy = 0.55f };
        var cam = new Camera3D { Position = new Vector3(0, 1.2f, 3.9f), Fov = 40, Environment = env };
        vp.AddChild(cam);
        cam.LookAt(new Vector3(0, 0.75f, 0));
        var sun = new DirectionalLight3D { LightColor = new Color("#fff4e0"), LightEnergy = 1.1f };
        vp.AddChild(sun);
        sun.RotationDegrees = new Vector3(-40, -30, 0);
        Toon.Add(vp.GetChild<Node3D>(0), new CylinderMesh { TopRadius = 0.8f, BottomRadius = 0.8f, Height = 0.08f, RadialSegments = 14 }, Toon.Grass, new Vector3(0, -0.04f, 0), false);
    }

    public override void _Process(double delta) => _stage.RotateY((float)delta * 0.6f);

    HBoxContainer Cycler(string label, string[] options, Func<int> get, Action<int> set)
    {
        var row = new HBoxContainer();
        var name = new Label { Text = label, CustomMinimumSize = new Vector2(44, 0) };
        name.AddThemeColorOverride("font_color", Toon.Ink);
        row.AddChild(name);
        var value = new Label { HorizontalAlignment = HorizontalAlignment.Center, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        value.AddThemeColorOverride("font_color", Toon.Ink);
        void Step(int d) { set((get() + d + options.Length) % options.Length); Changed(); }
        row.AddChild(Btn("<", () => Step(-1), false));
        row.AddChild(value);
        row.AddChild(Btn(">", () => Step(1), false));
        Refresh += () => value.Text = options[get()];
        return row;
    }

    event Action? Refresh;

    void Changed()
    {
        Refresh?.Invoke();
        _classDesc.Text = $"{_look.ClassDef.Desc} ({_look.ClassDef.MaxHp} HP)";
        for (var j = 0; j < _swatches.Length; j++)
        {
            var sb = new StyleBoxFlat { BgColor = Toon.PlayerColors[j], BorderColor = Toon.Ink };
            sb.SetBorderWidthAll(j == _look.Color ? 2 : 0);
            sb.SetCornerRadiusAll(3);
            foreach (var s in new[] { "normal", "hover", "pressed", "focus" }) _swatches[j].AddThemeStyleboxOverride(s, sb);
        }
        _preview?.QueueFree();
        _preview = new Chibi(_look) { RotationDegrees = new Vector3(0, 180, 0) };
        _stage.AddChild(_preview);
    }

    static Button Btn(string text, Action a, bool expand = true)
    {
        var b = new Button { Text = text, SizeFlagsHorizontal = expand ? SizeFlags.ExpandFill : SizeFlags.ShrinkBegin };
        b.Pressed += a;
        return b;
    }

    void Go(string mode)
    {
        LastName = _name.Text;
        LastLook = _look;
        Start?.Invoke(mode, _name.Text, _look, _ip.Text.Trim());
    }
}
