using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Story runtime. The host owns all story variables and the one active conversation;
/// everyone sees the conversation live, only the player who started it picks answers.
public partial class Story : Node
{
    public const float TalkRange = 2.6f;
    public static readonly StoryFile Data = StoryFile.Load();
    public readonly Dictionary<string, int> Vars = new();
    public readonly Dictionary<string, Node3D> Npcs = new();
    readonly DialogUi _ui = new();
    string? _npc, _node;
    long _speaker;
    int[] _visible = System.Array.Empty<int>();
    Game G => GetParent<Game>();

    public bool InDialog => _npc != null;
    public string? TalkingTo => _npc;
    public bool IAmSpeaking => _npc != null && _speaker == Multiplayer.GetUniqueId();

    public override void _Ready()
    {
        AddChild(_ui);
        _ui.Picked = i => RpcId(1, nameof(Choose), i);
        RefreshNpcs();
        _ui.SetTracker(Tracker());
        if (Multiplayer.IsServer()) G.Sky.DayStarted += _ => Set("season", G.Sky.Season); // story acts follow the seasons
    }

    /// NPCs are the NpcSpots placed in the current level; call again after the level changes.
    public void RefreshNpcs()
    {
        Npcs.Clear();
        foreach (var spot in GetTree().GetNodesInGroup("npc_spot").OfType<NpcSpot>()
                     .Where(s => s.IsInsideTree() && !s.IsQueuedForDeletion()))
            Npcs[spot.NpcId] = spot;
        if (_npc != null && !Npcs.ContainsKey(_npc)) Closed();
    }

    /// Host: set one story variable from game events (e.g. the boss going down).
    public void Set(string key, int value)
    {
        Vars[key] = value;
        PushVars();
    }

    public void SetPrompt(string text) => _ui.SetPrompt(text);
    public void RequestTalk(string npcId) => RpcId(1, nameof(Talk), npcId);

    /// Villagers who live here now: everyone from the start, plus newcomers once they have moved in.
    public static bool Here(IReadOnlyDictionary<string, int> vars, NpcDef n) =>
        n.MovesIn == null || vars.ContainsKey($"resident_{n.Id}");

    public bool Here(string npcId) => Here(Vars, Data.Npc(npcId));
    public IEnumerable<NpcDef> Residents => Data.Npcs.Where(n => Here(Vars, n));

    public string? NearestNpc(Vector3 from) =>
        Npcs.Where(n => Here(n.Key) && n.Value.Visible && n.Value.GlobalPosition.DistanceTo(from) < TalkRange)
            .OrderBy(n => n.Value.GlobalPosition.DistanceTo(from)).Select(n => n.Key).FirstOrDefault();

    long Sender()
    {
        var id = Multiplayer.GetRemoteSenderId();
        return id == 0 ? 1 : id;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Talk(string npcId)
    {
        if (!Multiplayer.IsServer() || _npc != null || !Npcs.ContainsKey(npcId)) return;
        var id = Sender();
        var p = G.Players.GetNodeOrNull<Player>(id.ToString());
        if (p == null || p.GlobalPosition.DistanceTo(Npcs[npcId].GlobalPosition) > TalkRange + 1) return;
        _speaker = id;
        ShowNode(npcId, Data.Start(npcId, Vars));
        G.Pets.Count(id, "talk");
    }

    void ShowNode(string npcId, string node)
    {
        var choices = Data.Npc(npcId).Nodes[node].Choices ?? System.Array.Empty<Choice>();
        var visible = Enumerable.Range(0, choices.Length).Where(i => StoryFile.Ok(choices[i].If, Vars)).ToArray();
        GD.Print($"dialog {npcId}/{node} speaker {_speaker}");
        Rpc(nameof(Shown), npcId, node, _speaker, visible);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Shown(string npcId, string node, long speaker, int[] visible)
    {
        (_npc, _node, _speaker, _visible) = (npcId, node, speaker, visible);
        var npc = Data.Npc(npcId);
        var d = npc.Nodes[node];
        var choices = d.Choices ?? System.Array.Empty<Choice>();
        var texts = visible.Length > 0
            ? visible.Select(i => StoryFile.Fill(L.Or($"Story_{npcId}_{node}_{i}", choices[i].Text), Vars)).ToArray()
            : new[] { L.T("Story_Bye") };
        var who = G.Roster.TryGetValue(speaker, out var r) ? r.Name : "?";
        // heart events are nodes h2, h4, ... h10, each shown once per world
        if (speaker == Multiplayer.GetUniqueId() && node.Length > 1 && node[0] == 'h' && int.TryParse(node[1..], out var hearts))
            G.Scrapbook.Once(L.Msg("Scrap_Heart", npc.Name, hearts)); // once: walking off mid-scene shows it again
        _ui.Show(npc.Name, StoryFile.Fill(L.Or($"Story_{npcId}_{node}", d.Text), Vars), texts,
            speaker == Multiplayer.GetUniqueId(), who);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Choose(int pick)
    {
        if (!Multiplayer.IsServer() || _npc == null || Sender() != _speaker) return;
        var npcId = _npc;
        var choices = Data.Npc(npcId).Nodes[_node!].Choices ?? System.Array.Empty<Choice>();
        if (_visible.Length == 0)
        {
            Rpc(nameof(Closed));
            return;
        } // only the implicit "Bye!"

        if (pick < 0 || pick >= _visible.Length) return;
        var c = choices[_visible[pick]];
        StoryFile.Apply(c, Vars);
        GD.Print($"chose {npcId}/{_node}: {c.Text}");
        PushVars();
        if (c.Ending != null) Rpc(nameof(Ending), c.Ending);
        if (c.Ending == "crowned_neighbor") G.Mail.SendAll("crowned", "mira", "slime_plush"); // the secret ending's keepsake
        if (c.Goto != null && c.Ending == null) ShowNode(npcId, c.Goto);
        else Rpc(nameof(Closed));
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Closed()
    {
        _npc = _node = null;
        _ui.Hide();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Ending(string id)
    {
        Save.MarkEndingSeen(id);
        var e = Data.Endings.First(x => x.Id == id);
        var n = System.Array.IndexOf(Data.Endings, e) + 1;
        GD.Print($"ending {id}");
        _ui.ShowEnding(L.Or($"Ending_{id}_Title", e.Title), L.Or($"Ending_{id}_Text", e.Text),
            L.T("Story_EndingN", n, Data.Endings.Length));
    }

    /// Host: a slime popped somewhere.
    public void OnPop()
    {
        foreach (var c in Data.OnPop.Where(c => StoryFile.Ok(c.If, Vars))) StoryFile.Apply(c, Vars);
        PushVars();
    }

    /// Host: a player left; drop the conversation if they were the speaker.
    public void PeerLeft(long id)
    {
        if (_npc != null && id == _speaker) Rpc(nameof(Closed));
    }

    /// Host: send all story variables to everyone (also used to catch up late joiners).
    public void PushVars() => Rpc(nameof(SetVars), Vars.Keys.ToArray(), Vars.Values.ToArray());

    /// Everyone: the story variables just arrived (windows that show them redraw).
    public event System.Action? VarsChanged;

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SetVars(string[] keys, int[] values)
    {
        if (!Multiplayer.IsServer())
        {
            Vars.Clear();
            for (var i = 0; i < keys.Length; i++) Vars[keys[i]] = values[i];
        }

        _ui.SetTracker(Tracker());
        VarsChanged?.Invoke();
    }

    /// The story goals shown in the tracker right now (bedtime hints read it too).
    public string Tracker() => string.Join("\n",
        Data.Trackers.Select((t, i) => (t, i)).Where(x => StoryFile.Ok(x.t.If, Vars))
            .Select(x => StoryFile.Fill(L.Or($"Tracker_{x.i}", x.t.Text), Vars)));

    /// Debug: walk up to an NPC, talk, and pick the given choice numbers one by one.
    public async void DebugTalk(string npcId, int[] picks)
    {
        var me = G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());
        if (me == null || !Npcs.ContainsKey(npcId)) return;
        me.GlobalPosition = Npcs[npcId].GlobalPosition + new Vector3(0, 0, 1.2f);
        await ToSignal(GetTree().CreateTimer(0.3), SceneTreeTimer.SignalName.Timeout);
        RpcId(1, nameof(Talk), npcId);
        foreach (var p in picks)
        {
            await ToSignal(GetTree().CreateTimer(0.4), SceneTreeTimer.SignalName.Timeout);
            RpcId(1, nameof(Choose), p);
        }
    }
}