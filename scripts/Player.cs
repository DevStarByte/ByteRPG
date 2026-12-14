using Godot;

namespace ByteRPG;

/// A chibi player. Only the owning peer reads input and moves it; others just display it.
public partial class Player : CharacterBody3D
{
    public Chibi Chibi = null!;
    public FollowCam? Cam;
    public Look Look;
    public long PeerId = 1;
    public string PlayerName = "";
    Vector3 _target;
    float _targetRot;
    bool _synced;
    double _sendT;

    public override void _Ready()
    {
        AddToGroup("players");
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.35f, Height = 1.4f }, Position = Vector3.Up * 0.7f });
        Chibi = new Chibi(Look);
        AddChild(Chibi);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Cam == null) { FollowSync(delta); return; } // remote players are moved by sync, not physics
        var input = Input.GetVector("move_left", "move_right", "move_forward", "move_back");
        var dir = new Vector3(input.X, 0, input.Y).Rotated(Vector3.Up, Cam.Yaw);
        var v = dir * Look.ClassDef.Speed;
        v.Y = IsOnFloor() ? 0 : Velocity.Y - 20 * (float)delta;
        Velocity = v;
        MoveAndSlide();
        Face(dir, delta);
        Chibi.Walking = dir.LengthSquared() > 0.01f;
        if ((_sendT += delta) >= 0.05) // 20 Hz
        {
            _sendT = 0;
            Rpc(nameof(Sync), GlobalPosition, Chibi.Rotation.Y, Chibi.Walking);
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered)]
    void Sync(Vector3 pos, float rot, bool walking)
    {
        if (!_synced) GlobalPosition = pos;
        _synced = true;
        _target = pos;
        _targetRot = rot;
        Chibi.Walking = walking;
    }

    void FollowSync(double delta)
    {
        if (!_synced) return;
        var k = 1 - Mathf.Exp(-12 * (float)delta);
        GlobalPosition = GlobalPosition.Lerp(_target, k);
        Chibi.Rotation = new Vector3(0, Mathf.LerpAngle(Chibi.Rotation.Y, _targetRot, k), 0);
    }

    /// Turns the chibi (which faces -Z) toward dir.
    public void Face(Vector3 dir, double delta)
    {
        if (dir.LengthSquared() < 0.01f) return;
        var target = Mathf.Atan2(-dir.X, -dir.Z);
        Chibi.Rotation = new Vector3(0, Mathf.LerpAngle(Chibi.Rotation.Y, target, 1 - Mathf.Exp(-14 * (float)delta)), 0);
    }
}
