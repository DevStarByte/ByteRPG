using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Farm animals in the pen on the farm, shared by the whole world like the fields. Buy them at the pen gate, pet
/// each one once a day (F next to it) for hearts, and every animal petted yesterday leaves something in the pen
/// the next morning: eggs (golden ones from very happy chickens), milk, wool. Upgrading the pen makes room for more,
/// and so do a coop and a barn built on the farm; with a silo there, animals nobody petted still make something.
/// Everything is kept in story variables (saved and synced already):
///   animals_<kind> = how many, aheart_<kind>_<i> = hearts 0..10, apet_<kind>_<i> = day petted + 1,
///   prod_<item> = waiting to be collected, pen_tier = 0..2.
public partial class Animals : Node
{
    public const int MaxHearts = 10;
    public const float PetReach = 1.3f;

    public static readonly (string Kind, string Product, int Price)[] Kinds =
        { ("chicken", "egg", 400), ("cow", "milk", 900), ("sheep", "wool", 800) };

    public static readonly (int Room, Dictionary<string, int> Cost)[] Tiers =
    {
        (4, new()),
        (8, new() { ["coin"] = 2000, ["wood"] = 30, ["stone"] = 20 }),
        (12, new() { ["coin"] = 5000, ["wood"] = 50, ["stone"] = 40, ["iron_ore"] = 10 }),
    };

    readonly List<(string Kind, int I, Node3D View)> _views = new(); // everyone: animals in the current level
    readonly RandomNumberGenerator _rng = new();
    string _drawn = "";
    Game G => GetParent<Game>();
    Dictionary<string, int> Vars => G.Story.Vars;

    public override void _Ready()
    {
        G.Story.VarsChanged += Redraw;
        if (Multiplayer.IsServer()) G.Sky.DayStarted += _ => Morning();
    }

    public override void _ExitTree() => G.Story.VarsChanged -= Redraw;

    int Count(string kind) => Vars.GetValueOrDefault("animals_" + kind);
    int Total => Kinds.Sum(k => Count(k.Kind));
    int Tier => Mathf.Clamp(Vars.GetValueOrDefault("pen_tier"), 0, Tiers.Length - 1);

    /// Room in the pen: its tier, plus 4 for a coop and 4 for a barn built on the farm (see Home, built_<item>).
    int Room => Tiers[Tier].Room + (Vars.GetValueOrDefault("built_coop") > 0 ? 4 : 0) + (Vars.GetValueOrDefault("built_barn") > 0 ? 4 : 0);
    int Hearts(string kind, int i) => Vars.GetValueOrDefault($"aheart_{kind}_{i}");
    bool PettedToday(string kind, int i) => Vars.GetValueOrDefault($"apet_{kind}_{i}") == G.Sky.DayCount + 1;
    static string KindName(string kind) => L.T("Animal_" + kind);

    Node3D? Pen => GetTree().GetNodesInGroup("animal_pen").OfType<Node3D>().FirstOrDefault(n => n.IsInsideTree());

    // ---------- interaction ----------

    /// The animal right next to me, if any.
    public (string Kind, int I)? Near(Vector3 at)
    {
        var best = _views.Where(v => IsInstanceValid(v.View) && v.View.IsInsideTree() && (v.View.GlobalPosition with { Y = at.Y }).DistanceTo(at) < PetReach)
            .OrderBy(v => v.View.GlobalPosition.DistanceTo(at)).FirstOrDefault();
        return best.View == null ? null : (best.Kind, best.I);
    }

    public string Prompt((string Kind, int I) a) => PettedToday(a.Kind, a.I)
        ? L.T("Prompt_AnimalHappy", KindName(a.Kind), Hearts(a.Kind, a.I), MaxHearts)
        : L.T("Prompt_Pet", KindName(a.Kind));

    public static Node3D? GateNear(SceneTree tree, Vector3 at) => Shop.Near(tree, "animal_pen_gate", at);

    public void RequestPet((string Kind, int I) a) => RpcId(1, nameof(DoPet), a.Kind, a.I);

    long Sender()
    {
        var id = Multiplayer.GetRemoteSenderId();
        return id == 0 ? 1 : id;
    }

    bool AtPen(long id) => G.Players.GetNodeOrNull<Player>(id.ToString()) is { } p && Pen is { } pen &&
                           (pen.GlobalPosition with { Y = 0 }).DistanceTo(p.GlobalPosition with { Y = 0 }) < AnimalPen.W;

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void DoPet(string kind, int i)
    {
        if (!Multiplayer.IsServer()) return;
        var id = Sender();
        if (!AtPen(id) || i < 0 || i >= Count(kind) || PettedToday(kind, i)) return;
        Vars[$"apet_{kind}_{i}"] = G.Sky.DayCount + 1;
        Vars[$"aheart_{kind}_{i}"] = Mathf.Min(Hearts(kind, i) + 1, MaxHearts);
        G.Story.PushVars();
        G.Pets.Count(id, "pet_animal");
        Rpc(nameof(Petted), kind, i);
        GD.Print($"petted {kind} {i}: hearts {Hearts(kind, i)}");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Petted(string kind, int i)
    {
        if (_views.FirstOrDefault(v => v.Kind == kind && v.I == i).View is not { } v || !IsInstanceValid(v) || !v.IsInsideTree()) return;
        Fx.Number(G, v.GlobalPosition + Vector3.Up * 1.4f, "<3", Toon.Pink);
        Audio.PlayAt(v.GlobalPosition, "gift");
        G.NearestPlayer(v.GlobalPosition)?.Chibi.Bump();
        var t = v.CreateTween(); // a happy little hop
        t.TweenProperty(v, "position:y", 0.35f, 0.12);
        t.TweenProperty(v, "position:y", 0f, 0.15);
    }

    // ---------- the pen menu ----------

    public void OpenMenu() => G.List.Open("pen", L.T("Pen_Title"), Toon.Peach, Rows,
        () => G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString()) is { } me &&
              GateNear(GetTree(), me.GlobalPosition) != null);

    List<ListUi.Row> Rows()
    {
        var me = Multiplayer.GetUniqueId();
        var rows = new List<ListUi.Row> { new(L.T("Pen_Room", Total, Room), Color: Toon.Ink.Lightened(0.3f)) };
        foreach (var (kind, product, _) in Kinds)
        {
            for (var i = 0; i < Count(kind); i++)
                rows.Add(new(L.T("Pen_Animal", KindName(kind), i + 1, Hearts(kind, i), MaxHearts) +
                             (PettedToday(kind, i) ? "  ✓" : ""), Color: Toon.Pink.Darkened(0.35f)));
            foreach (var item in product == "egg" ? new[] { "egg", "golden_egg" } : new[] { product })
                if (Vars.GetValueOrDefault("prod_" + item) is > 0 and var n)
                    rows.Add(new($"{ItemDef.Get(item)?.Name} x{n}", L.T("Pen_Collect"), () => RpcId(1, nameof(Collect))));
        }

        foreach (var (kind, _, price) in Kinds)
            rows.Add(new(L.T("Pen_BuyLine", KindName(kind), price), L.T("Pen_Buy"),
                Total < Room && G.Loot.Count(me, "coin") >= price ? () => RpcId(1, nameof(Buy), kind) : null));
        if (Tier + 1 < Tiers.Length)
        {
            var next = Tiers[Tier + 1];
            var cost = string.Join(", ", next.Cost.Select(c => $"{ItemDef.Get(c.Key)?.Name} {G.Loot.Count(me, c.Key)}/{c.Value}"));
            rows.Add(new(L.T("Pen_Upgrade", next.Room + Room - Tiers[Tier].Room, cost), L.T("Pen_UpgradeButton"),
                next.Cost.All(c => G.Loot.Count(me, c.Key) >= c.Value) ? () => RpcId(1, nameof(Upgrade)) : null));
        }

        return rows;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Buy(string kind)
    {
        if (!Multiplayer.IsServer()) return;
        var id = Sender();
        var k = Kinds.FirstOrDefault(x => x.Kind == kind);
        if (!AtPen(id) || k.Kind == null || Total >= Room || G.Loot.Count(id, "coin") < k.Price) return;
        G.Loot.AddItem(id, "coin", -k.Price);
        var i = Count(kind);
        Vars["animals_" + kind] = i + 1;
        Vars[$"aheart_{kind}_{i}"] = 0;
        Vars[$"apet_{kind}_{i}"] = 0;
        G.Story.PushVars();
        Rpc(nameof(Note), L.Msg("Pen_Welcome", G.Roster[id].Name, L.Ref("Animal_" + kind)));
        GD.Print($"bought {kind} ({i + 1})");
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Collect()
    {
        if (!Multiplayer.IsServer()) return;
        var id = Sender();
        if (!AtPen(id)) return;
        foreach (var key in Vars.Keys.Where(k => k.StartsWith("prod_")).ToList())
        {
            if (Vars[key] > 0) G.Loot.AddItem(id, key[5..], Vars[key]);
            Vars.Remove(key);
        }

        G.Story.PushVars();
        GD.Print($"collected animal products by {id}");
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Upgrade()
    {
        if (!Multiplayer.IsServer()) return;
        var id = Sender();
        if (!AtPen(id) || Tier + 1 >= Tiers.Length) return;
        var cost = Tiers[Tier + 1].Cost;
        if (cost.Any(c => G.Loot.Count(id, c.Key) < c.Value)) return;
        foreach (var (item, n) in cost) G.Loot.AddItem(id, item, -n);
        Vars["pen_tier"] = Tier + 1;
        G.Story.PushVars();
        Rpc(nameof(Note), L.Msg("Pen_Upgraded", G.Roster[id].Name, Room));
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Note(string text) => G.Chat.Add(text, Toon.Peach.Darkened(0.1f));

    /// Host: morning. Every animal that was petted yesterday leaves something in the pen.
    void Morning()
    {
        var made = 0;
        foreach (var (kind, product, _) in Kinds)
            for (var i = 0; i < Count(kind); i++)
            {
                // petted yesterday (day - 1 + 1), or fed from the silo on the farm
                if (Vars.GetValueOrDefault($"apet_{kind}_{i}") != G.Sky.DayCount && Vars.GetValueOrDefault("built_silo") == 0) continue;
                var item = kind == "chicken" && Hearts(kind, i) >= 8 && _rng.Randf() < 0.3f ? "golden_egg" : product;
                Vars["prod_" + item] = Vars.GetValueOrDefault("prod_" + item) + 1;
                made++;
            }

        if (made == 0) return;
        G.Story.PushVars();
        Rpc(nameof(Note), L.Msg("Pen_Morning", made));
        GD.Print($"animals made {made} things");
    }

    /// Debug bots: what the pen menu buttons do.
    public void DebugBuy(string kind) => RpcId(1, nameof(Buy), kind);
    public void DebugCollect() => RpcId(1, nameof(Collect));

    // ---------- views ----------

    /// Draw one little animal per animal owned, inside the pen of the current level.
    void Redraw()
    {
        var pen = Pen;
        var key = pen == null ? "" : $"{pen.GetInstanceId()}|{string.Join(",", Kinds.Select(k => Count(k.Kind)))}";
        if (key == _drawn) return;
        _drawn = key;
        foreach (var v in _views.Where(v => IsInstanceValid(v.View))) v.View.QueueFree();
        _views.Clear();
        if (pen == null) return;
        foreach (var (kind, _, _) in Kinds)
            for (var i = 0; i < Count(kind); i++)
            {
                var v = Build(kind);
                pen.AddChild(v);
                _views.Add((kind, i, v));
            }
    }

    /// Level changed: the pen (if any) is a new node, so draw again.
    public void LevelLoaded()
    {
        _drawn = "";
        _views.Clear();
        CallDeferred(MethodName.Redraw);
    }

    public override void _Process(double delta)
    {
        var t = Time.GetTicksMsec() / 1000f;
        for (var n = 0; n < _views.Count; n++) // wander slowly around the pen, facing where they go
        {
            var v = _views[n].View;
            if (!IsInstanceValid(v)) continue;
            var s = t * 0.12f + n * 2.4f;
            var to = new Vector3(Mathf.Sin(s) * (AnimalPen.W / 2 - 1.2f), v.Position.Y, Mathf.Cos(s * 0.8f + n) * (AnimalPen.D / 2 - 1f));
            var step = to - v.Position;
            var yaw = step.LengthSquared() > 0.0001f ? Mathf.Atan2(step.X, step.Z) : v.Rotation.Y;
            v.Rotation = new Vector3(Mathf.Sin(t * 2.5f + n) * 0.05f, yaw, Mathf.Sin(t * 6 + n) * 0.07f); // nod and waddle
            v.Position = v.Position.Lerp(to, (float)delta * 2);
        }
    }

    static Node3D Build(string kind)
    {
        var v = new Node3D();
        SphereMesh Ball(float r) => new() { Radius = r, Height = r * 2, RadialSegments = 10, Rings = 5 };
        var eye = Toon.Ink;
        switch (kind)
        {
            case "chicken":
                Toon.Add(v, Ball(0.28f), Colors.White, Vector3.Up * 0.3f);
                Toon.Add(v, Ball(0.18f), Colors.White, new Vector3(0, 0.6f, 0.15f));
                Toon.Add(v, new BoxMesh { Size = new Vector3(0.06f, 0.1f, 0.12f) }, new Color("#ff6f6f"), new Vector3(0, 0.8f, 0.15f));
                Toon.Add(v, new PrismMesh { Size = new Vector3(0.08f, 0.1f, 0.08f) }, Toon.Butter, new Vector3(0, 0.58f, 0.34f)).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
                foreach (var s in new[] { -1, 1 }) Toon.Add(v, Ball(0.025f), eye, new Vector3(s * 0.08f, 0.64f, 0.3f), false);
                break;
            case "cow":
                Toon.Add(v, new BoxMesh { Size = new Vector3(0.7f, 0.55f, 1f) }, Colors.White, Vector3.Up * 0.55f);
                Toon.Add(v, new BoxMesh { Size = new Vector3(0.3f, 0.3f, 0.02f) }, Toon.Ink.Lightened(0.2f), new Vector3(0.36f, 0.6f, 0.1f), false);
                Toon.Add(v, new BoxMesh { Size = new Vector3(0.45f, 0.4f, 0.4f) }, Colors.White, new Vector3(0, 0.75f, 0.6f));
                Toon.Add(v, new BoxMesh { Size = new Vector3(0.4f, 0.18f, 0.1f) }, Toon.Pink.Lightened(0.2f), new Vector3(0, 0.65f, 0.82f));
                foreach (var s in new[] { -1, 1 })
                {
                    Toon.Add(v, Ball(0.03f), eye, new Vector3(s * 0.12f, 0.85f, 0.81f), false);
                    Toon.Add(v, new CylinderMesh { TopRadius = 0.07f, BottomRadius = 0.07f, Height = 0.3f, RadialSegments = 6 }, Colors.White, new Vector3(s * 0.25f, 0.15f, s * 0.3f));
                }
                break;
            default: // sheep: a fluffy cloud with a little face
                foreach (var (x, y, z) in new[] { (0f, 0.45f, 0f), (0.2f, 0.5f, 0.15f), (-0.2f, 0.5f, 0.15f), (0.2f, 0.48f, -0.18f), (-0.2f, 0.48f, -0.18f), (0f, 0.62f, 0f) })
                    Toon.Add(v, Ball(0.25f), Toon.Cream.Lightened(0.3f), new Vector3(x, y, z));
                Toon.Add(v, Ball(0.17f), Toon.Ink.Lightened(0.35f), new Vector3(0, 0.55f, 0.38f));
                foreach (var s in new[] { -1, 1 }) Toon.Add(v, Ball(0.025f), Colors.White, new Vector3(s * 0.06f, 0.6f, 0.53f), false);
                break;
        }

        return v;
    }
}
