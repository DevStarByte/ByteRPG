using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Player settings, saved to user://settings.cfg and applied at start and whenever they change.
public static class Settings
{
    const string Path = "user://settings.cfg";
    public static bool Fullscreen, VSync = true, Shadows = true, ShowFps, InvertCamera;

    /// "" = the system language; otherwise a code from L.Languages.
    public static string Language = "";

    public static float RenderScale = 1;
    public static float UiScale = 1; // bigger = larger windows and text (fewer UI units on screen)
    public const float MinUi = 0.75f, MaxUi = 2f;

    /// Colour-blind filter over the whole screen: 0 off, 1 red-weak (protan), 2 green-weak (deutan), 3 blue-weak (tritan).
    public static int Colorblind;
    public static float CameraSpeed = 1;
    public static float CameraDistance = 9.5f; // mouse wheel / zoom keys change it in play too
    public const float MinDistance = 4, MaxDistance = 15;
    public static bool Footsteps = true;
    public static bool MuteUnfocused = true, ShowNames = true, ShowChat = true;
    public static bool Rumble = true, ToggleReel; // ToggleReel: tap F to switch the net between rising and sinking
    public static float MasterVolume = 1;
    public static float MusicVolume = 0.7f;
    public static int MaxFps; // 0 = no limit

    /// Keys the player moved, by action (see Inputs.Bind); everything else keeps its default.
    public static readonly Dictionary<string, Key> Keys = new();
    public static float SfxVolume = 0.8f;

    public static void Load()
    {
        var c = new ConfigFile();
        if (c.Load(Path) == Error.Ok)
        {
            Fullscreen = (bool)c.GetValue("video", "fullscreen", Fullscreen);
            VSync = (bool)c.GetValue("video", "vsync", VSync);
            Shadows = (bool)c.GetValue("video", "shadows", Shadows);
            RenderScale = Mathf.Clamp((float)c.GetValue("video", "render_scale", RenderScale), 0.5f, 1);
            UiScale = Mathf.Clamp((float)c.GetValue("video", "ui_scale", UiScale), MinUi, MaxUi);
            ShowFps = (bool)c.GetValue("video", "show_fps", ShowFps);
            CameraSpeed = Mathf.Clamp((float)c.GetValue("controls", "camera_speed", CameraSpeed), 0.25f, 3);
            InvertCamera = (bool)c.GetValue("controls", "invert_camera", InvertCamera);
            CameraDistance = Mathf.Clamp((float)c.GetValue("controls", "camera_distance", CameraDistance), MinDistance, MaxDistance);
            MuteUnfocused = (bool)c.GetValue("audio", "mute_unfocused", MuteUnfocused);
            Footsteps = (bool)c.GetValue("audio", "footsteps", Footsteps);
            ShowNames = (bool)c.GetValue("general", "show_names", ShowNames);
            ShowChat = (bool)c.GetValue("general", "show_chat", ShowChat);
            Rumble = (bool)c.GetValue("controls", "rumble", Rumble);
            ToggleReel = (bool)c.GetValue("controls", "toggle_reel", ToggleReel);
            MaxFps = Mathf.Max((int)c.GetValue("video", "max_fps", MaxFps), 0);
            Colorblind = Mathf.Clamp((int)c.GetValue("video", "colorblind", Colorblind), 0, 3);
            MasterVolume = Mathf.Clamp((float)c.GetValue("audio", "master", MasterVolume), 0, 1);
            MusicVolume = Mathf.Clamp((float)c.GetValue("audio", "music", MusicVolume), 0, 1);
            SfxVolume = Mathf.Clamp((float)c.GetValue("audio", "sfx", SfxVolume), 0, 1);
            Language = (string)c.GetValue("general", "language", Language);
            Bytebloom.Save.Slot = Mathf.Max((int)c.GetValue("general", "save_slot", 1), 1);
            if (c.HasSection("keys")) // after Inputs.Setup: put the saved keys over the defaults
                foreach (var a in c.GetSectionKeys("keys"))
                    if (Inputs.Rebindable.Contains(a))
                        Inputs.Bind(a, (Key)(long)c.GetValue("keys", a));
        }
    }

    public static void Save()
    {
        var c = new ConfigFile();
        c.SetValue("video", "fullscreen", Fullscreen);
        c.SetValue("video", "vsync", VSync);
        c.SetValue("video", "shadows", Shadows);
        c.SetValue("video", "render_scale", RenderScale);
        c.SetValue("video", "ui_scale", UiScale);
        c.SetValue("video", "show_fps", ShowFps);
        c.SetValue("controls", "camera_speed", CameraSpeed);
        c.SetValue("controls", "invert_camera", InvertCamera);
        c.SetValue("controls", "camera_distance", CameraDistance);
        c.SetValue("audio", "mute_unfocused", MuteUnfocused);
        c.SetValue("audio", "footsteps", Footsteps);
        c.SetValue("general", "show_names", ShowNames);
        c.SetValue("general", "show_chat", ShowChat);
        c.SetValue("controls", "rumble", Rumble);
        c.SetValue("controls", "toggle_reel", ToggleReel);
        c.SetValue("video", "max_fps", MaxFps);
        c.SetValue("video", "colorblind", Colorblind);
        c.SetValue("audio", "master", MasterVolume);
        c.SetValue("audio", "music", MusicVolume);
        foreach (var (a, k) in Keys) c.SetValue("keys", a, (long)k);
        c.SetValue("audio", "sfx", SfxVolume);
        c.SetValue("general", "language", Language);
        c.SetValue("general", "save_slot", Bytebloom.Save.Slot);
        c.Save(Path);
    }

    public static void Apply(SceneTree tree)
    {
        Audio.ApplyVolumes();
        tree.Root.ContentScaleFactor = UiScale;
        if (DisplayServer.GetName() == "headless") return;
        DisplayServer.WindowSetMode(Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
        DisplayServer.WindowSetVsyncMode(VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        tree.Root.Scaling3DScale = RenderScale;
        Engine.MaxFps = MaxFps;
        ApplyShadows(tree);
        ApplyColorblind(tree);
    }

    /// Daltonize: simulate what the eye misses (LMS cone space), then move that lost difference into colors it can tell apart.
    const string FilterShader = """
        shader_type canvas_item;
        uniform sampler2D screen : hint_screen_texture, filter_linear;
        uniform int mode;
        void fragment() {
            vec3 c = texture(screen, SCREEN_UV).rgb;
            float l = 17.8824 * c.r + 43.5161 * c.g + 4.11935 * c.b;
            float m = 3.45565 * c.r + 27.1554 * c.g + 3.86714 * c.b;
            float s = 0.0299566 * c.r + 0.184309 * c.g + 1.46709 * c.b;
            if (mode == 1) l = 2.02344 * m - 2.52581 * s;
            else if (mode == 2) m = 0.494207 * l + 1.24827 * s;
            else s = -0.395913 * l + 0.801109 * m;
            vec3 sim = vec3(0.0809444479 * l - 0.130504409 * m + 0.116721066 * s,
                            -0.0102485335 * l + 0.0540193266 * m - 0.113614708 * s,
                            -0.000365296938 * l - 0.00412161469 * m + 0.693511405 * s);
            vec3 e = c - sim;
            COLOR = vec4(clamp(c + vec3(0.0, 0.7 * e.r + e.g, 0.7 * e.r + e.b), 0.0, 1.0), 1.0);
        }
        """;

    /// The filter sits on its own canvas layer above everything (game and windows), on the root so it outlives scenes.
    static CanvasLayer? _filter;

    static void ApplyColorblind(SceneTree tree)
    {
        var layer = _filter;
        if (!GodotObject.IsInstanceValid(layer))
        {
            layer = new CanvasLayer { Name = "ColorFilter", Layer = 128 };
            var rect = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore, Material = new ShaderMaterial { Shader = new Shader { Code = FilterShader } } };
            rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            layer.AddChild(rect);
            tree.Root.CallDeferred(Node.MethodName.AddChild, layer); // Apply can run while the root is busy setting up
            _filter = layer;
        }
        layer!.Visible = Colorblind > 0;
        ((ShaderMaterial)layer.GetChild<ColorRect>(0).Material).SetShaderParameter("mode", Colorblind);
    }

    /// Every sun in the scene (current level, menu backdrop); called again after a level loads.
    public static void ApplyShadows(SceneTree tree)
    {
        foreach (var sun in tree.Root.FindChildren("*", nameof(DirectionalLight3D), true, false).OfType<DirectionalLight3D>())
            sun.ShadowEnabled = Shadows && !sun.IsInGroup("no_shadows");
        foreach (var we in tree.Root.FindChildren("*", nameof(WorldEnvironment), true, false).OfType<WorldEnvironment>())
            if (we.Environment is { } env)
            {
                env.SsaoEnabled = Shadows; // soft contact shadows under props and feet
                env.SsaoRadius = 1.2f;
                env.SsaoIntensity = 1.6f;
                env.SsaoLightAffect = 0.2f;
            }
    }

    /// A short buzz on every connected gamepad, unless rumble is off.
    public static void Buzz(float weak, float strong, float seconds)
    {
        if (!Rumble) return;
        foreach (var pad in Input.GetConnectedJoypads()) Input.StartJoyVibration(pad, weak, strong, seconds);
    }

    /// Camera turn amount for mouse/stick input, with sensitivity and invert applied.
    public static float CamTurn(float raw) => raw * CameraSpeed * (InvertCamera ? -1 : 1);
}
