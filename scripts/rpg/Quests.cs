using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Villager quests, shared by the whole party like the story. A quest opens once you're friends enough with its
/// villager (a letter tells everyone), then its steps go one by one:
///   ("bring", item, n)  give n of item to the villager (click it in the bag next to them)
///   ("do", stat, n)     do something n times from now on (a stat the host counts: fish, slime, harvest, ...)
///   ("floor", "", n)    reach floor n of the mine
/// When the last step is done, everyone here gets the reward. Press J for the quest log.
/// Story vars: q_<id> = 0 not open yet, 1.. = on step (value - 1), 99 = done; qp_<id> = progress in the step.
public partial class Quests : Node
{
    public const int Done = 99;

    public record Step(string Kind, string Arg, int N);

    public record QuestDef(string Id, string Npc, int Hearts, Step[] Steps, Dictionary<string, int> Reward);

    public static readonly QuestDef[] All =
    {
        new("bloom", "mira", 0, new Step[] { new("do", "bug", 3), new("bring", "flower", 5) }, new() { ["coin"] = 300, ["flower_pot"] = 1 }),
        new("fishy", "pip", 0, new Step[] { new("do", "fish", 5), new("bring", "golden_fish", 1) }, new() { ["coin"] = 300, ["rod_copper"] = 1 }),
        new("ore", "barnaby", 2, new Step[] { new("floor", "", 5), new("bring", "copper_ore", 10) }, new() { ["coin"] = 400, ["pick_copper"] = 1 }),
        new("crystals", "willow", 2, new Step[] { new("do", "slime", 15), new("bring", "crystal", 3), new("floor", "", 10) }, new() { ["coin"] = 600, ["gold_ore"] = 3 }),
        new("farmer", "mira", 5, new Step[] { new("do", "harvest", 10), new("do", "pet_animal", 5) }, new() { ["coin"] = 500, ["omelet"] = 3 }),
        new("fossils", "willow", 5, new Step[] { new("do", "dig", 5), new("bring", "fossil_shell", 1) }, new() { ["coin"] = 500, ["music_box"] = 1 }),
        new("smith", "barnaby", 5, new Step[] { new("bring", "iron_ore", 5), new("bring", "wool", 2) }, new() { ["coin"] = 700, ["iron_vest"] = 1 }),
        new("stargazer", "pip", 5, new Step[] { new("do", "bug", 5), new("bring", "star_fragment", 1) }, new() { ["coin"] = 600, ["globe"] = 1 }),
    };

    Game G => GetParent<Game>();
    Dictionary<string, int> Vars => G.Story.Vars;

    public override void _Ready()
    {
        if (!Multiplayer.IsServer()) return;
        G.Sky.DayStarted += _ => Check();
        CallDeferred(MethodName.Check); // quests that need no friendship open right away (after the host has joined)
    }

    int State(QuestDef q) => Vars.GetValueOrDefault("q_" + q.Id);
    int Progress(QuestDef q) => Vars.GetValueOrDefault("qp_" + q.Id);
    Step? Current(QuestDef q) => State(q) is > 0 and var s && s - 1 < q.Steps.Length ? q.Steps[s - 1] : null;

    // ---------- progress (host) ----------

    /// Host: open the quests whose villager likes the party enough (after gifts, requests, each morning).
    public void Check()
    {
        var changed = false;
        foreach (var q in All.Where(q => State(q) == 0 && Villagers.Hearts(Vars, q.Npc) >= q.Hearts))
        {
            Vars["q_" + q.Id] = 1;
            Vars["qp_" + q.Id] = 0;
            G.Mail.SendAll("quest", q.Npc);
            Rpc(nameof(Note), L.Msg("Quest_New", Story.Data.Npc(q.Npc).Name, L.Ref("Quest_" + q.Id)));
            changed = true;
            GD.Print($"quest open: {q.Id}");
        }

        foreach (var q in All) changed |= SkipFloors(q);
        if (changed) G.Story.PushVars();
    }

    /// Host: a stat went up (see Pets.Count).
    public void OnStat(string stat, int n)
    {
        var changed = false;
        foreach (var q in All.Where(q => Current(q) is { Kind: "do" } s && s.Arg == stat))
        {
            Vars["qp_" + q.Id] = Progress(q) + n;
            if (Progress(q) >= Current(q)!.N) Advance(q);
            changed = true;
        }

        if (changed) G.Story.PushVars();
    }

    /// Host: the party reached a new deepest floor of the mine.
    public void OnFloor()
    {
        if (All.Aggregate(false, (c, q) => SkipFloors(q) | c)) G.Story.PushVars();
    }

    bool SkipFloors(QuestDef q)
    {
        if (Current(q) is not { Kind: "floor" } s || Vars.GetValueOrDefault("mine_deepest") < s.N) return false;
        Advance(q);
        return true;
    }

    /// Host: called when a player gives an item to a villager; true if a quest wanted it.
    public bool TryHandIn(long id, string npcId, string item)
    {
        var q = All.FirstOrDefault(q => q.Npc == npcId && Current(q) is { Kind: "bring" } s && s.Arg == Crop.Plain(item));
        if (q == null) return false;
        G.Loot.AddItem(id, item, -1);
        Vars["qp_" + q.Id] = Progress(q) + 1;
        var step = Current(q)!;
        RpcId(id, nameof(Note), L.Msg("Quest_HandedIn", L.ItemRef(item), Progress(q), step.N));
        if (Progress(q) >= step.N) Advance(q);
        G.Story.PushVars();
        return true;
    }

    void Advance(QuestDef q)
    {
        var next = State(q) + 1;
        Vars["qp_" + q.Id] = 0;
        if (next - 1 < q.Steps.Length)
        {
            Vars["q_" + q.Id] = next;
            Rpc(nameof(Note), L.Msg("Quest_Step", L.Ref("Quest_" + q.Id)));
            SkipFloors(q);
            return;
        }

        Vars["q_" + q.Id] = Done;
        foreach (var id in G.Roster.Keys.ToList())
        foreach (var (item, n) in q.Reward)
            G.Loot.AddItem(id, item, n);
        Rpc(nameof(Finished), q.Id);
        GD.Print($"quest done: {q.Id}");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Finished(string id)
    {
        var q = All.First(x => x.Id == id);
        var reward = string.Join(", ", q.Reward.Select(r => r.Key == "coin" ? L.T("Coins_N", r.Value) : $"{ItemDef.Get(r.Key)?.Name} x{r.Value}"));
        G.Chat.Add(L.T("Quest_Done", L.T("Quest_" + id), Story.Data.Npc(q.Npc).Name, reward), Toon.Butter);
        Audio.Play("fanfare");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Note(string text) => G.Chat.Add(text, Toon.Mint.Darkened(0.25f));

    // ---------- the quest log ----------

    public override void _UnhandledInput(InputEvent e)
    {
        if (!e.IsActionPressed("quests") || Chat.Typing) return;
        if (G.List.IsOpen && G.List.Id == "quests") G.List.Close();
        else G.List.Open("quests", L.T("Quest_Log"), Toon.Mint, Rows);
        GetViewport().SetInputAsHandled();
    }

    string StepText(QuestDef q, Step s) => s.Kind switch
    {
        "bring" => L.T("Quest_Bring", s.N, ItemDef.Get(s.Arg)?.Name, Story.Data.Npc(q.Npc).Name),
        "floor" => L.T("Quest_Floor", s.N),
        _ => L.T("Quest_Do_" + s.Arg, s.N),
    };

    List<ListUi.Row> Rows()
    {
        var rows = new List<ListUi.Row> { new(L.T("Scrap_Row", G.Scrapbook.Count), L.T("Scrap_Title"), G.Scrapbook.Open),
            new(L.T("Map_Row"), L.T("Map_Title"), G.Map.Toggle) };
        foreach (var q in All.Where(q => State(q) is > 0 and < Done))
        {
            var s = Current(q)!;
            var progress = s.Kind == "floor" ? Mathf.Min(Vars.GetValueOrDefault("mine_deepest"), s.N) : Progress(q);
            rows.Add(new($"{L.T("Quest_" + q.Id)} ({Story.Data.Npc(q.Npc).Name}, {State(q)}/{q.Steps.Length})", Color: Toon.Mint.Darkened(0.45f)));
            rows.Add(new($"   {StepText(q, s)} ({progress}/{s.N})"));
        }

        foreach (var q in All.Where(q => State(q) == Done))
            rows.Add(new($"✓ {L.T("Quest_" + q.Id)}", Color: Toon.Ink.Lightened(0.45f)));
        var locked = All.Count(q => State(q) == 0);
        if (locked > 0) rows.Add(new(L.T("Quest_Locked", locked), Color: Toon.Ink.Lightened(0.35f)));

        // the stamp book: earned ones first, then the closest to done
        var stats = G.Pets.MyStats;
        var married = G.Roster.TryGetValue(Multiplayer.GetUniqueId(), out var me) && G.Marriage.SpouseOf(me.Name) != null;
        rows.Add(new(L.T("Stamp_Title", Stamps.All.Count(s => Stamps.Has(stats, s)), Stamps.All.Length), Color: Toon.Butter.Darkened(0.45f)));
        foreach (var s in Stamps.All.OrderBy(s => !Stamps.Has(stats, s)).ThenByDescending(s => (float)Stamps.Progress(s, stats, married) / s.Need))
            rows.Add(Stamps.Has(stats, s)
                ? new($"✓ {L.T("Stamp_" + s.Id)}", Color: Toon.Ink.Lightened(0.45f))
                : new($"   {L.T("Stamp_" + s.Id)}: {L.T("Stamp_" + s.Id + "_Do", s.Need)} ({Mathf.Min(Stamps.Progress(s, stats, married), s.Need)}/{s.Need})"));
        return rows;
    }
}
