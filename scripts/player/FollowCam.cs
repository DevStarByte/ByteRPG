using Godot;

namespace Bytebloom;

/// Third-person orbit camera: follows Target, Q/E, right stick or right-mouse drag to rotate.
public partial class FollowCam : Node3D
{
    public Node3D? Target;

    public float Yaw;

    /// Photo mode: the move keys fly the camera around the target (within RoamRange) instead of following it.
    public bool Roam;

    const float RoamRange = 10;
    Vector3 _roam;

    // Physics layers: 1 = world, 2 = players, 4 = tree crowns (only used to hide them when they block the view)
    public const uint WorldLayer = 1, PlayerLayer = 2, CameraLayer = 8;

    /// Spring arm pulls the camera in when a house or tree is between it and the player.
    public override void _Ready()
    {
        _arm = new SpringArm3D
        {
            Position = Vector3.Up * 0.9f, RotationDegrees = new Vector3(-31, 0, 0), SpringLength = Settings.CameraDistance,
            CollisionMask = WorldLayer, Shape = new SphereShape3D { Radius = 0.3f }
        };
        AddChild(_arm);
        _arm.AddChild(_cam);
    }

    SpringArm3D _arm = null!;
    bool _zoomed; // distance changed by keys/stick since the last save

    void Zoom(float by)
    {
        Settings.CameraDistance = Mathf.Clamp(Settings.CameraDistance + by, Settings.MinDistance, Settings.MaxDistance);
        _zoomed = true;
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
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } w)
            Zoom(w.ButtonIndex == MouseButton.WheelUp ? -0.8f : 0.8f);
    }

    public override void _Process(double delta)
    {
        Yaw += Settings.CamTurn(Input.GetAxis("cam_left", "cam_right") * -2.5f * (float)delta);
        var zoom = Chat.Typing ? 0 : Input.GetAxis("zoom_in", "zoom_out"); // polled, so skip while typing a "-"
        if (zoom != 0) Zoom(zoom * 8 * (float)delta);
        else if (_zoomed) // save once the zooming stops, not every frame
        {
            _zoomed = false;
            Settings.Save();
        }

        _arm.SpringLength = Mathf.Lerp(_arm.SpringLength, Settings.CameraDistance, 1 - Mathf.Exp(-10 * (float)delta));
        Rotation = new Vector3(0, Yaw, 0);
        HideBlockers();
        if (Target == null) return;
        if (!Roam) _roam = Vector3.Zero;
        else
        {
            var move = Input.GetVector("move_left", "move_right", "move_forward", "move_back");
            _roam = (_roam + new Vector3(move.X, 0, move.Y).Rotated(Vector3.Up, Yaw) * 5 * (float)delta).LimitLength(RoamRange);
        }

        GlobalPosition = GlobalPosition.Lerp(Target.GlobalPosition + _roam, 1 - Mathf.Exp(-10 * (float)delta));
    }
}
