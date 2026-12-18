using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Overnight machines on the farm (see Maker): put up to five of something in, and the next morning it's turned into
/// something worth more. Preserves jars take any crop, berries or apples; cheese presses take milk; looms take wool;
/// smokers take everyday fish (not the rare ones). Each machine's
/// state is three story variables (so it saves with the world): mk_<name> = output (index in Outputs, +1),
/// mk_<name>_n = how many, mk_<name>_day = the day it was filled. The host decides.
public partial class Makers : Node
{
    public const int Batch = 5;

    /// input -> output, per machine kind.
    public static readonly Dictionary<string, Dictionary<string, string>> Recipes = new()
    {
        ["jar"] = Crop.All.SelectMany(c => c.Kinds).Concat(new[] { "berry", "apple" }).ToDictionary(i => i, i => $"jar_{Crop.Plain(i)}"),
        ["press"] = new() { ["milk"] = "cheese" },
        ["loom"] = new() { ["wool"] = "cloth" },
        ["smoker"] = Fishing.Catches.Select(c => c.Item).Where(i => i is not ("boot" or "golden_fish" or "koi"))
            .ToDictionary(i => i, _ => "smoked_fish"),
    };

    public static readonly string[] Outputs = Recipes.Values.SelectMany(r => r.Values).Distinct().ToArray();

    Game G => GetParent<Game>();
    long Me => Multiplayer.GetUniqueId();

    public static Maker? Near(SceneTree tree, Vector3 at) => Shop.Near(tree, "maker", at) as Maker;

    public static (string? Out, int N, int Day) State(IReadOnlyDictionary<string, int> vars, string name) =>
        (vars.GetValueOrDefault($"mk_{name}") is var o and > 0 && o <= Outputs.Length ? Outputs[o - 1] : null,
            vars.GetValueOrDefault($"mk_{name}_n"), vars.GetValueOrDefault($"mk_{name}_day"));

    public static bool IsReady(IReadOnlyDictionary<string, int> vars, int today, string name) =>
        State(vars, name) is { Out: not null } s && today > s.Day;

    /// Machines anywhere that are done (for the morning summary).
    public int ReadyCount() => G.Story.Vars.Keys.Where(k => k.StartsWith("mk_") && k.Count(c => c == '_') == 1)
        .Count(k => IsReady(G.Story.Vars, G.Sky.DayCount, k[3..]));

    /// First thing in my bag this machine takes.
    string? Input(long id, string kind) =>
        (G.Loot.Bags.GetValueOrDefault(id) ?? new()).Keys.OrderBy(k => k).FirstOrDefault(k => Recipes[kind].ContainsKey(k));

    public string Prompt(Maker m)
    {
        var s = State(G.Story.Vars, m.Name);
        if (s.Out != null)
            return G.Sky.DayCount > s.Day
                ? L.T("Maker_Collect", s.N, ItemDef.Get(s.Out)?.Name)
                : L.T("Maker_Working", ItemDef.Get(s.Out)?.Name);
        return Input(Me, m.Kind) is { } item
            ? L.T("Maker_Fill", m.Title, ItemDef.Get(item)?.Name)
            : L.T("Maker_Need" + Maker.Cap(m.Kind), m.Title);
    }

    public void Request(Maker m) => RpcId(1, nameof(Use), m.Name);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Use(string name)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        if (G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p || Near(GetTree(), p.GlobalPosition) is not { } m ||
            m.Name != name) return;
        var vars = G.Story.Vars;
        var s = State(vars, name);
        if (s.Out != null)
        {
            if (G.Sky.DayCount <= s.Day) return; // still working
            G.Loot.AddItem(id, s.Out, s.N);
            foreach (var k in new[] { "", "_n", "_day" }) vars.Remove($"mk_{name}{k}");
            G.Pets.Count(id, "harvest");
            GD.Print($"maker {name}: collected {s.Out} x{s.N}");
        }
        else if (Input(id, m.Kind) is { } item)
        {
            var n = Mathf.Min(Batch, G.Loot.Count(id, item));
            G.Loot.AddItem(id, item, -n);
            vars[$"mk_{name}"] = System.Array.IndexOf(Outputs, Recipes[m.Kind][item]) + 1;
            vars[$"mk_{name}_n"] = n;
            vars[$"mk_{name}_day"] = G.Sky.DayCount;
            GD.Print($"maker {name}: filled {item} x{n}");
        }
        else return;

        G.Story.PushVars();
        Rpc(nameof(Used), name);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Used(string name)
    {
        if (GetTree().GetNodesInGroup("maker").OfType<Maker>().FirstOrDefault(m => m.Name == name) is { } m)
        {
            Audio.PlayAt(m.GlobalPosition, "pickup");
            G.NearestPlayer(m.GlobalPosition)?.Chibi.Swing();
            Fx.Stars(m, Vector3.Up * 1.2f, Toon.Butter);
        }
    }
}
