using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// A guided first day: Mira walks each new player through the basics, one goal at a time, shown under the coins.
/// Goals are read from the stats the host already counts per player (Pets.Count), so progress lives in the
/// character save and a friend who joins gets their own guide. Each finished goal brings Mira's next tip in chat.
/// Once the guide is done, the same line lists today's goals instead: open requests, birthdays, the festival, ready
/// machines and ripe crops (the host keeps those two counts in the story vars today_ready and today_ripe).
public partial class Guide : Node
{
    public const string Npc = "mira";

    /// In order; a goal counts as done once its stat (or a stat that implies it) is at least 1.
    public static readonly (string Stat, string[] Also)[] Goals =
    {
        ("talk", new[] { "gift" }),
        ("mail", new[] { "plant", "harvest" }),
        ("plant", new[] { "harvest" }),
        ("gather", new string[0]),
        ("sell", new string[0]),
        ("gift", new string[0]),
    };

    public static readonly HashSet<string> Stats = Goals.Select(g => g.Stat).ToHashSet();

    /// Characters with this many skill points already know their way around and skip the guide.
    const int Veteran = 30;

    /// The first goal not done yet, or Goals.Length when the guide is finished.
    public static int Step(IReadOnlyDictionary<string, int> stats)
    {
        if (Skills.Stats.Sum(s => stats.GetValueOrDefault(s)) >= Veteran) return Goals.Length;
        for (var i = 0; i < Goals.Length; i++)
            if (stats.GetValueOrDefault(Goals[i].Stat) <= 0 && Goals[i].Also.All(s => stats.GetValueOrDefault(s) <= 0))
                return i;
        return Goals.Length;
    }

    public Game G = null!;
    int? _shown; // the step on screen; null until my stats first arrive

    double _countT;

    public override void _Ready()
    {
        G.Pets.Changed += Update;
        G.Story.VarsChanged += Update;
    }

    public override void _ExitTree() => G.Story.VarsChanged -= Update;

    /// Host: every couple of seconds, keep the farm counts for today's goals current (pushed only when they change).
    public override void _Process(double delta)
    {
        if (!Multiplayer.IsServer() || (_countT += delta) < 2) return;
        _countT = 0;
        var (ripe, ready) = (G.Farm.RipeCount(), G.Makers.ReadyCount());
        if (G.Story.Vars.GetValueOrDefault("today_ripe") == ripe && G.Story.Vars.GetValueOrDefault("today_ready") == ready) return;
        G.Story.Vars["today_ripe"] = ripe;
        G.Story.Vars["today_ready"] = ready;
        G.Story.PushVars();
    }

    /// Today's goals as one line (null when the guide isn't done yet).
    public static string TodayLine(Game g)
    {
        var (day, vars) = (g.Sky.DayCount, g.Story.Vars);
        var parts = new List<string>();
        var open = Requests.Today(day, vars).Select((_, i) => i).Count(i => !vars.ContainsKey($"req_{day}_{i}"));
        if (open > 0) parts.Add(L.T("Goals_Requests", open));
        foreach (var n in g.Story.Residents.Where(n => n.Birthday is { Length: 2 } b && b[0] == Calendar.Season(day) && b[1] == Calendar.Day(day)))
            parts.Add(L.T("Goals_Birthday", n.Name));
        if (Festivals.Today(day)) parts.Add(L.T("Festival_" + Calendar.Season(day)));
        if (vars.GetValueOrDefault("today_ready") is var ready and > 0) parts.Add(L.T("Goals_Makers", ready));
        if (vars.GetValueOrDefault("today_ripe") is var ripe and > 0) parts.Add(L.T("Goals_Ripe", ripe));
        return L.T("Today_Line", parts.Count > 0 ? string.Join(" · ", parts) : L.T("Goals_Free"));
    }

    void Update()
    {
        var step = Step(G.Pets.MyStats);
        if (step >= Goals.Length && _shown != null) G.Goal(TodayLine(G)); // keeps the day's line fresh
        if (step == _shown) return;
        var first = _shown == null;
        _shown = step;
        GD.Print($"guide: step {step}" + (step < Goals.Length ? $" {Goals[step].Stat}" : " done"));
        G.Goal(step < Goals.Length ? L.T("Guide_Goal", L.T("Guide_" + Goals[step].Stat)) : TodayLine(G));
        if (first && step == Goals.Length) return; // nothing to teach this character
        var tip = first && step == 0 ? "Guide_Hello" : step < Goals.Length ? "Guide_Tip_" + Goals[step].Stat : "Guide_Done";
        G.Chat.Add($"{Story.Data.Npc(Npc).Name}: {L.T(tip)}", Toon.Pink.Darkened(0.25f));
        if (!first) Audio.Play("levelup");
    }
}
