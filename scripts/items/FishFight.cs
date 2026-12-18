using System;
using Godot;

namespace Bytebloom;

/// The reel-in minigame after a bite: a fish darts up and down a water meter, and you keep the green net over it by
/// holding F (or A, or the left mouse button) to float it up and letting go to sink (or tapping to switch, with
/// Settings.ToggleReel). While the fish is inside the net
/// the catch meter fills, outside it drains: full lands the fish, empty lets it go. Harder fish dart faster and more
/// often; fishing skill and a better rod make the net bigger. Local only: the host rolled the fish and checks the time.
public partial class FishFight : CanvasLayer
{
    const float H = 120, W = 22; // meter size in UI units
    public bool Active { get; private set; }
    public Action<bool>? Done;
    bool _rising, _held; // toggle mode: the net's direction, and whether the button was down last frame
    float _fish, _fishTo, _fishSpeed, _net, _netV, _netSize, _progress, _difficulty, _retarget;
    readonly Random _rng = new();
    PanelContainer _panel = null!;
    Control _meter = null!;

    /// Bots and tests: play perfectly (the net follows the fish).
    public static bool Auto;

    public override void _Ready()
    {
        _panel = new PanelContainer { Visible = false, Theme = Ui.Cute(9) };
        _panel.AddThemeStyleboxOverride("panel", Ui.Panel(Ui.Paper));
        AddChild(_panel);
        StickerTab.For(_panel, L.T("Fish_FightTitle"), Ui.Sky);
        _meter = new Control { CustomMinimumSize = new Vector2(W * 2 + 14, H) };
        _meter.Draw += DrawMeter;
        _panel.AddChild(_meter);
    }

    /// difficulty 0 (an old boot) .. 1 (a golden fish); netSize is the share of the meter the net covers.
    public void Start(float difficulty, float netSize)
    {
        (_difficulty, _netSize) = (Mathf.Clamp(difficulty, 0, 1), Mathf.Clamp(netSize, 0.12f, 0.6f));
        (_fish, _fishTo, _net, _netV, _progress, _retarget) = (0.5f, 0.5f, 0.5f - _netSize / 2, 0, 0.3f, 0);
        (_rising, _held) = (false, true); // the hooking press must not flip the net
        Active = true;
        _panel.Visible = true;
        Ui.Place(_panel, Control.LayoutPreset.CenterRight, 40);
    }

    public void Stop()
    {
        Active = false;
        _panel.Visible = false;
    }

    public override void _Process(double delta)
    {
        if (!Active) return;
        var dt = (float)delta;
        // the fish picks a new spot now and then; harder fish more often, further and faster
        if ((_retarget -= dt) <= 0)
        {
            _retarget = Mathf.Lerp(1.4f, 0.45f, _difficulty) * (0.6f + (float)_rng.NextDouble() * 0.8f);
            var jump = Mathf.Lerp(0.25f, 0.8f, _difficulty) * (float)(_rng.NextDouble() * 2 - 1);
            _fishTo = Mathf.Clamp(_fish + jump, 0.03f, 0.97f);
            _fishSpeed = Mathf.Lerp(0.35f, 1.3f, _difficulty);
        }

        _fish = Mathf.MoveToward(_fish, _fishTo, _fishSpeed * dt);
        var held = Input.IsActionPressed("interact") || Input.IsMouseButtonPressed(MouseButton.Left);
        if (held && !_held) _rising = !_rising;
        _held = held;
        var up = Auto ? _fish - (_net + _netSize / 2) - _netV * 0.35f > 0 : Settings.ToggleReel ? _rising : held;
        _netV = Mathf.Clamp(_netV + (up ? 2.6f : -2.2f) * dt, -1.2f, 1.2f);
        _net += _netV * dt;
        if (_net < 0 || _net > 1 - _netSize) // bump the edge and stop
        {
            _net = Mathf.Clamp(_net, 0, 1 - _netSize);
            _netV = 0;
        }

        var inside = _fish >= _net && _fish <= _net + _netSize;
        _progress += (inside ? 0.38f : -Mathf.Lerp(0.16f, 0.3f, _difficulty)) * dt;
        _meter.QueueRedraw();
        if (_progress is > 0 and < 1) return;
        Stop();
        Done?.Invoke(_progress >= 1);
    }

    /// Water column with the net and the fish on the left, the catch meter on the right (0 at the bottom).
    void DrawMeter()
    {
        float Y(float v) => H - v * H;
        _meter.DrawRect(new Rect2(0, 0, W, H), Toon.Sky.Darkened(0.05f));
        _meter.DrawRect(new Rect2(1, Y(_net + _netSize), W - 2, _netSize * H), Toon.Mint.Darkened(0.05f) with { A = 0.85f });
        var fy = Mathf.Clamp(Y(_fish), 5, H - 5);
        _meter.DrawCircle(new Vector2(W / 2, fy), 5, Toon.Peach.Darkened(0.1f));
        _meter.DrawColoredPolygon(new[] { new Vector2(W / 2 + 4, fy), new Vector2(W / 2 + 9, fy - 4), new Vector2(W / 2 + 9, fy + 4) },
            Toon.Peach.Darkened(0.1f));
        _meter.DrawCircle(new Vector2(W / 2 - 2, fy - 1), 1.1f, Toon.Ink);
        _meter.DrawRect(new Rect2(0, 0, W, H), Toon.Ink, false, 1.5f);
        var x = W + 8;
        _meter.DrawRect(new Rect2(x, 0, 6, H), Toon.Cream.Darkened(0.08f));
        var p = Mathf.Clamp(_progress, 0, 1);
        _meter.DrawRect(new Rect2(x, Y(p), 6, p * H), p > 0.7f ? Toon.Mint.Darkened(0.15f) : Toon.Butter.Darkened(0.1f));
        _meter.DrawRect(new Rect2(x, 0, 6, H), Toon.Ink, false, 1.5f);
    }
}
