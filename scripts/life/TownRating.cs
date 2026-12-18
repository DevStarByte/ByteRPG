using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// How lovely Puffwell is, 1 to 5 stars, from three things the whole world works on: town projects built,
/// residents who are good friends (4+ hearts) and the collection board. The host checks each morning; a new star
/// is announced, everyone gets a letter with a gift, bunting goes up in town (TownCheer) and the traveling
/// merchant comes by more often. Story var town_stars holds the best rating reached (stars are never taken away).
public static class TownRating
{
    public const int FriendHearts = 4;

    /// The gift in the letter for reaching each star (index = stars).
    static readonly string[] Gifts = { "", "", "planter", "picture", "crystal_lamp", "music_box" };

    public record Parts(int Built, int Projects, int Friends, int Residents, int Collected, int Collection)
    {
        float Average => (Built / (float)Projects + (Residents == 0 ? 0 : Friends / (float)Residents) +
                          Mathf.Min(1, Collected / (float)Collection)) / 3;

        /// 1 star to start with, 5 when all three are complete.
        public int Stars => 1 + Mathf.Min(4, (int)(Average * 4 + 0.001f));
    }

    public static Parts Of(IReadOnlyDictionary<string, int> vars, IEnumerable<NpcDef> residents)
    {
        var res = residents.ToList();
        return new Parts(Projects.All.Count(p => Projects.Built(vars, p.Id)), Projects.All.Length,
            res.Count(n => Villagers.Hearts(vars, n.Id) >= FriendHearts), res.Count,
            vars.GetValueOrDefault("museum_count"), Villagers.Collectibles.Length);
    }

    public static int Stars(IReadOnlyDictionary<string, int> vars) => Mathf.Max(1, vars.GetValueOrDefault("town_stars"));

    /// Host, each morning: a better rating than ever before is announced and rewarded. Returns the new stars, or 0.
    public static int Check(Game g)
    {
        var now = Of(g.Story.Vars, g.Story.Residents).Stars;
        if (now <= Stars(g.Story.Vars)) return 0;
        g.Story.Vars["town_stars"] = now;
        g.Mail.SendAll("townstar", "mira", Gifts[now]);
        GD.Print($"town rating: {now} stars");
        return now;
    }

    /// Story check: the star math gives 1 for a new town, 5 for a finished one, and something between in between.
    public static IEnumerable<string> Verify()
    {
        Parts P(int built, int friends, int collected) => new(built, 5, friends, 10, collected, 40);
        if (P(0, 0, 0).Stars != 1) yield return "town rating: a new town should have 1 star";
        if (P(5, 10, 40).Stars != 5) yield return "town rating: a finished town should have 5 stars";
        if (P(5, 10, 0).Stars is not (3 or 4)) yield return "town rating: two of three parts done should be 3 or 4 stars";
        if (Gifts.Skip(2).FirstOrDefault(i => ItemDef.Get(i) == null) is { } bad)
            yield return $"town rating: gift '{bad}' is not an item";
    }

    /// The merchant's daily chance to visit: a little more for every star.
    public static float MerchantChance(IReadOnlyDictionary<string, int> vars) => 0.18f + 0.04f * Stars(vars);
}
