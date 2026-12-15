using Godot;

namespace ByteRPG;

/// Third-person orbit camera: follows Target, Q/E, right stick or right-mouse drag to rotate.
public partial class FollowCam : Node3D
{
    public Node3D? Target;

    public float Yaw;

    // Physics layers: 1 = world, 2 = players, 4 = tree crowns (only used to hide them when they block the view)
    public const uint WorldLayer = 1, PlayerLayer = 2, CameraLayer = 8;

    /// Spring arm pulls the camera in when a house or tree is between it and the player.
    public override void _Ready()
    {
        var arm = new SpringArm3D
        {
            Position = Vector3.Up * 0.9f, RotationDegrees = new Vector3(-31, 0, 0), SpringLength = 9.5f,
            CollisionMask = WorldLayer, Shape = new SphereShape3D { Radius = 0.3f }
        };
        AddChild(arm);
        arm.AddChild(_cam);
    }

    readonly Camera3D _cam = new() { Fov = 45 };
    readonly System.Collections.Generic.List<Node3D> _hidden = new();

    /// Hides tree crowns between camera and player so you never lose sight of your chibi.
    void HideBlockers()
    {
        foreach (var n in _hidden)
            if (IsInstanceValid(n))
                n.Visible = true;
        _hidden.Clear();
        if (Target == null) return;
        var space = GetWorld3D().DirectSpaceState;
        var q = PhysicsRayQueryParameters3D.Create(_cam.GlobalPosition, Target.GlobalPosition + Vector3.Up * 0.8f,
            CameraLayer);
        for (var i = 0; i < 4; i++)
        {
            var hit = space.IntersectRay(q);
            if (hit.Count == 0) break;
            var body = hit["collider"].As<CollisionObject3D>();
            if (body.GetParent() is Node3D crown)
            {
                crown.Visible = false;
                _hidden.Add(crown);
            }

            q.Exclude = new Godot.Collections.Array<Rid>(q.Exclude) { body.GetRid() };
        }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseMotion m && (m.ButtonMask & MouseButtonMask.Right) != 0)
            Yaw -= Settings.CamTurn(m.Relative.X * 0.01f);
    }

    public override void _Process(double delta)
    {
        Yaw += Settings.CamTurn(Input.GetAxis("cam_left", "cam_right") * -2.5f * (float)delta);
        Rotation = new Vector3(0, Yaw, 0);
        HideBlockers();
        if (Target != null)
            GlobalPosition = GlobalPosition.Lerp(Target.GlobalPosition, 1 - Mathf.Exp(-10 * (float)delta));
    }
}
