using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ByteRPG;

/// Character creator: name, then a Body tab (species, color, eyes, face) and a Clothes tab (hat, outfit,
/// accessory, pet), the class, then Solo / Host / Join. Pets show only once befriended in play (Pets).
public partial class Menu : Control
{
    public Action<string, string, Look, string>? Start; // mode, name, look, ip
    public Action? Back, SlotChanged;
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
    readonly CharacterSave? _save = Save.LoadCharacter();
    HashSet<int> _pets = new();
    bool Locked(int pet) => pet != 0 && !_pets.Contains(pet);

    /// Name and look from the current save slot (a fresh default character if the slot is empty).
    public static void LoadLast()
    {
        var c = Save.LoadCharacter();
        LastName = c?.Name ?? "Bun";
        LastLook = c != null ? Look.Unpack(c.Look) : default;
    }

    public override void _Ready()
    {
        Theme = Ui.Cute(11);
        // see-through panel on the left; the live town (MenuBackdrop) shows around it
        var panel = _panel = new Panel { Position = new Vector2(6, 14) };
        panel.AddThemeStyleboxOverride("panel", Ui.Panel(Ui.Paper with { A = 0.94f }));
        AddChild(panel);
        StickerTab.For(panel, L.T("Menu_Title"), Ui.Bubblegum);
        AddPreview();

        // the left column scrolls if the screen is short (16:10 is taller, so it only grows there)
        _scroll = new ScrollContainer { Position = new Vector2(16, 30), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        AddChild(_scroll);
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(200, 0) };
        box.AddThemeConstantOverride("separation", 2);
        _scroll.AddChild(box);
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

        // every saved slot, the current one even if not saved yet, and one fresh slot at the end for a new game
        var used = Save.UsedSlots();
        var slotIds = used.Append(Save.Slot).Append(used.Count == 0 ? 1 : used.Max() + 1).Distinct().Order().ToArray();
        var slots = slotIds.Select(i => $"{i} · {Save.PeekCharacter(i)?.Name ?? L.T("Menu_SaveEmpty")}").ToArray();
        // on its own sticker above the preview: the left panel has no room left (270px tall UI)
        var slotSticker = _slotSticker = new PanelContainer { CustomMinimumSize = new Vector2(220, 0) };
        slotSticker.AddThemeStyleboxOverride("panel", Ui.Sticker(Ui.Paper with { A = 0.94f }, 10, 3, 8, 3));
        AddChild(slotSticker);
        var slotRow = Cycler(L.T("Menu_Save"), slots, () => Array.IndexOf(slotIds, Save.Slot), v => UseSlot(slotIds[v]));
        slotSticker.AddChild(slotRow);
        if (used.Contains(Save.Slot))
        {
            // two presses so a stray click can't wipe a farm
            Button del = null!;
            del = Btn(L.T("Menu_SaveDelete"), () =>
            {
                if (del.Text != L.T("Menu_SaveDeleteSure"))
                {
                    del.Text = L.T("Menu_SaveDeleteSure");
                    return;
                }
                Save.DeleteSlot(Save.Slot);
                UseSlot(Save.UsedSlots().FirstOrDefault(1));
            }, false);
            slotRow.AddChild(del);
        }

        _name = new LineEdit
            { PlaceholderText = L.T("Menu_NamePlaceholder"), MaxLength = Game.MaxName, Text = LastName };
        box.AddChild(_name);
        _pets = Pets.Owned(_save);

        // two tabs share the middle of the panel
        var tabs = new HBoxContainer();
        tabs.AddThemeConstantOverride("separation", 4);
        box.AddChild(tabs);
        var bodyPage = new VBoxContainer();
        var clothesPage = new VBoxContainer { Visible = false };
        foreach (var page in new[] { bodyPage, clothesPage })
        {
            page.AddThemeConstantOverride("separation", 2);
            box.AddChild(page);
        }

        var bodyTab = new Button
        {
            Text = L.T("Menu_TabBody"), ToggleMode = true, ButtonPressed = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        var clothesTab = new Button
            { Text = L.T("Menu_TabClothes"), ToggleMode = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var group = new ButtonGroup();
        bodyTab.ButtonGroup = clothesTab.ButtonGroup = group;
        bodyTab.Pressed += () => (bodyPage.Visible, clothesPage.Visible) = (true, false);
        clothesTab.Pressed += () => (bodyPage.Visible, clothesPage.Visible) = (false, true);
        tabs.AddChild(bodyTab);
        tabs.AddChild(clothesTab);

        bodyPage.AddChild(Cycler(L.T("Menu_Look"), Look.SpeciesNames, () => _look.Species,
            v => _look = _look with { Species = v }));
        var colors = new HBoxContainer();
        colors.AddThemeConstantOverride("separation", 4);
        bodyPage.AddChild(colors);
        for (var i = 0; i < _swatches.Length; i++)
        {
            var idx = i;
            var b = _swatches[i] = new Button { CustomMinimumSize = new Vector2(19, 14) };
            b.Pressed += () =>
            {
                _look = _look with { Color = idx };
                Changed();
            };
            colors.AddChild(b);
        }

        bodyPage.AddChild(Cycler(L.T("Menu_Eyes"), Look.EyeNames, () => _look.Eyes,
            v => _look = _look with { Eyes = v }));
        bodyPage.AddChild(Cycler(L.T("Menu_Face"), Look.MarkNames, () => _look.Marks,
            v => _look = _look with { Marks = v }));
        clothesPage.AddChild(Cycler(L.T("Menu_Hat"), Look.HatNames, () => _look.Hat,
            v => _look = _look with { Hat = v }));
        clothesPage.AddChild(Cycler(L.T("Menu_Outfit"), Look.OutfitNames, () => _look.Outfit,
            v => _look = _look with { Outfit = v }));
        var outfitColors = new HBoxContainer();
        outfitColors.AddThemeConstantOverride("separation", 4);
        clothesPage.AddChild(outfitColors);
        for (var i = 0; i < _outfitSwatches.Length; i++)
        {
            var idx = i;
            var b = _outfitSwatches[i] = new Button { CustomMinimumSize = new Vector2(19, 9) };
            b.Pressed += () =>
            {
                _look = _look with { OutfitColor = idx };
                Changed();
            };
            outfitColors.AddChild(b);
        }

        clothesPage.AddChild(Cycler(L.T("Menu_Extra"), Look.AccessoryNames, () => _look.Accessory,
            v => _look = _look with { Accessory = v }));
        // not-yet-befriended pets show as ??? with how to befriend them below the preview
        var petNames = Pet.Names.Select((n, i) => Locked(i) ? "? ? ?" : n).ToArray();
        clothesPage.AddChild(Cycler(L.T("Menu_Pet"), petNames, () => _look.Pet, v => _look = _look with { Pet = v }));
        var classNames = Array.ConvertAll(ClassDef.All, c => c.Name);
        box.AddChild(Cycler(L.T("Menu_Class"), classNames, () => _look.Class, v => _look = _look with { Class = v }));
        // class blurb sits under the preview so the left column fits in 270px
        _classDesc = new Label
        {
            Size = new Vector2(220, 34),
            AutowrapMode = TextServer.AutowrapMode.WordSmart, HorizontalAlignment = HorizontalAlignment.Center
        };
        _classDesc.AddThemeColorOverride("font_color", Toon.Ink);
        _classDesc.AddThemeStyleboxOverride("normal", Ui.Sticker(Ui.Paper with { A = 0.94f }, 10, 3, 8, 3));
        AddChild(_classDesc);

        var row = new HBoxContainer();
        box.AddChild(row);
        row.AddChild(Btn(L.T("Menu_Solo"), () => Go("solo")));
        row.AddChild(Btn(L.T("Menu_Host"), () => Go(Steam.Ready ? "steam-host" : "host")));
        var join = new HBoxContainer();
        box.AddChild(join);
        _ip = new LineEdit { Text = "127.0.0.1", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        join.AddChild(_ip);
        join.AddChild(Btn(L.T("Menu_Join"), () => Go("join")));
        Changed();
        Ui.FocusFirst(box);
    }

    Panel _panel = null!;
    ScrollContainer _scroll = null!;
    PanelContainer _slotSticker = null!;
    Vector2 _laidOutFor;

    /// Left column, then the preview with the save slot above and the class blurb below it in the rest of the
    /// screen. shortcut: the creator needs at least 480x270, so at a big UI size it scales itself back down to
    /// fit; give it a one-column layout if a big creator matters.
    void Layout()
    {
        _laidOutFor = Ui.Screen;
        var k = Mathf.Min(1, Mathf.Min(Ui.Screen.X / 480, Ui.Screen.Y / 270));
        SetAnchorsPreset(LayoutPreset.TopLeft);
        Scale = Vector2.One * k;
        Size = Ui.Screen / k;
        var (w, h) = (Size.X - 240, Size.Y);
        _panel.Size = new Vector2(230, h - 18);
        _scroll.Size = new Vector2(210, h - 42);
        _slotSticker.Position = new Vector2(240 + (w - 220) / 2, 14);
        _classDesc.Position = new Vector2(240 + (w - 220) / 2, h - 40);
        _holder.Position = new Vector2(240, 0);
        FitPreview();
    }

    SubViewportContainer _holder = null!;
    SubViewport _vp = null!;

    public override void _ExitTree() => GetTree().Root.SizeChanged -= FitPreview;

    /// The UI is scaled up to the window; render the preview at real window pixels so it stays sharp.
    void FitPreview()
    {
        if (Size.Y < 1) return;
        var s = Mathf.Max(1f, DisplayServer.WindowGetSize().Y / Size.Y);
        _holder.Scale = Vector2.One / s;
        _vp.Size = (Vector2I)(new Vector2(Size.X - 240, Size.Y) * s);
    }

    /// Right half: a small 3D stage in its own world showing the chibi turning slowly.
    void AddPreview()
    {
        _holder = new SubViewportContainer { Position = new Vector2(240, 0) };
        AddChild(_holder);
        var vp = _vp = new SubViewport
        {
            OwnWorld3D = true, TransparentBg = true,
            Msaa3D = Viewport.Msaa.Msaa2X
        };
        _holder.AddChild(vp);
        FitPreview();
        GetTree().Root.SizeChanged += FitPreview;
        _stage = new Node3D();
        vp.AddChild(_stage);
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.ClearColor,
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("#b9a8e0"),
            AmbientLightEnergy = 0.55f
        };
        var cam = new Camera3D { Position = new Vector3(0, 1.4f, 5.2f), Fov = 40, Environment = env };
        vp.AddChild(cam);
        cam.LookAt(new Vector3(0, 0.75f, 0));
        var sun = new DirectionalLight3D { LightColor = new Color("#fff4e0"), LightEnergy = 1.1f };
        vp.AddChild(sun);
        sun.RotationDegrees = new Vector3(-40, -30, 0);
        Toon.Add(vp.GetChild<Node3D>(0),
            new CylinderMesh { TopRadius = 0.8f, BottomRadius = 0.8f, Height = 0.08f, RadialSegments = 14 }, Toon.Grass,
            new Vector3(0, -0.04f, 0), false);
    }

    public override void _Process(double delta)
    {
        _stage.RotateY((float)delta * 0.6f);
        if (Ui.Screen != _laidOutFor) Layout(); // also the first frame, after Main anchored us
    }

    HBoxContainer Cycler(string label, string[] options, Func<int> get, Action<int> set)
    {
        var row = new HBoxContainer();
        var name = new Label { Text = label, CustomMinimumSize = new Vector2(44, 0) };
        name.AddThemeColorOverride("font_color", Toon.Ink);
        row.AddChild(name);
        var value = new Label
            { HorizontalAlignment = HorizontalAlignment.Center, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        value.AddThemeColorOverride("font_color", Toon.Ink);

        void Step(int d)
        {
            set((get() + d + options.Length) % options.Length);
            Changed();
        }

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
        _classDesc.Text = Locked(_look.Pet)
            ? Pets.Hint(_look.Pet, _save?.Stats ?? new())
            : L.T("Menu_ClassDesc", _look.ClassDef.Desc, _look.ClassDef.MaxHp);
        Swatches(_swatches, _look.Color, c => c);
        Swatches(_outfitSwatches, _look.OutfitColor, c => c.Darkened(0.15f));
        _outfitSwatches[0].GetParent<Control>().Visible =
            _look.Outfit != 0 || _look.Hat is 5 or 7 or 8 || _look.Accessory == 4;
        _preview?.QueueFree();
        _preview = new Chibi(_look) { RotationDegrees = new Vector3(0, 180, 0) };
        _stage.AddChild(_preview);
        _petPreview?.QueueFree();
        _petPreview = null;
        if (_look.Pet != 0 && !Locked(_look.Pet))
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
            foreach (var s in new[] { "normal", "hover", "pressed", "focus" })
                buttons[j].AddThemeStyleboxOverride(s, sb);
        }
    }

    static Button Btn(string text, Action a, bool expand = true)
    {
        var b = new Button { Text = text, SizeFlagsHorizontal = expand ? SizeFlags.ExpandFill : SizeFlags.ShrinkBegin };
        b.Pressed += a;
        return b;
    }

    void Reopen() => SlotChanged?.Invoke();

    void UseSlot(int slot)
    {
        Save.Slot = slot;
        Settings.Save();
        LoadLast();
        CallDeferred(nameof(Reopen)); // rebuild everything (pets, stats) from the new slot
    }

    void Go(string mode)
    {
        LastName = _name.Text;
        LastLook = Locked(_look.Pet) ? _look with { Pet = 0 } : _look;
        Start?.Invoke(mode, _name.Text, LastLook, _ip.Text.Trim());
    }
}