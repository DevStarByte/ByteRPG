using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Crops on every FarmPlot. The host owns all plants (in every level) and sends the current level's to everyone.
/// Plant seeds (F on an empty tile, or click seeds in the bag), water once a day (rain does it for you), and a
/// watered crop grows one day each morning. Anyone can water or harvest anything: the farm is shared.
/// Fertilizer on a tile gives one more crop at every harvest until the crop is gone. From summer on, crows come at
/// night and peck up a crop on fields with no scarecrow nearby (see FarmBuild). A harvest can come out silver or gold
/// (Crop.Quality): fertilizer, farming levels and never letting the crop go dry make it likelier.
public partial class Farm : Node
{
    public const float Reach = 0.9f;

    // Dry: it spent a morning unwatered while growing (only costs it the never-dry bonus to quality)
    record Plant(string Crop, int Age, bool Watered, bool Dry = false);

    readonly Dictionary<string, Plant> _plants = new(); // host: every level
    readonly Dictionary<string, Plant> _here = new(); // everyone: plants in the current level
    readonly Dictionary<string, Node3D> _views = new(); // everyone: one per tile in the current level
    readonly RandomNumberGenerator _rng = new();
    Game G => GetParent<Game>();
    long Me => Multiplayer.GetUniqueId();

    public override void _Ready()
    {
        if (!Multiplayer.IsServer()) return;
        CallDeferred(MethodName.Push); // draw the soil of the first level
        G.Sky.DayStarted += NewDay;
        G.Sky.WeatherChanged += () =>
        {
            if (G.Sky.Raining && WaterAll()) Push();
        };
    }

    // ---------- tiles ----------

    IEnumerable<(FarmPlot Plot, int I, string Key)> Tiles() =>
        GetTree().GetNodesInGroup("farm_plot").OfType<FarmPlot>()
            .Where(p => p.IsInsideTree() && !p.IsQueuedForDeletion())
            .SelectMany(p => Enumerable.Range(0, p.Count).Select(i => (p, i, Key(p, i))));

    string Key(FarmPlot p, int i) => $"{G.World.At(p.GlobalPosition)}|{p.Name}|{i}";

    /// The tile under/next to a position, if any.
    public (FarmPlot Plot, int I, string Key)? TileNear(Vector3 at)
    {
        (FarmPlot, int, string)? best = null;
        var bestD = Reach;
        foreach (var t in Tiles())
        {
            var d = (t.Plot.ToGlobal(t.Plot.TileCenter(t.I)) with { Y = at.Y }).DistanceTo(at);
            if (d < bestD) (best, bestD) = (t, d);
        }

        return best;
    }

    /// Host: is any field tile within r of a spot (something built there would cover it)?
    public bool TilesWithin(Vector3 at, float r) =>
        Tiles().Any(t => (t.Plot.ToGlobal(t.Plot.TileCenter(t.I)) with { Y = 0 }).DistanceTo(at with { Y = 0 }) < r + FarmPlot.Tile / 2);

    /// Seeds in my bag that can grow now (first one is what F plants).
    public string? SeedToPlant(long id) => (G.Loot.Bags.GetValueOrDefault(id) ?? new()).Keys.OrderBy(k => k)
        .FirstOrDefault(k => Crop.FromSeeds(k) is { } c && c.Season == G.Sky.Season);

    public string Prompt(string key) => Fertilized(key) && !HasSprinkler(key) ? $"{TilePrompt(key)} · {L.T("Farm_Fertilized")}" : TilePrompt(key);

    string TilePrompt(string key)
    {
        if (HasSprinkler(key)) return L.T("Farm_Sprinkler");
        if (!_here.TryGetValue(key, out var p) || Crop.Get(p.Crop) is not { } c)
            return SeedToPlant(Me) is { } s
                ? L.T("Farm_Plant", ItemDef.Get(s)?.Name)
                : (G.Loot.Bags.GetValueOrDefault(Me) ?? new()).Keys.Any(k => Crop.FromSeeds(k) != null)
                ? L.T("Farm_WrongSeason")
                : L.T("Farm_BuySeeds");
        if (p.Age >= c.Days)
            return L.T("Farm_Harvest", c.Name);
        return p.Watered ? L.T("Farm_Growing", c.Name, p.Age + 1, c.Days) : L.T("Farm_Water", c.Name);
    }

    // ---------- actions ----------

    public void Request(string key) => RpcId(1, nameof(Act), key, "");

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Act(string key, string seeds)
    {
        if (!Multiplayer.IsServer())
            return;
        long id = Multiplayer.GetRemoteSenderId();
        Do(id == 0 ? 1 : id, key, seeds);
    }

    /// Host: plant, harvest or water, whichever the tile needs.
    void Do(long id, string key, string seeds)
    {
        if (G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } me || TileNear(me.GlobalPosition) is not { } t ||
            t.Key != key) return;
        if (HasSprinkler(key))
        {
            G.Story.Vars.Remove(SprinklerVar(key));
            G.Story.PushVars();
            G.Loot.AddItem(id, "sprinkler", 1);
            Rpc(nameof(Did), key, "harvest");
            GD.Print($"sprinkler picked up at {key}");
        }
        else if (!_plants.TryGetValue(key, out var p))
        {
            seeds = seeds == "" ? SeedToPlant(id) ?? "" : seeds;
            if (Crop.FromSeeds(seeds) is not { } crop || G.Loot.Count(id, seeds) <= 0)
                return;
            if (crop.Season != G.Sky.Season)
            {
                RpcId(id, nameof(Note), L.Msg("Farm_OnlyIn", L.ItemRef(crop.Id), L.Ref("Season_" + Calendar.Seasons[crop.Season])));
                return;
            }

            G.Loot.AddItem(id, seeds, -1);
            _plants[key] = new Plant(crop.Id, 0, G.Sky.Raining);
            Rpc(nameof(Did), key, "plant");
            G.Pets.Count(id, "plant");
            GD.Print($"planted {crop.Id} at {key}");
        }
        else if (Crop.Get(p.Crop) is { } c && p.Age >= c.Days)
        {
            var n = (_rng.Randf() < 0.2f + 0.05f * G.Pets.Skill(id, Skills.Farming) + (G.Pets.Has(id, "grower") ? 0.15f : 0) ? 2 : 1) + (Fertilized(key) ? 1 : 0);
            var quality = Crop.Quality(_rng.Randf(), Fertilized(key), G.Pets.Skill(id, Skills.Farming), !p.Dry);
            G.Loot.AddItem(id, c.Kinds[quality], n);
            if (quality > 0) RpcId(id, nameof(Note), L.Msg(quality == 2 ? "Farm_Gold" : "Farm_Silver", L.ItemRef(c.Kinds[quality])));
            if (c.Regrow > 0)
                _plants[key] = p with { Age = c.Days - c.Regrow, Dry = false };
            else
            {
                _plants.Remove(key);
                Unfertilize(key);
            }
            Rpc(nameof(Did), key, "harvest");
            G.GiveXp(me.GlobalPosition, 3);
            G.Pets.Count(id, "harvest");
            GD.Print($"harvested {c.Kinds[quality]} x{n}");
            G.Villagers.Did("harvest");
        }
        else if (!p.Watered)
        {
            // a better watering can also waters the neighbours: a row of three, or a 3x3 square
            var can = Tools.Can(G.Loot, id);
            foreach (var k in Around(t.Plot, t.I, can == 0 ? 0 : 1, can == 2 ? 1 : 0))
            {
                if (!_plants.TryGetValue(k, out var q) || q.Watered) continue;
                _plants[k] = q with { Watered = true };
                Rpc(nameof(Did), k, "water");
            }

            GD.Print($"watered {key} (can {can})");
        }
        else
            return;

        Push();
    }

    /// Keys of the tiles within dx columns and dz rows of tile i on the same plot (i itself included).
    List<string> Around(FarmPlot plot, int i, int dx, int dz)
    {
        var (c0, reach) = (plot.TileCenter(i), FarmPlot.Tile * 1.1f);
        return Tiles().Where(x => x.Plot == plot).Where(x =>
        {
            var d = x.Plot.TileCenter(x.I) - c0;
            return Mathf.Abs(d.X) <= reach * dx + 0.1f && Mathf.Abs(d.Z) <= reach * dz + 0.1f;
        }).Select(x => x.Key).ToList();
    }

    // ---------- sprinklers: a tile can hold one instead of a crop; each morning it waters the 3x3 around it ----------

    static string SprinklerVar(string key) => "spr_" + key;
    bool HasSprinkler(string key) => G.Story.Vars.ContainsKey(SprinklerVar(key));

    /// Host: a sprinkler clicked in the bag goes on the empty tile the player stands at.
    public bool PlaceSprinkler(long id)
    {
        if (G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } me || TileNear(me.GlobalPosition) is not { } t ||
            _plants.ContainsKey(t.Key) || HasSprinkler(t.Key) || G.Loot.Count(id, "sprinkler") <= 0) return false;
        G.Loot.AddItem(id, "sprinkler", -1);
        G.Story.Vars[SprinklerVar(t.Key)] = 1;
        G.Story.PushVars();
        Push();
        Rpc(nameof(Did), t.Key, "plant");
        GD.Print($"sprinkler placed at {t.Key}");
        return true;
    }

    /// Host, mornings: every sprinkler waters the crops around it, in every level.
    int Sprinkle()
    {
        var n = 0;
        foreach (var key in G.Story.Vars.Keys.Where(k => k.StartsWith("spr_")).Select(k => k[4..]).ToList())
        {
            // the plot may not be loaded, so neighbours come from the tile index (key is "level|plot|index")
            var cut = key.LastIndexOf('|');
            if (cut < 0 || !int.TryParse(key[(cut + 1)..], out var i)) continue;
            foreach (var j in Neighbours(i, SprinklerCols, SprinklerRows))
                if (_plants.TryGetValue($"{key[..cut]}|{j}", out var q) && !q.Watered)
                {
                    _plants[$"{key[..cut]}|{j}"] = q with { Watered = true };
                    n++;
                }
        }

        return n;
    }

    // ---------- fertilizer: story var fert_<tile>, until the crop on it is gone ----------

    static string FertVar(string key) => "fert_" + key;
    bool Fertilized(string key) => G.Story.Vars.ContainsKey(FertVar(key));

    void Unfertilize(string key)
    {
        if (G.Story.Vars.Remove(FertVar(key))) G.Story.PushVars();
    }

    /// Host: fertilizer clicked in the bag goes on the tile the player stands at (empty or growing, not a sprinkler).
    public bool Fertilize(long id)
    {
        if (G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } me || TileNear(me.GlobalPosition) is not { } t ||
            HasSprinkler(t.Key) || Fertilized(t.Key) || G.Loot.Count(id, "fertilizer") <= 0) return false;
        G.Loot.AddItem(id, "fertilizer", -1);
        G.Story.Vars[FertVar(t.Key)] = 1;
        G.Story.PushVars();
        Push();
        Rpc(nameof(Did), t.Key, "plant");
        GD.Print($"fertilized {t.Key}");
        return true;
    }

    // ---------- crows ----------

    public static float CrowChance = 0.3f; // tests set it to 1

    /// Host, mornings from summer of the first year on: each field with 3 or more crops and no scarecrow within
    /// FarmBuild.ScarecrowRange may lose one crop. Returns how many were eaten.
    int Crows()
    {
        if (G.Sky.DayCount < Calendar.DaysPerSeason) return 0; // the first spring is a quiet one
        var eaten = 0;
        foreach (var field in _plants.Keys.GroupBy(k => k[..k.LastIndexOf('|')]).Where(f => f.Count() >= 3).ToList())
        {
            var cut = field.Key.IndexOf('|');
            var (level, plot) = (field.Key[..cut], field.Key[(cut + 1)..]);
            if (PlotCenter(level, plot) is not { } local) continue; // can't tell where it is: leave it be
            var center = local + World.Origin(level);
            if (G.Home.Positions("scarecrow", level).Any(s => (s with { Y = 0 }).DistanceTo(center with { Y = 0 }) <= FarmBuild.ScarecrowRange) ||
                _rng.Randf() >= CrowChance) continue;
            var victim = field.ElementAt(_rng.RandiRange(0, field.Count() - 1));
            GD.Print($"crow ate {_plants[victim].Crop} at {victim}");
            _plants.Remove(victim);
            Unfertilize(victim);
            eaten++;
        }

        return eaten;
    }

    static readonly Dictionary<string, Dictionary<string, Vector3>> PlotCenters = new();

    /// Where a plot sits in its level, read from the level file, so it works when nobody is there.
    static Vector3? PlotCenter(string level, string plot)
    {
        if (!PlotCenters.TryGetValue(level, out var d))
        {
            PlotCenters[level] = d = new();
            if (ResourceLoader.Exists(level) && GD.Load<PackedScene>(level).GetState() is { } st)
                for (var i = 0; i < st.GetNodeCount(); i++)
                for (var j = 0; j < st.GetNodePropertyCount(i); j++)
                    if (st.GetNodePropertyName(i, j) == "transform")
                        d[st.GetNodeName(i)] = st.GetNodePropertyValue(i, j).AsTransform3D().Origin;
        }

        return d.TryGetValue(plot, out var v) ? v : null;
    }

    // shortcut: every FarmPlot in the game is 4x3; if plots of other sizes appear, store Cols with the sprinkler
    const int SprinklerCols = 4, SprinklerRows = 3;

    public static IEnumerable<int> Neighbours(int i, int cols, int rows)
    {
        var (x, z) = (i % cols, i / cols);
        for (var dz = -1; dz <= 1; dz++)
        for (var dx = -1; dx <= 1; dx++)
            if (x + dx >= 0 && x + dx < cols && z + dz >= 0 && z + dz < rows)
                yield return (z + dz) * cols + x + dx;
    }

    /// Ripe crops anywhere (for the morning summary).
    public int RipeCount() => _plants.Values.Count(p => Crop.Get(p.Crop) is { } c && p.Age >= c.Days);

    /// Host: seeds clicked in the bag; plant on the tile the player stands at.
    public bool PlantFromBag(long id, string seeds)
    {
        if (G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } me || TileNear(me.GlobalPosition) is not { } t || _plants.ContainsKey(t.Key) || HasSprinkler(t.Key))
            return false;
        Do(id, t.Key, seeds);
        return true;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Did(string key, string what)
    {
        if (!_views.TryGetValue(key, out var v))
            return;
        Audio.PlayAt(v.GlobalPosition, what switch { "plant" => "gather", "water" => "splash", _ => "pickup" },
            what == "water" ? -6 : 0);
        if (what == "water")
            Fx.Ring(v, Vector3.Zero, Toon.Sky, 0.6f);
        if (what is "plant" or "water") G.NearestPlayer(v.GlobalPosition)?.Chibi.Swing();
        if (what == "harvest")
        {
            Fx.Stars(v, Vector3.Up * 0.4f, Toon.Butter);
            Fx.Squash(v);
            // whoever stands closest pulled it up: they squash too
            G.NearestPlayer(v.GlobalPosition)?.Chibi.Bump();
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Note(string text) => G.Chat.Add(text, Toon.Ink.Lightened(0.5f));

    // ---------- days ----------

    /// Host: morning. Watered crops grow a day, then everything is dry again (unless it rains). A new season withers what doesn't fit.
    void NewDay(bool newSeason)
    {
        var (withered, grew) = (0, 0);
        foreach (var (key, p) in _plants.ToList())
        {
            if (Crop.Get(p.Crop) is not { } c)
            {
                _plants.Remove(key);
                continue;
            }

            if (newSeason && c.Season != G.Sky.Season && !G.Projects.Built("greenhouse"))
            {
                _plants.Remove(key);
                Unfertilize(key);
                withered++;
                continue;
            }

            _plants[key] = new Plant(p.Crop, p.Watered ? Mathf.Min(p.Age + 1, c.Days) : p.Age, false, p.Dry || !p.Watered && p.Age < c.Days);
            if (p.Watered)
                grew++;
        }

        GD.Print($"farm: {grew} of {_plants.Count} crops grew, {withered} withered, {Sprinkle()} sprinkled");
        if (Crows() is var eaten and > 0)
        {
            GD.Print($"crows ate {eaten}");
            Rpc(nameof(Note), L.Msg("Farm_Crows", eaten));
        }
        if (G.Sky.Raining)
            WaterAll();
        if (withered > 0)
            Rpc(nameof(Note), withered == 1 ? L.Msg("Farm_Withered1") : L.Msg("Farm_WitheredN", withered));
        Push();
    }

    /// Host: water every crop now (a villager spouse doing the morning round). Returns how many needed it.
    public int WaterEverything()
    {
        var n = _plants.Count(p => !p.Value.Watered);
        if (WaterAll()) Push();
        return n;
    }

    bool WaterAll()
    {
        var any = false;
        foreach (var (key, p) in _plants.ToList().Where(p => !p.Value.Watered))
        {
            _plants[key] = p with { Watered = true };
            any = true;
        }

        return any;
    }

    // ---------- sync and views ----------

    /// Host: send each player the plants of the level they are in (after changes, level loads and joins).
    public void Push()
    {
        foreach (var id in G.Roster.Keys)
        {
            var prefix = G.LevelOf(id) + "|";
            var here = _plants.Where(p => p.Key.StartsWith(prefix)).ToList();
            RpcId(id, nameof(SetPlants), here.Select(p => p.Key).ToArray(), here.Select(p => p.Value.Crop).ToArray(), here.Select(p => p.Value.Age).ToArray(), here.Select(p => p.Value.Watered ? 1 : 0).ToArray());
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SetPlants(string[] keys, string[] crops, int[] ages, int[] watered)
    {
        _here.Clear();
        for (var i = 0; i < keys.Length; i++)
            _here[keys[i]] = new Plant(crops[i], ages[i], watered[i] != 0);
        Redraw();
    }

    /// Level changed: drop the old level's views (the host pushes the new level's plants next).
    public void ClearViews()
    {
        foreach (var v in _views.Values)
            if (IsInstanceValid(v))
                v.QueueFree();
        _views.Clear();
        _here.Clear();
    }

    void Redraw()
    {
        foreach (var (plot, i, key) in Tiles().Where(t => t.Key.StartsWith(G.World.Current + "|")))
        {
            if (!_views.TryGetValue(key, out var v) || !IsInstanceValid(v))
            {
                v = new Node3D { Position = plot.TileCenter(i) };
                plot.AddChild(v);
                _views[key] = v;
            }

            var state = _here.GetValueOrDefault(key);
            var spr = HasSprinkler(key);
            var fert = Fertilized(key);
            var look = (spr ? "sprinkler" : state == null ? "" : $"{state.Crop}:{state.Age}:{state.Watered}") + (fert ? ":fert" : "");
            if (v.HasMeta("look") && (string)v.GetMeta("look") == look) continue;
            if (v.HasMeta("look")) Fx.Squash(v); // grew, got watered or planted: not when the level is first drawn
            v.SetMeta("look", look);
            foreach (var c in v.GetChildren()) c.QueueFree();
            Toon.Add(v, new BoxMesh { Size = new Vector3(FarmPlot.Tile * 0.9f, 0.08f, FarmPlot.Tile * 0.9f) },
                (state?.Watered == true ? FarmPlot.WetSoil : FarmPlot.Soil).Darkened(fert ? 0.18f : 0), Vector3.Up * 0.04f, false);
            if (spr) DrawSprinkler(v);
            else if (state != null && Crop.Get(state.Crop) is { } crop) DrawCrop(v, crop, state.Age);
        }
    }

    static void DrawSprinkler(Node3D v)
    {
        Toon.Add(v, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.08f, Height = 0.4f, RadialSegments = 6 },
            new Color("#e0a070"), Vector3.Up * 0.25f);
        Toon.Add(v, new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.12f, Height = 0.08f, RadialSegments = 8 },
            Toon.Sky, Vector3.Up * 0.48f);
    }

    /// Sprout, then a growing leafy bush, then the ripe crop (placeholder shapes, like everything else).
    static void DrawCrop(Node3D v, Crop c, int age)
    {
        var leaf = new Color("#7fd6a0");
        var k = (float)age / c.Days;
        if (k < 0.34f)
        {
            foreach (var s in new[] { -1, 1 })
            {
                var m = Toon.Add(v, new BoxMesh { Size = new Vector3(0.16f, 0.03f, 0.08f) }, leaf,
                    new Vector3(s * 0.07f, 0.16f, 0), false);
                m.Rotation = new Vector3(0, 0, s * 0.5f);
            }

            Toon.Add(v,
                new CylinderMesh { TopRadius = 0.015f, BottomRadius = 0.015f, Height = 0.12f, RadialSegments = 4 },
                leaf.Darkened(0.2f), Vector3.Up * 0.1f, false);
            return;
        }

        var ripe = k >= 1;
        // a ripe big crop (melon, pumpkin) sits on low leaves; other ripe crops show their fruit on top of the bush
        var size = ripe && c.Big ? 0.2f : Mathf.Lerp(0.18f, 0.32f, k);
        var top = 0.08f + size * 1.3f;
        Toon.Add(v, new SphereMesh { Radius = size, Height = size * 1.4f, RadialSegments = 7, Rings = 4 }, leaf,
            Vector3.Up * (0.08f + size * 0.6f));
        if (!ripe) return;
        if (c.Big)
            Toon.Add(v, new SphereMesh { Radius = 0.34f, Height = 0.56f, RadialSegments = 10, Rings = 5 }, c.Color,
                new Vector3(0.05f, 0.3f, 0.12f));
        else
            for (var i = 0; i < 3; i++)
                Toon.Add(v, new SphereMesh { Radius = 0.11f, Height = 0.19f, RadialSegments = 6, Rings = 3 }, c.Color,
                    new Vector3(Mathf.Cos(i * 2.1f) * 0.15f, top - 0.04f, Mathf.Sin(i * 2.1f) * 0.15f));
    }

    // ---------- save ----------

    public List<CropSave> Export() =>
        _plants.Select(p => new CropSave(p.Key, p.Value.Crop, p.Value.Age, p.Value.Watered, p.Value.Dry)).ToList();

    public void Import(List<CropSave> list)
    {
        foreach (var s in list.Where(s => Crop.Get(s.Crop) != null && s.Tile.Contains('|')))
            _plants[s.Tile] = new Plant(s.Crop, Mathf.Clamp(s.Age, 0, Crop.Get(s.Crop)!.Days), s.Watered, s.Dry);
    }

    /// Debug (screenshots): fill the current level's plots with every crop at every stage.
    public void DebugDemo()
    {
        var n = 0;
        foreach (var (_, _, key) in Tiles())
        {
            var c = Crop.All[n / 3 % Crop.All.Length];
            _plants[key] = new Plant(c.Id, (n % 3) switch { 0 => 0, 1 => c.Days / 2, _ => c.Days }, n % 2 == 0);
            n++;
        }

        Push();
    }

    /// Debug: grow everything in the current level to ripe.
    public void DebugRipen()
    {
        foreach (var (key, p) in _plants.ToList()) _plants[key] = p with { Age = Crop.Get(p.Crop)!.Days };
        Push();
    }
}