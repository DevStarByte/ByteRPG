using Godot;

namespace ByteRPG;

/// Third-person orbit camera: follows Target, Q/E, right stick or right-mouse drag to rotate.
public partial class FollowCam : Node3D
{
    public Node3D? Target;
    public float Yaw;
    Camera3D _cam = new() { Fov = 45, Position = new Vector3(0, 5.5f, 8) };

    public override void _Ready()
    {
        AddChild(_cam);
        _cam.LookAt(GlobalPosition + Vector3.Up * 0.8f);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseMotion m && (m.ButtonMask & MouseButtonMask.Right) != 0)
            Yaw -= m.Relative.X * 0.01f;
    }

    public override void _Process(double delta)
    {
        Yaw += Input.GetAxis("cam_left", "cam_right") * -2.5f * (float)delta;
        Rotation = new Vector3(0, Yaw, 0);
        if (Target != null) GlobalPosition = GlobalPosition.Lerp(Target.GlobalPosition, 1 - Mathf.Exp(-10 * (float)delta));
    }
}
