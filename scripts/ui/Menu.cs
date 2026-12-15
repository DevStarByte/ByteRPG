using System;
using Godot;

namespace ByteRPG;

/// Title screen and character creator: name, species, color, hat, class, then Solo / Host / Join.
public partial class Menu : Control
{
    public Action<string, string, Look, string>? Start; // mode, name, look, ip
    public Action? Back;
    public string Status = "";
    public static string LastName = "Bun";
    public static Look LastLook;
    LineEdit _name = null!, _ip = null!;
    Look _look = LastLook;
    Label _classDesc = null!;
    readonly Button[] _swatches = new Button[Toon.PlayerColors.Length];
    readonly Button[] _outfitSwatches = new Button[Toon.PlayerColors.Length];
    Node3D _stage = null!;
    Chibi? _preview;
    Pet? _petPreview;

    public override void _Ready()
    {
        Theme = Ui.Cute(11);
        // see-through panel on the left; the live town (MenuBackdrop) shows around it
        var panel = new Panel { Position = new Vector2(6, 14), Size = new Vector2(230, 252) };
        panel.AddThemeStyleboxOverride("panel", Ui.Panel(Ui.Paper with { A = 0.94f }));
        AddChild(panel);
        StickerTab.For(panel, L.T("Menu_Title"), Ui.Bubblegum);
        AddPreview();

        var box = new VBoxContainer { Position = new Vector2(16, 30), CustomMinimumSize = new Vector2(200, 0) };
        box.AddThemeConstantOverride("separation", 2);
        AddChild(box);
        // Back is a small sticker on the panel's top edge, opposite the title tab
        var back = Btn(L.T("Ui_Back"), () => Back?.Invoke(), false);
        back.Position = new Vector2(176, 4);
        back.Rotation = 0.05f;
        AddChild(back);
        if (Status != "")
        {
            var status = new Label { Text = Status };
            status.AddThemeColorOverride("font_color", new Color("#c0446e"));
            box.AddChild(status);
        }

        _name = new LineEdit { PlaceholderText = L.T("Menu_NamePlaceholder"), MaxLength = Game.MaxName, Text = LastName };
        box.AddChild(_name);
        box.AddChild(Cycler(L.T("Menu_Look"), Look.SpeciesNames, () => _look.Species, v => _look = _look with { Species = v }));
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
        box.AddChild(Cycler(L.T("Menu_Hat"), Look.HatNames, () => _look.Hat, v => _look = _look with { Hat = v }));
        box.AddChild(Cycler(L.T("Menu_Outfit"), Look.OutfitNames, () => _look.Outfit, v => _look = _look with { Outfit = v }));
        var outfitColors = new HBoxContainer();
        outfitColors.AddThemeConstantOverride("separation", 4);
        box.AddChild(outfitColors);
        for (var i = 0; i < _outfitSwatches.Length; i++)
        {
            var idx = i;
            var b = _outfitSwatches[i] = new Button { CustomMinimumSize = new Vector2(19, 9) };
            b.Pressed += () => { _look = _look with { OutfitColor = idx }; Changed(); };
            outfitColors.AddChild(b);
        }
        box.AddChild(Cycler(L.T("Menu_Pet"), Pet.Names, () => _look.Pet, v => _look = _look with { Pet = v }));
        var classNames = Array.ConvertAll(ClassDef.All, c => c.Name);
        box.AddChild(Cycler(L.T("Menu_Class"), classNames, () => _look.Class, v => _look = _look with { Class = v }));
        // class blurb sits under the preview so the left column fits in 270px
        _classDesc = new Label { Position = new Vector2(250, 230), Size = new Vector2(220, 34), AutowrapMode = TextServer.AutowrapMode.WordSmart, HorizontalAlignment = HorizontalAlignment.Center };
        _classDesc.AddThemeColorOverride("font_color", Toon.Ink);
        _classDesc.AddThemeStyleboxOverride("normal", Ui.Sticker(Ui.Paper with { A = 0.94f }, 10, 3, 8, 3));
        AddChild(_classDesc);

        var row = new HBoxContainer();
        box.AddChild(row);
        row.AddChild(Btn(L.T("Menu_Solo"), () => Go("solo")));
        row.AddChild(Btn(L.T("Menu_Host"), () => Go("host")));
        var join = new HBoxContainer();
        box.AddChild(join);
        _ip = new LineEdit { Text = "127.0.0.1", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        join.AddChild(_ip);
        join.AddChild(Btn(L.T("Menu_Join"), () => Go("join")));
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
        _classDesc.Text = L.T("Menu_ClassDesc", _look.ClassDef.Desc, _look.ClassDef.MaxHp);
        Swatches(_swatches, _look.Color, c => c);
        Swatches(_outfitSwatches, _look.OutfitColor, c => c.Darkened(0.15f));
        _outfitSwatches[0].GetParent<Control>().Visible = _look.Outfit != 0 || _look.Hat == 5;
        _preview?.QueueFree();
        _preview = new Chibi(_look) { RotationDegrees = new Vector3(0, 180, 0) };
        _stage.AddChild(_preview);
        _petPreview?.QueueFree();
        _petPreview = null;
        if (_look.Pet != 0)
        {
            _petPreview = new Pet { Look = _look };
            _stage.AddChild(_petPreview);
        }
    }

    static void Swatches(Button[] buttons, int selected, Func<Color, Color> tint)
    {
        for (var j = 0; j < buttons.Length; j++)
        {
            var sb = new StyleBoxFlat { BgColor = tint(Toon.PlayerColors[j]), BorderColor = Toon.Ink };
            sb.SetBorderWidthAll(j == selected ? 2 : 0);
            sb.SetCornerRadiusAll(3);
            foreach (var s in new[] { "normal", "hover", "pressed", "focus" }) buttons[j].AddThemeStyleboxOverride(s, sb);
        }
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
