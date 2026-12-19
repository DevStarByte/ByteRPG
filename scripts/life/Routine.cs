using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Villagers' days (NpcDef.Schedule): which plan a villager follows today, picked by weekday, season and weather,
/// and where on it they are at a given hour. Pure functions of the clock, so every player sees the same thing
/// without anything sent over the network.
///
/// When tokens: mon..sun, weekday, weekend, spring..winter, sunny, rain, windy (blossom or leaves), snow.
/// Places: "home", "home:&lt;villager&gt;" (outside their door), or a marker under Places in scenes/levels/Town.tscn.
public static class Routine
{
    public const float Speed = 1.6f; // walking, units per real second
    public const string Town = "res://scenes/levels/Town.tscn";
    static double UnitsPerHour => Speed * Sky.DayLength / 24;

    /// Everyone's plan on festival days, whatever their schedule says.
    static readonly (double, string)[] FestivalPlan = { (9.5, "festival"), (18, "home") };

    /// Today's plan, by hour; empty = home all day.
    public static (double Hour, string Place)[] Plan(NpcDef n, int day, int weather)
    {
        if (n.Schedule == null) return Array.Empty<(double, string)>();
        if (Festivals.Today(day)) return FestivalPlan;
        var rule = n.Schedule.FirstOrDefault(r => r.When == null || r.When.All(t => Matches(t, day, weather) == true));
        return rule?.Plan.Select(Parse).ToArray() ?? Array.Empty<(double, string)>();
    }

    /// Null for a token nobody knows (the story check reports it).
    public static bool? Matches(string token, int day, int weather)
    {
        var wd = Array.IndexOf(Calendar.Weekdays, token);
        if (wd >= 0) return Calendar.Weekday(day) == wd;
        var season = Calendar.ParseSeason(token);
        if (season >= 0) return Calendar.Season(day) == season;
        return token switch
        {
            "weekday" => Calendar.Weekday(day) < 5,
            "weekend" => Calendar.Weekday(day) >= 5,
            "sunny" => weather is 0 or Sky.Meteors,
            "rain" => weather is 1 or Sky.Storm,
            "windy" => weather is 2 or 3,
            "snow" => weather == 4,
            _ => null,
        };
    }

    /// "9:30 pond" -> (9.5, "pond")
    public static (double Hour, string Place) Parse(string entry)
    {
        var parts = entry.Split(' ', 2);
        var hm = parts[0].Split(':');
        return (hm[0].ToInt() + (hm.Length > 1 ? hm[1].ToInt() / 60.0 : 0), parts.Length > 1 ? parts[1] : "");
    }

    /// Where on the plan at this hour: walking From -> To, Walked units since leaving.
    public static (string From, string To, double Walked) At((double Hour, string Place)[] plan, double hour)
    {
        var i = Array.FindLastIndex(plan, e => e.Hour <= hour);
        if (i < 0) return ("home", "home", double.MaxValue);
        return (i == 0 ? "home" : plan[i - 1].Place, plan[i].Place, (hour - plan[i].Hour) * UnitsPerHour);
    }

    /// Story check: every token, hour and place in the schedules makes sense.
    public static IEnumerable<string> Check(StoryFile story)
    {
        var town = GD.Load<PackedScene>(Town).Instantiate();
        try
        {
            foreach (var n in story.Npcs)
            {
                if (n.Home != null && town.GetNodeOrNull($"Houses/{n.Home}") == null)
                    yield return $"{n.Id}: home '{n.Home}' is not a house in Town";
                if (n.Room != null && n.Home == null) yield return $"{n.Id}: has a room but no home";
                foreach (var (item, slot) in (n.Room?.Furniture ?? Array.Empty<string>()).Select(f => (f, "furniture"))
                         .Append((n.Room?.Wallpaper, "wallpaper")).Append((n.Room?.Floor, "floor")))
                    if (item != null && ItemDef.Get(item)?.Slot != slot) yield return $"{n.Id}: room {slot} '{item}' is not a {slot} item";
                if (n.Schedule == null) continue;
                if (n.Home == null) yield return $"{n.Id}: has a schedule but no home";
                foreach (var r in n.Schedule)
                {
                    foreach (var t in r.When ?? Array.Empty<string>())
                        if (Matches(t, 0, 0) == null) yield return $"{n.Id}: unknown schedule token '{t}'";
                    var last = -1.0;
                    foreach (var e in r.Plan)
                    {
                        var (h, place) = Parse(e);
                        if (h <= last || h >= 24) yield return $"{n.Id}: plan entry '{e}' is out of order";
                        last = h;
                        if (place.StartsWith("home:") && story.Npcs.All(o => o.Id != place[5..]))
                            yield return $"{n.Id}: visits unknown villager in '{e}'";
                        else if (place != "home" && !place.StartsWith("home:") && town.GetNodeOrNull($"Places/{place}") == null)
                            yield return $"{n.Id}: place '{place}' is not a marker under Places in Town";
                    }

                    if (r.Plan.Length > 0 && Parse(r.Plan[^1]).Place != "home")
                        yield return $"{n.Id}: a plan must end at home";
                }
            }
        }
        finally
        {
            town.Free();
        }
    }
}
