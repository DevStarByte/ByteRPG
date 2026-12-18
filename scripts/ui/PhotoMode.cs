using System.Collections.Generic;
using Godot;

namespace Bytebloom;

/// Photo mode (P, or the gamepad's share button): every HUD layer and name tag hides, you stand still and the move
/// keys fly the camera around you (Q/E and zoom as usual), the emote keys strike a pose facing the camera, attack
/// snaps a photo into the scrapbook and the inventory key opens the scrapbook. The world keeps going (it's co-op).
public partial class PhotoMode : CanvasLayer
{
    public Game G = null!;

    /// For the camera and players, which have no Game at hand.
    public static bool On { get; private set; }

    readonly Label _hint = new() { HorizontalAlignment = HorizontalAlignment.Center };
    readonly ColorRect _flash = new() { Color = Colors.White with { A = 0 }, MouseFilter = Control.MouseFilterEnum.Ignore };
    readonly List<CanvasLayer> _hidden = new();
    Player? Me => G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());

    public override void _Ready()
    {
        Layer = 20;
        Visible = false;
        AddChild(_flash);
        _flash.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _hint.AddThemeStyleboxOverride("normal", Ui.Sticker(Ui.Paper, 6, 2, 5, 0));
        _hint.AddThemeColorOverride("font_color", Toon.Ink);
        _hint.AddThemeFontSizeOverride("font_size", 9);
        AddChild(_hint);
        _hint.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom);
        _hint.GrowHorizontal = Control.GrowDirection.Both;
        _hint.GrowVertical = Control.GrowDirection.Begin;
        _hint.OffsetTop = _hint.OffsetBottom = -6;
    }

    public override void _ExitTree() => On = false;

    public void Toggle()
    {
        if (!On && (Me == null || G.Story.InDialog || G.Decorator.Active || G.Trade.IsOpen)) return;
        On = !On;
        Visible = On;
        if (On)
        {
            G.List.Close();
            G.Bag.Close();
            foreach (var n in GetTree().Root.FindChildren("*", "CanvasLayer", true, false))
                if (n is CanvasLayer { Visible: true } c && c != this)
                {
                    c.Visible = false;
                    _hidden.Add(c);
                }

            _hint.Text = L.T("Photo_Hint", Key("attack"), $"{Key("emote_0")}-{Key("emote_3")}", Key("inventory"), Key("photo"));
        }
        else
        {
            foreach (var c in _hidden)
                if (IsInstanceValid(c)) c.Visible = true;
            _hidden.Clear();
            if (Me is { } me) me.Chibi.Posed = 0;
        }
        G.Cam.Roam = On;
        GD.Print($"photo mode {On}");
    }

    static string Key(string action) => Inputs.Name(Inputs.KeyOf(action));

    /// While on, every key and button is ours (only the camera's mouse drag and wheel get through).
    public override void _Input(InputEvent e)
    {
        if (Chat.Typing || e.IsEcho()) return;
        if (!On)
        {
            if (!e.IsActionPressed("photo")) return;
            Toggle();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (e is InputEventMouseMotion || e is InputEventMouseButton { ButtonIndex: not MouseButton.Left }) return;
        if (e.IsActionPressed("photo") || e.IsActionPressed("ui_cancel")) Toggle();
        else if (e.IsActionPressed("attack")) Snap();
        else if (e.IsActionPressed("inventory"))
        {
            Toggle();
            G.Scrapbook.Open();
        }
        else
            for (var n = 0; n < 4; n++)
                if (e.IsActionPressed($"emote_{n}") && Me is { } me)
                {
                    me.Chibi.Posed = me.Chibi.Posed == n + 1 ? 0 : n + 1;
                    me.Chibi.Rotation = new Vector3(0, G.Cam.Yaw + Mathf.Pi, 0); // face the camera
                }

        if (!e.IsActionType() || e.IsAction("move_left") || e.IsAction("move_right") || e.IsAction("move_forward") ||
            e.IsAction("move_back")) return; // the camera polls these
        GetViewport().SetInputAsHandled();
    }

    async void Snap()
    {
        _hint.Visible = false;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture().GetImage();
        _hint.Visible = true;
        if (img == null || img.IsEmpty())
        {
            GD.Print("photo: nothing rendered"); // headless
            return;
        }

        G.Scrapbook.AddPhoto(img, L.Place(G.World.Level?.Title ?? ""));
        Audio.Play("sparkle");
        _flash.Color = Colors.White with { A = 0.8f };
        CreateTween().TweenProperty(_flash, "color:a", 0f, 0.35);
    }
}
