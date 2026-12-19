using Godot;

namespace Bytebloom;

/// A chibi player. Only the owning peer reads input and moves it; others just display it.
public partial class Player : CharacterBody3D
{
    public Chibi Chibi = null!;
    public FollowCam? Cam;
    public Look Look;
    public Vector3? AutoMove; // debug bot steering (--fight), replaces stick/keys
    public long PeerId = 1;
    public string PlayerName = "";
    Vector3 _target;
    float _targetRot;
    bool _synced;
    double _sendT, _attackCd;

    public override void _Ready()
    {
        AddToGroup("players");
        CollisionLayer = FollowCam.PlayerLayer;
        CollisionMask = FollowCam.WorldLayer | FollowCam.PlayerLayer;
        AddChild(new CollisionShape3D
            { Shape = new CapsuleShape3D { Radius = 0.35f, Height = 1.4f }, Position = Vector3.Up * 0.7f });
        Chibi = new Chibi(Look) { Steps = true };
        AddChild(Chibi);
        AddChild(_tag = Tag(PlayerName, 1.75f, Look.BodyColor.Lightened(0.4f)));
        RefreshPet();
    }

    Pet? _pet;

    /// (Re)make my pet after the look's pet changed. It lives beside, not under, the player so it can lag behind.
    public void RefreshPet(bool sparkle = false)
    {
        if (_pet != null && IsInstanceValid(_pet)) _pet.QueueFree();
        _pet = null;
        if (Look.Pet == 0) return;
        _pet = new Pet { Owner_ = this };
        GetParent().GetParent().CallDeferred(Node.MethodName.AddChild, _pet);
        if (!sparkle) return;
        Fx.Stars(this, Vector3.Up * 0.5f, Toon.Pink);
        Audio.PlayAt(GlobalPosition, "sparkle");
    }

    public override void _PhysicsProcess(double delta)
    {
        _tag.Visible = Settings.ShowNames && !PhotoMode.On;
        if (Cam == null)
        {
            FollowSync(delta);
            return;
        } // remote players are moved by sync, not physics

        var game = GetParent().GetParent<Game>();
        // downed, decorating (clicks place furniture), bonked by a snowball, posing for a photo or at your wedding: stand still
        var down = game.Downed.Contains(PeerId) || game.Decorator.Active || game.Arena.Bonked(PeerId) || PhotoMode.On || game.Wedding.Holds(PeerId);
        // gamepad in a menu: the stick moves the focus, not you
        var inMenu = Ui.Pad && GetViewport().GuiGetFocusOwner() is { } f && f.IsVisibleInTree();
        var input = Chat.Typing || game.Story.IAmSpeaking || down || inMenu
            ? Vector2.Zero
            : Input.GetVector("move_left", "move_right", "move_forward", "move_back");
        var dir = down ? Vector3.Zero : AutoMove ?? new Vector3(input.X, 0, input.Y).Rotated(Vector3.Up, Cam.Yaw);
        if (Chibi.Rest != Resting.None)
        {
            if (down || dir.LengthSquared() > 0.01f || Input.IsActionJustPressed("attack")) GetUp();
            else
            {
                Velocity = Vector3.Zero; // no MoveAndSlide: the seat or bed would push us off
                if ((_sendT += delta) >= 0.05) { _sendT = 0; game.SendPose(GlobalPosition, Chibi.Rotation.Y, false, Chibi.Rest, 0); }
                return;
            }
        }
        var v = dir * Look.ClassDef.Speed * game.Loot.SpeedMult(PeerId) * (Chibi.Swimming ? 0.6f : 1);
        v.Y = IsOnFloor() ? 0 : Velocity.Y - 20 * (float)delta;
        Velocity = v;
        MoveAndSlide();
        Face(dir, delta);
        _attackCd -= delta;
        if (!Chat.Typing && !game.Story.IAmSpeaking && !down && !inMenu && _attackCd <= 0 && Input.IsActionJustPressed("attack"))
        {
            _attackCd = Look.ClassDef.Cooldown;
            game.Slimes.RequestAttack(-Chibi.GlobalBasis.Z);
        }

        Chibi.Walking = dir.LengthSquared() > 0.01f;
        if ((_sendT += delta) >= 0.05) // 20 Hz
        {
            _sendT = 0;
            game.SendPose(GlobalPosition, Chibi.Rotation.Y, Chibi.Walking, Resting.None, Chibi.Angling);
        }
    }

    static Label3D Tag(string text, float y, Color color) => new()
    {
        Font = Ui.Display, // the pop font also has the ♡/♥ used for sweethearts and spouses
        Text = text, Position = Vector3.Up * y, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 18,
        OutlineSize = 6,
        PixelSize = 0.01f, Modulate = color, OutlineModulate = Toon.Ink, NoDepthTest = true,
    };

    Label3D? _bubble;
    Label3D _tag = null!;

    /// Married players get a heart next to their name.
    public void RefreshTag(string heart) => _tag.Text = heart == "" ? PlayerName : $"{PlayerName} {heart}";

    /// Speech bubble above the head for a few seconds.
    public void Say(string text)
    {
        if (_bubble != null && IsInstanceValid(_bubble))
            _bubble.QueueFree(); // the timer below may have freed it already
        _bubble = Tag(text.Length > 40 ? text[..40] + "…" : text, 2.2f, Colors.White);
        AddChild(_bubble);
        var b = _bubble;
        GetTree().CreateTimer(4).Timeout += () =>
        {
            if (IsInstanceValid(b)) b.QueueFree();
        };
    }

    Vector3 _standAt;

    /// Local: sit or lie down at a spot from Resting.
    public void RestAt(int kind, (Vector3 At, float Yaw) spot)
    {
        if (Chibi.Rest == Resting.None) _standAt = GlobalPosition;
        GlobalPosition = spot.At;
        Velocity = Vector3.Zero;
        Chibi.Rotation = new Vector3(0, spot.Yaw, 0);
        if (Chibi.Rest == Resting.None) Audio.Play("sit");
        Chibi.Rest = kind;
    }

    /// Local: back on your feet where you stood (unless a teleport took you elsewhere meanwhile).
    public void GetUp()
    {
        if (Chibi.Rest == Resting.None) return;
        if (GlobalPosition.DistanceTo(_standAt) < 3) GlobalPosition = _standAt;
        Chibi.Rest = Resting.None;
        var game = GetParent().GetParent<Game>();
        if (game.Sky.InBed.Contains(PeerId)) game.Sky.RequestSleep(); // up before morning: no longer counted asleep
    }

    /// Pose from the owning peer, routed through Game.Pose.
    public void ApplyPose(Vector3 pos, float rot, bool walking, int rest, int angling)
    {
        if (Chibi.Rest != rest) Chibi.Rest = rest;
        if (Chibi.Angling == 0 && angling > 0) Chibi.Swing(); // they just cast
        Chibi.Angling = angling;
        if (!_synced || pos.DistanceTo(_target) > 50) GlobalPosition = pos; // first pose, or a trip to another level
        _synced = true;
        _target = pos;
        _targetRot = rot;
        Chibi.Walking = walking;
    }

    /// Host: this remote player just went to another level.
    public void Snap(Vector3 to) => GlobalPosition = _target = to;

    void FollowSync(double delta)
    {
        var w = GetParent().GetParent<Game>().World;
        Visible = w.At(GlobalPosition) == w.Current; // friends in other levels aren't drawn here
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
        Chibi.Rotation = new Vector3(0, Mathf.LerpAngle(Chibi.Rotation.Y, target, 1 - Mathf.Exp(-14 * (float)delta)),
            0);
    }
}
