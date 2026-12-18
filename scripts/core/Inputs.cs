using System.Linq;
using Godot;

namespace Bytebloom;

/// Input actions defined in code (keyboard + gamepad) instead of hand-editing project.godot event blobs.
public static class Inputs
{
    public static void Setup()
    {
        Key("move_left", Godot.Key.A, Godot.Key.Left);
        Axis("move_left", JoyAxis.LeftX, -1);
        Key("move_right", Godot.Key.D, Godot.Key.Right);
        Axis("move_right", JoyAxis.LeftX, 1);
        Key("move_forward", Godot.Key.W, Godot.Key.Up);
        Axis("move_forward", JoyAxis.LeftY, -1);
        Key("move_back", Godot.Key.S, Godot.Key.Down);
        Axis("move_back", JoyAxis.LeftY, 1);
        Key("cam_left", Godot.Key.Q);
        Axis("cam_left", JoyAxis.RightX, -1);
        Key("cam_right", Godot.Key.E);
        Axis("cam_right", JoyAxis.RightX, 1);
        Key("attack", Godot.Key.Space);
        Button("attack", JoyButton.X);
        InputMap.ActionAddEvent("attack", new InputEventMouseButton { ButtonIndex = MouseButton.Left });
        Key("interact", Godot.Key.F);
        Button("interact", JoyButton.A);
        Key("inventory", Godot.Key.I, Godot.Key.Tab);
        Button("inventory", JoyButton.Y);
        Key("trade", Godot.Key.T);
        Button("trade", JoyButton.LeftStick);
        Key("duel", Godot.Key.G);
        Button("duel", JoyButton.RightStick);
        Key("decorate", Godot.Key.B);
        Axis("decorate", JoyAxis.TriggerRight, 1);
        Key("quests", Godot.Key.J);
        Key("map", Godot.Key.M);
        Button("map", JoyButton.Start); // B already works as Esc, so Start is free
        Axis("quests", JoyAxis.TriggerLeft, 1);
        Key("emote_0", Godot.Key.Z);
        Button("emote_0", JoyButton.DpadUp);
        Key("emote_1", Godot.Key.X);
        Button("emote_1", JoyButton.DpadRight);
        Key("emote_2", Godot.Key.C);
        Button("emote_2", JoyButton.DpadDown);
        Key("emote_3", Godot.Key.V);
        Button("emote_3", JoyButton.DpadLeft);
        Key("zoom_in", Godot.Key.Pageup);
        Button("zoom_in", JoyButton.RightShoulder);
        Key("zoom_out", Godot.Key.Pagedown);
        Button("zoom_out", JoyButton.LeftShoulder);
        Key("photo", Godot.Key.P);
        Button("photo", JoyButton.Misc1); // share / capture button
        Key("chat", Godot.Key.Enter);
        Button("chat", JoyButton.Back);
    }

    /// Actions a player can put on another key (keyboard only; gamepad buttons stay fixed), in menu order.
    public static readonly string[] Rebindable =
    {
        "move_forward", "move_back", "move_left", "move_right", "cam_left", "cam_right", "zoom_in", "zoom_out", "attack", "interact",
        "inventory", "quests", "map", "chat", "trade", "duel", "decorate", "photo", "emote_0", "emote_1", "emote_2", "emote_3"
    };

    /// The first keyboard key of an action (None if it has none).
    public static Key KeyOf(string a) =>
        InputMap.ActionGetEvents(a).OfType<InputEventKey>().FirstOrDefault()?.PhysicalKeycode ?? Godot.Key.None;

    /// How a key is labelled on this keyboard layout, e.g. "F" or "Space".
    public static string Name(Key k) =>
        k == Godot.Key.None ? "-"
        : OS.GetKeycodeString(DisplayServer.GetName() == "headless" ? k : DisplayServer.KeyboardGetKeycodeFromPhysical(k)); // headless has no layout

    /// "[F]" in prompts, with whatever key interact is on.
    public static string InteractHint => Ui.Pad ? "[A]" : $"[{Name(KeyOf("interact"))}]";

    /// Put action a on key k alone (its mouse and gamepad inputs stay). An action that had k gets a's old key.
    public static void Bind(string a, Key k)
    {
        var old = KeyOf(a);
        foreach (var other in Rebindable)
            if (other != a && KeyOf(other) == k)
            {
                SetKey(other, old);
                Settings.Keys[other] = old;
            }

        SetKey(a, k);
        Settings.Keys[a] = k;
    }

    static void SetKey(string a, Key k)
    {
        foreach (var e in InputMap.ActionGetEvents(a).OfType<InputEventKey>()) InputMap.ActionEraseEvent(a, e);
        if (k != Godot.Key.None) InputMap.ActionAddEvent(a, new InputEventKey { PhysicalKeycode = k });
    }

    /// Back to the keys above.
    public static void ResetKeys()
    {
        Settings.Keys.Clear();
        InputMap.LoadFromProjectSettings();
        Setup();
    }

    static void Ensure(string a)
    {
        if (!InputMap.HasAction(a))
            InputMap.AddAction(a, 0.25f);
    }

    static void Key(string a, params Key[] keys)
    {
        Ensure(a);
        foreach (var k in keys)
            InputMap.ActionAddEvent(a, new InputEventKey { PhysicalKeycode = k });
    }

    static void Axis(string a, JoyAxis axis, float dir)
    {
        Ensure(a);
        InputMap.ActionAddEvent(a, new InputEventJoypadMotion { Axis = axis, AxisValue = dir });
    }

    static void Button(string a, JoyButton b)
    {
        Ensure(a);
        InputMap.ActionAddEvent(a, new InputEventJoypadButton { ButtonIndex = b });
    }
}