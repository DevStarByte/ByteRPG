using System.Linq;
using Godot;

namespace Bytebloom;

/// Fireworks and the New Year. Every peer works it out on its own from the synced clock and date, so nothing is sent:
///   festival evenings: fireworks over town (8:40 pm to 10:40 pm, outdoors)
///   the last night of winter: a 10-second countdown to midnight in big numbers, "Happy New Year!", then
///   fireworks wherever you are outdoors until 1 am. The year itself turns at 6:00 like every new day.
public partial class Seasonal : Node
{
    public Game G = null!;
    const double CountFrom = 10; // real seconds
    Label _big = null!;
    double _burstIn, _bigFor;
    int _shown = -1;
    double _lastTime = -1;
    readonly RandomNumberGenerator _rng = new();

    public override void _Ready()
    {
        var layer = new CanvasLayer { Layer = 0 };
        AddChild(layer);
        _big = Ui.Title("", 64, Toon.Butter);
        _big.HorizontalAlignment = HorizontalAlignment.Center;
        _big.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
        _big.OffsetTop = 70;
        _big.GrowHorizontal = Control.GrowDirection.Both;
        _big.Visible = false;
        layer.AddChild(_big);
    }

    /// The night after Winter 14, the last day of the year (the date only turns at 6:00).
    public static bool NewYearsEve(int dayCount) => Calendar.Season(dayCount) == 3 && Calendar.Day(dayCount) == Calendar.DaysPerSeason;

    /// Fireworks now: festival evenings in town, and the first hour of the New Year.
    public static bool FireworksNow(int dayCount, double time, bool inTown) =>
        Festivals.Today(dayCount) && inTown && time is > 0.86 and < 0.945 || NewYearsEve(dayCount) && time < 1.0 / 24;

    public override void _Process(double delta)
    {
        var sky = G.Sky;
        var time = sky.Time;
        if (NewYearsEve(sky.DayCount))
        {
            var left = (1 - time) * Sky.DayLength;
            if (left <= CountFrom && time > 0.5)
            {
                var n = (int)Mathf.Ceil(left);
                if (n != _shown)
                {
                    _shown = n;
                    Big(n.ToString(), 1.2);
                    Audio.Play("blip");
                    GD.Print($"new year countdown {n}");
                }
            }
            if (_lastTime > 0.5 && time < 0.5) // midnight passed
            {
                _shown = -1;
                Big(L.T("NewYear_Happy"), 4);
                G.Chat.Add(L.T("NewYear_Chat", Calendar.Year(sky.DayCount) + 1), Toon.Butter);
                Audio.Play("fanfare");
                GD.Print("new year!");
            }
        }
        _lastTime = time;
        if (_bigFor > 0 && (_bigFor -= delta) <= 0) _big.Visible = false;

        var me = G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());
        if (me == null || !sky.Outdoors(me.GlobalPosition) ||
            !FireworksNow(sky.DayCount, time, G.World.Level?.SceneFilePath == "res://scenes/levels/Town.tscn") || (_burstIn -= delta) > 0) return;
        _burstIn = _rng.RandfRange(0.5f, 1.4f);
        // in front of the camera, high over the roofs
        var off = new Vector3(_rng.RandfRange(-9, 9), _rng.RandfRange(9, 14), -_rng.RandfRange(6, 14)).Rotated(Vector3.Up, me.Cam?.Yaw ?? 0);
        var c = Toon.PlayerColors[_rng.RandiRange(0, Toon.PlayerColors.Length - 1)];
        Fx.Firework(G, me.GlobalPosition + off, c);
        Audio.PlayAt(me.GlobalPosition + off * 0.4f, "firework", -4); // a bit closer than the burst so it isn't too faint
        GD.Print("firework");
    }

    void Big(string text, double secs)
    {
        _big.Text = text;
        _big.Visible = true;
        _bigFor = secs;
    }
}
