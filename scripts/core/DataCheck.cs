using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// For tests (--check-data): every item, villager and level that a game table names must exist, and the rules
/// behind the calendar, skills and shops must hold. A typo in a table otherwise only shows when a player hits it.
public static class DataCheck
{
    public static List<string> Run()
    {
        var errors = new List<string>();
        var npcs = Story.Data.Npcs.Select(n => n.Id).ToHashSet();
        void Item(string where, string id)
        {
            if (ItemDef.Get(id) == null) errors.Add($"{where}: unknown item '{id}'");
        }
        void Items(string where, IEnumerable<string> ids)
        {
            foreach (var id in ids) Item(where, id);
        }
        void Npc(string where, string id)
        {
            if (!npcs.Contains(id)) errors.Add($"{where}: unknown villager '{id}'");
        }
        void Level(string where, string path)
        {
            if (!ResourceLoader.Exists(path)) errors.Add($"{where}: missing level '{path}'");
        }
        void Unique(string what, IEnumerable<string> ids)
        {
            foreach (var g in ids.GroupBy(i => i).Where(g => g.Count() > 1)) errors.Add($"{what}: '{g.Key}' is listed twice");
        }

        Unique("items", ItemDef.All.Select(i => i.Id));
        foreach (var i in ItemDef.All.Where(i => string.IsNullOrWhiteSpace(i.En))) errors.Add($"item {i.Id}: no name");

        Unique("recipes", Recipe.All.Select(r => r.Id));
        foreach (var r in Recipe.All)
        {
            if (r.Station is not ("pot" or "bench" or "anvil" or Recipe.Kitchen)) errors.Add($"recipe {r.Id}: unknown station '{r.Station}'");
            if ((r.Station == Recipe.Kitchen) != (r.Teacher != "")) errors.Add($"recipe {r.Id}: kitchen recipes, and only they, need a teacher");
            if (r.Teacher != "") Npc($"recipe {r.Id}", r.Teacher);
            Item($"recipe {r.Id}", r.Output);
            Items($"recipe {r.Id}", r.Needs.Keys);
            if (r.Needs.Count == 0 || r.Needs.Values.Any(n => n <= 0)) errors.Add($"recipe {r.Id}: needs nothing or a count below 1");
            if (r.Needs.ContainsKey(r.Output)) errors.Add($"recipe {r.Id}: needs its own output");
        }

        foreach (var c in Crop.All)
        {
            Item($"crop {c.Id}", c.Seeds);
            if (c.Season is < 0 or > 3 || c.Days <= 0 || c.Regrow < 0) errors.Add($"crop {c.Id}: bad season or days");
            if (c.Value <= c.SeedPrice) errors.Add($"crop {c.Id}: sells for {c.Value}, seeds cost {c.SeedPrice}");
            Items($"crop {c.Id}", c.Kinds);
            if (ItemDef.Get(c.Silver)?.Value <= c.Value || ItemDef.Get(c.Gold)?.Value <= ItemDef.Get(c.Silver)?.Value)
                errors.Add($"crop {c.Id}: silver and gold must sell for more");
            if (Crop.Plain(c.Gold) != c.Id || Crop.Plain(c.Seeds) != c.Seeds) errors.Add($"crop {c.Id}: Plain doesn't map its kinds");
        }
        // quality: care only ever helps, and a roll near 1 is always a plain crop
        for (var r = 0f; r < 1; r += 0.01f)
        {
            if (Crop.Quality(r, true, 10, true) < Crop.Quality(r, false, 0, false) || Crop.Quality(r, true, 3, false) < Crop.Quality(r, false, 3, false))
                errors.Add($"crop quality: more care gave a worse crop at roll {r}");
            if (Crop.Quality(r, true, Skills.Max, true) is < 0 or > 2) errors.Add("crop quality: out of range");
        }
        if (Crop.Quality(0.999f, false, 0, false) != 0 || Crop.Quality(0, false, 0, false) != 1 || Crop.Quality(0, true, 0, false) != 2)
            errors.Add("crop quality: the odds are off");

        Unique("quests", Quests.All.Select(q => q.Id));
        foreach (var q in Quests.All)
        {
            Npc($"quest {q.Id}", q.Npc);
            Items($"quest {q.Id}", q.Steps.Where(s => s.Kind == "bring").Select(s => s.Arg).Concat(q.Reward.Keys));
            foreach (var s in q.Steps.Where(s => s.Kind is not ("bring" or "do" or "floor") || s.N <= 0))
                errors.Add($"quest {q.Id}: bad step {s}");
        }

        var projects = Projects.All.Select(p => p.Id).ToHashSet();
        Unique("projects", Projects.All.Select(p => p.Id));
        foreach (var p in Projects.All)
        {
            Items($"project {p.Id}", p.Needs.Select(n => n.Item));
            foreach (var a in p.After.Where(a => !projects.Contains(a))) errors.Add($"project {p.Id}: comes after unknown '{a}'");
        }

        Unique("stamps", Stamps.All.Select(s => s.Id));
        foreach (var s in Stamps.All.Where(s => s.Need <= 0 || s.Coins <= 0)) errors.Add($"stamp {s.Id}: needs or pays nothing");

        foreach (var (kind, recipes) in Makers.Recipes)
        {
            Items($"maker {kind}", recipes.Keys.Concat(recipes.Values));
            foreach (var i in recipes.Keys.Where(recipes.ContainsValue)) errors.Add($"maker {kind}: '{i}' is input and output");
        }

        foreach (var a in Animals.Kinds) Item($"animal {a.Kind}", a.Product);
        foreach (var t in Animals.Tiers) Items("pen tier", t.Cost.Keys);
        foreach (var e in Houses.Expansions) Items($"house {e.Label}", e.Cost.Keys);
        foreach (var l in Events.Lost)
        {
            Item("lost things", l.Item);
            Npc($"lost {l.Item}", l.Npc);
            Level($"lost {l.Item}", l.Level);
        }

        Items("merchant rares", Events.Rare);
        Items("festival prizes", Festivals.Prizes);
        Items("fish", Fishing.Catches.Select(c => c.Item));
        Items("bugs", Finds.Bugs.Select(b => b.Item));
        Items("fossils", Finds.Fossils);
        foreach (var (l, items) in Finds.Daily)
        {
            Level("daily finds", l);
            Items($"daily finds {l}", items);
        }
        foreach (var l in Finds.DigLevels) Level("dig spots", l);
        Items("farm buildings", FarmBuild.Buildings);
        Items("fruit trees", FarmBuild.Trees.SelectMany(t => new[] { t.Sapling, t.Fruit }));
        Items("spouse breakfasts", Marriage.Breakfasts);
        Items("botanist forage", Skills.Forage);
        foreach (var t in FarmBuild.Trees.Where(t => t.Season is < 0 or > 3)) errors.Add($"tree {t.Sapling}: bad season");

        // every fish and bug sells (or the crate would take it for nothing)
        foreach (var i in Fishing.Catches.Select(c => c.Item).Concat(Finds.Bugs.Select(b => b.Item)).Concat(Finds.Daily.Values.SelectMany(d => d)))
            if (ItemDef.Get(i) is { Value: <= 0 }) errors.Add($"item {i}: can't be sold");

        // one year of shop, merchant and request-board days
        for (var day = 0; day < Calendar.DaysPerSeason * 4; day++)
        {
            foreach (var (item, price) in Shop.Stock(day).Concat(Events.Stock(day)))
            {
                Item($"shop day {day}", item);
                if (price <= 0) errors.Add($"shop day {day}: {item} costs {price}");
            }

            if (Shop.Stock(day).Any(s => Crop.FromSeeds(s.Item) is { } c && c.Season != Calendar.Season(day)))
                errors.Add($"shop day {day}: sells seeds out of season");
            foreach (var r in Requests.Today(day, new Dictionary<string, int>()))
            {
                Item($"request day {day}", r.Item);
                Npc($"request day {day}", r.Npc);
            }
        }

        // the calendar: days count 1..DaysPerSeason, seasons go round, a year is four seasons
        for (var d = 0; d < Calendar.DaysPerSeason * 8; d++)
            if (Calendar.Day(d) is < 1 || Calendar.Day(d) > Calendar.DaysPerSeason || Calendar.Season(d) is < 0 or > 3 ||
                Calendar.Year(d) != d / (Calendar.DaysPerSeason * 4) + 1)
                errors.Add($"calendar: day {d} is {Calendar.Day(d)}/{Calendar.Season(d)}/{Calendar.Year(d)}");

        // skills: exactly Need(level) points reach a level, one less does not
        for (var s = 0; s < Skills.All.Length; s++)
        {
            if (Skills.Paths[s].Length != 2 || Skills.Paths[s].Any(t => t.Length != 2)) errors.Add($"skill {s}: needs 2x2 paths");
            for (var lv = 1; lv <= Skills.Max; lv++)
            {
                var stat = Skills.All[s].Stats[0];
                var at = Skills.Level(new Dictionary<string, int> { [stat] = Skills.Need(lv) }, s);
                var below = Skills.Level(new Dictionary<string, int> { [stat] = Skills.Need(lv) - 1 }, s);
                if (at != lv || below != lv - 1) errors.Add($"skill {Skills.All[s].Id}: {Skills.Need(lv)} points give level {at}, one less {below}");
            }
        }

        // the world map: real levels, one sticker each; the bag knows what kind every item is
        foreach (var p in WorldMap.Places) Level("world map", p.Path);
        Unique("world map", WorldMap.Places.Select(p => p.Path));
        foreach (var (id, kind) in new[] { ("turnip", "crop"), ("turnip_gold", "crop"), ("apple", "crop"), ("turnip_seeds", "seeds"), ("koi", "fish"), ("ladybug", "find"),
                     ("pie", "food"), ("wood", "other"), ("shovel", "tool"), ("blade", "gear"), ("chest", "decor"), (Home.Snowman, "decor") })
            if (ItemDef.Get(id)?.Kind != kind) errors.Add($"bag: {id} is a '{ItemDef.Get(id)?.Kind}', not a '{kind}'");
        foreach (var i in ItemDef.All.Where(i => !ItemDef.Kinds.Contains(i.Kind))) errors.Add($"bag: {i.Id} has unknown kind '{i.Kind}'");
        Items("seats", Resting.Seats.Select(x => x.Item));
        Unique("professions", Skills.Paths.SelectMany(p => p.SelectMany(t => t)));
        return errors;
    }
}
