using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Town projects: the long goal the whole world works toward together. Each project waits as a roped-off building
/// site in town (see ProjectSite); anyone brings a few of the things it needs whenever they have them, and when it
/// is full it gets built for good and gives the town a small perk. The statue needs the other four first; the greenhouse and the bell tower open after the statue.
/// Story variables hold everything, so it saves with the world: proj_<id>_<item> = brought so far, project_<id> = 1
/// once built. The host decides.
public partial class Projects : Node
{
    public record Project(string Id, (string Item, int N)[] Needs, string[] After);

    public static readonly Project[] All =
    {
        new("garden", new[] { ("flower", 15), ("wood", 10), ("coin", 200) }, new string[0]),
        new("well", new[] { ("stone", 25), ("copper_ore", 5), ("coin", 400) }, new string[0]),
        new("market", new[] { ("egg", 10), ("wool", 5), ("apple", 6), ("coin", 600) }, new string[0]),
        new("lamps", new[] { ("wood", 20), ("iron_ore", 10), ("coin", 500) }, new string[0]),
        new("statue", new[] { ("gold_ore", 10), ("crystal", 5), ("coin", 1000) },
            new[] { "garden", "well", "market", "lamps" }),
        // the second tier opens once the statue stands
        new("greenhouse", new[] { ("wood", 40), ("crystal", 8), ("iron_ore", 15), ("coin", 1500) }, new[] { "statue" }),
        new("belltower", new[] { ("stone", 40), ("gold_ore", 8), ("copper_ore", 10), ("coin", 1500) }, new[] { "statue" }),
    };

    Game G => GetParent<Game>();

    public static bool Built(IReadOnlyDictionary<string, int> vars, string id) => vars.ContainsKey($"project_{id}");
    public bool Built(string id) => Built(G.Story.Vars, id);
    int Brought(string id, string item) => G.Story.Vars.GetValueOrDefault($"proj_{id}_{item}");
    bool Open(Project p) => p.After.All(Built);

    public static Node3D? SiteNear(SceneTree tree, Vector3 at, out string id)
    {
        var site = Shop.Near(tree, "project_site", at);
        id = site is ProjectSite s ? s.Project : "";
        return site;
    }

    public void OpenMenu(string id) => G.List.Open("project", L.T($"Project_{id}"), Toon.Peach, () => Rows(id),
        () => G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString()) is { } me &&
              SiteNear(GetTree(), me.GlobalPosition, out var near) != null && near == id);

    List<ListUi.Row> Rows(string id)
    {
        var p = All.First(x => x.Id == id);
        var me = Multiplayer.GetUniqueId();
        var rows = new List<ListUi.Row> { new(L.T($"Project_{id}_Perk"), Color: Toon.Ink.Lightened(0.3f)) };
        if (Built(id)) return rows.Append(new(L.T("Project_Built"), Color: Toon.Mint.Darkened(0.3f))).ToList();
        if (!Open(p))
            return rows.Append(new(L.T("Project_Locked"), Color: Toon.Ink.Lightened(0.45f))).ToList();
        foreach (var (item, n) in p.Needs)
        {
            var have = Brought(id, item);
            var text = L.T("Project_Line", ItemDef.Get(item)?.Name, have, n);
            var it = item;
            rows.Add(have >= n
                ? new(text + "  ✓", Color: Toon.Ink.Lightened(0.45f))
                : new(text + L.T("Project_YouHave", G.Loot.Count(me, item)), L.T("Project_Give"),
                    G.Loot.Count(me, item) > 0 ? () => RpcId(1, nameof(Give), id, it) : null));
        }

        return rows;
    }

    /// Debug: press Give on every line the bot can fill.
    public void DebugGive(string id)
    {
        foreach (var (item, _) in All.First(p => p.Id == id).Needs) RpcId(1, nameof(Give), id, item);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Give(string id, string item)
    {
        if (!Multiplayer.IsServer()) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (sender == 0) sender = 1;
        if (All.FirstOrDefault(x => x.Id == id) is not { } p || Built(id) || !Open(p) ||
            G.Players.GetNodeOrNull<Player>(sender.ToString()) is not { } pl ||
            SiteNear(GetTree(), pl.GlobalPosition, out var near) == null || near != id) return;
        if (p.Needs.FirstOrDefault(x => x.Item == item) is not { Item: not null } need) return;
        var n = Mathf.Min(need.N - Brought(id, item), G.Loot.Count(sender, item));
        if (n <= 0) return;
        G.Loot.AddItem(sender, item, -n);
        var vars = G.Story.Vars;
        vars[$"proj_{id}_{item}"] = Brought(id, item) + n;
        var name = G.Roster[sender].Name;
        var done = p.Needs.All(x => Brought(id, x.Item) >= x.N);
        if (done)
        {
            vars[$"project_{id}"] = 1;
            foreach (var x in p.Needs) vars.Remove($"proj_{id}_{x.Item}");
            // the town thanks everyone: every villager likes you a little more (the statue: a lot more)
            foreach (var npc in G.Story.Residents)
                vars[$"hearts_{npc.Id}"] = Mathf.Min(Villagers.Hearts(vars, npc.Id) + (id == "statue" ? 2 : 1),
                    Villagers.Cap(vars, npc.Id));
        }

        G.Story.PushVars();
        Rpc(nameof(Given), name, id, item, n, done);
        GD.Print($"project {id}: {name} gave {item} x{n}{(done ? ", built" : "")}");
        G.Villagers.Did("project");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Given(string who, string id, string item, int n, bool done)
    {
        G.Chat.Add(L.T("Project_Gave", who, n, ItemDef.Get(item)?.Name, L.T($"Project_{id}")), Toon.Peach);
        if (!done)
        {
            Audio.Play("donate");
            return;
        }

        G.Chat.Add(L.T(id == "statue" ? "Project_TownDone" : "Project_Done", L.T($"Project_{id}")), Toon.Butter);
        Audio.Play("fanfare");
    }
}
