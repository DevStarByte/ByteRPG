using Godot;

namespace ByteRPG;

/// A chibi player. Only the owning peer reads input and moves it; others just display it.
public partial class Player : CharacterBody3D
{
    public const float Speed = 5;
    public Chibi Chibi = null!;
    public FollowCam? Cam;
    public Color BodyColor = Toon.Pink;

    public override void _Ready()
    {
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.35f, Height = 1.4f }, Position = Vector3.Up * 0.7f });
        Chibi = new Chibi(BodyColor);
        AddChild(Chibi);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Cam == null) return; // remote players are moved by sync, not physics
        var input = Input.GetVector("move_left", "move_right", "move_forward", "move_back");
        var dir = new Vector3(input.X, 0, input.Y).Rotated(Vector3.Up, Cam.Yaw);
        var v = dir * Speed;
        v.Y = IsOnFloor() ? 0 : Velocity.Y - 20 * (float)delta;
        Velocity = v;
        MoveAndSlide();
        Face(dir, delta);
        Chibi.Walking = dir.LengthSquared() > 0.01f;
    }

    /// Turns the chibi (which faces -Z) toward dir.
    public void Face(Vector3 dir, double delta)
    {
        if (dir.LengthSquared() < 0.01f) return;
        var target = Mathf.Atan2(-dir.X, -dir.Z);
        Chibi.Rotation = new Vector3(0, Mathf.LerpAngle(Chibi.Rotation.Y, target, 1 - Mathf.Exp(-14 * (float)delta)), 0);
    }
}
