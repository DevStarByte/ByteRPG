using Godot;

namespace ByteRPG;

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
        Key("duel", Godot.Key.G);
        Key("decorate", Godot.Key.B);
        Key("quests", Godot.Key.J);
        Key("emote_0", Godot.Key.Z);
        Button("emote_0", JoyButton.DpadUp);
        Key("emote_1", Godot.Key.X);
        Button("emote_1", JoyButton.DpadRight);
        Key("emote_2", Godot.Key.C);
        Button("emote_2", JoyButton.DpadDown);
        Key("emote_3", Godot.Key.V);
        Button("emote_3", JoyButton.DpadLeft);
        Key("chat", Godot.Key.Enter);
        Button("chat", JoyButton.Back);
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