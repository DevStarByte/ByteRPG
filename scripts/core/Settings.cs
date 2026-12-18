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
    public const float MinUi = 0.75f, MaxUi = 1.5f;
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
