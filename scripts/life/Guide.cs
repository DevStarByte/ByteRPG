using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ByteRPG;

/// A guided first day: Mira walks each new player through the basics, one goal at a time, shown under the coins.
/// Goals are read from the stats the host already counts per player (Pets.Count), so progress lives in the
/// character save and a friend who joins gets their own guide. Each finished goal brings Mira's next tip in chat.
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

    public override void _Ready() => G.Pets.Changed += Update;

    void Update()
    {
        var step = Step(G.Pets.MyStats);
        if (step == _shown) return;
        var first = _shown == null;
        _shown = step;
        GD.Print($"guide: step {step}" + (step < Goals.Length ? $" {Goals[step].Stat}" : " done"));
        G.Goal(step < Goals.Length ? L.T("Guide_Goal", L.T("Guide_" + Goals[step].Stat)) : null);
        if (first && step == Goals.Length) return; // nothing to teach this character
        var tip = first && step == 0 ? "Guide_Hello" : step < Goals.Length ? "Guide_Tip_" + Goals[step].Stat : "Guide_Done";
        G.Chat.Add($"{Story.Data.Npc(Npc).Name}: {L.T(tip)}", Toon.Pink.Darkened(0.25f));
        if (!first) Audio.Play("levelup");
    }
}
