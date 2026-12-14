using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Godot;

namespace ByteRPG;

// Story data loaded from story/*.json. Conditions are strings: "flag", "!flag", "var>=2" (also > < <= ==).
public record Choice(string Text = "", string? Goto = null, string[]? If = null, Dictionary<string, int>? Set = null, Dictionary<string, int>? Add = null, string? Ending = null);
public record DNode(string Text, Choice[]? Choices = null);
public record Entry(string Goto, string[]? If = null);
/// Pos is only a fallback; NPCs normally stand where an NpcSpot with their id is placed in levels/Town.tscn.
public record NpcDef(string Id, string Name, int[] Look, Entry[] Entry, Dictionary<string, DNode> Nodes, float[]? Pos = null);
public record EndingDef(string Id, string Title, string Text);
public record Tracker(string Text, string[]? If = null);
/// GameVars are variables the game code sets (e.g. "boss_down"), so the validator knows they exist.
public record StoryFile(NpcDef[] Npcs, EndingDef[] Endings, Tracker[] Trackers, Choice[] OnPop, string[]? GameVars = null)
{
    public static StoryFile Load(string path = "res://data/story/slice.json") =>
        JsonSerializer.Deserialize<StoryFile>(FileAccess.GetFileAsString(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

    public NpcDef Npc(string id) => Npcs.First(n => n.Id == id);

    static readonly Regex Cmp = new(@"^(\w+)\s*(>=|<=|==|>|<)\s*(-?\d+)$");

    public static bool Ok(string[]? conds, IReadOnlyDictionary<string, int> vars) => conds == null || conds.All(c =>
    {
        int Get(string k) => vars.TryGetValue(k, out var v) ? v : 0;
        if (c.StartsWith('!')) return Get(c[1..]) == 0;
        var m = Cmp.Match(c);
        if (!m.Success) return Get(c) != 0;
        var (a, b) = (Get(m.Groups[1].Value), int.Parse(m.Groups[3].Value));
        return m.Groups[2].Value switch { ">=" => a >= b, "<=" => a <= b, ">" => a > b, "<" => a < b, _ => a == b };
    });

    public static void Apply(Choice c, Dictionary<string, int> vars)
    {
        foreach (var (k, v) in c.Set ?? new()) vars[k] = v;
        foreach (var (k, v) in c.Add ?? new()) vars[k] = (vars.TryGetValue(k, out var o) ? o : 0) + v;
        if (c.Ending != null) { vars["ending"] = 1; vars["ending_" + c.Ending] = 1; }
    }

    public static string Fill(string text, IReadOnlyDictionary<string, int> vars) =>
        Regex.Replace(text, @"\{(\w+)\}", m => (vars.TryGetValue(m.Groups[1].Value, out var v) ? v : 0).ToString());

    /// Checks the story for broken links, unreachable nodes and endings, dead ends and variables nobody sets.
    public List<string> Validate()
    {
        var errors = new List<string>();
        var written = new HashSet<string>(GameVars ?? System.Array.Empty<string>()) { "ending" };
        foreach (var e in Endings) written.Add("ending_" + e.Id);
        var allChoices = Npcs.SelectMany(n => n.Nodes.Values.SelectMany(d => d.Choices ?? System.Array.Empty<Choice>())).Concat(OnPop).ToList();
        foreach (var c in allChoices) { written.UnionWith(c.Set?.Keys ?? Enumerable.Empty<string>()); written.UnionWith(c.Add?.Keys ?? Enumerable.Empty<string>()); }
        var reachedEndings = new HashSet<string>();
        void CheckVars(string where, IEnumerable<string>? conds, string text = "")
        {
            var used = (conds ?? Enumerable.Empty<string>()).Select(c => Regex.Match(c.TrimStart('!'), @"^\w+").Value)
                .Concat(Regex.Matches(text, @"\{(\w+)\}").Select(m => m.Groups[1].Value));
            foreach (var v in used.Where(v => !written.Contains(v))) errors.Add($"{where}: reads '{v}' but nothing ever sets it");
        }
        foreach (var npc in Npcs)
        {
            if (npc.Look.Length is < 4 or > Look.Size) errors.Add($"{npc.Id}: look needs 4 to {Look.Size} numbers");
            var seen = new HashSet<string>();
            var queue = new Queue<string>();
            void Link(string where, string? to)
            {
                if (to == null) return;
                if (!npc.Nodes.ContainsKey(to)) errors.Add($"{where}: goes to missing node '{to}'");
                else if (seen.Add(to)) queue.Enqueue(to);
            }
            foreach (var e in npc.Entry) { Link($"{npc.Id}/entry", e.Goto); CheckVars($"{npc.Id}/entry", e.If); }
            if (npc.Entry.Length == 0 || npc.Entry[^1].If != null) errors.Add($"{npc.Id}: last entry needs no condition, or talking can do nothing");
            while (queue.Count > 0)
            {
                var id = queue.Dequeue();
                var node = npc.Nodes[id];
                CheckVars($"{npc.Id}/{id}", null, node.Text);
                var choices = node.Choices ?? System.Array.Empty<Choice>();
                if (choices.Length > 0 && choices.All(c => c.If != null)) errors.Add($"{npc.Id}/{id}: every choice has a condition, so all can be hidden");
                foreach (var c in choices)
                {
                    Link($"{npc.Id}/{id}", c.Goto);
                    CheckVars($"{npc.Id}/{id}", c.If, c.Text);
                    if (c.Ending == null) continue;
                    if (Endings.All(e => e.Id != c.Ending)) errors.Add($"{npc.Id}/{id}: unknown ending '{c.Ending}'");
                    reachedEndings.Add(c.Ending);
                }
            }
            foreach (var orphan in npc.Nodes.Keys.Where(k => !seen.Contains(k))) errors.Add($"{npc.Id}/{orphan}: can never be reached");
        }
        foreach (var e in Endings.Where(e => !reachedEndings.Contains(e.Id))) errors.Add($"ending '{e.Id}': no choice leads to it");
        foreach (var t in Trackers) CheckVars("tracker", t.If, t.Text);
        foreach (var c in OnPop) CheckVars("onPop", c.If);
        return errors;
    }
}
