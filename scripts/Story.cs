using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ByteRPG;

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
    public bool IAmSpeaking => _npc != null && _speaker == Multiplayer.GetUniqueId();

    public override void _Ready()
    {
        AddChild(_ui);
        _ui.Picked = i => RpcId(1, nameof(Choose), i);
        foreach (var n in Data.Npcs)
        {
            var pos = new Vector3(n.Pos[0], 0, n.Pos[1]);
            var npc = new Node3D { Position = pos };
            var l = n.Look;
            npc.AddChild(new Chibi(new Look(l[0], l[1], l[2], l[3]).Valid()) { Rotation = new Vector3(0, Mathf.Atan2(pos.X, pos.Z), 0) }); // face the plaza
            npc.AddChild(new Label3D
            {
                Text = n.Name, Position = Vector3.Up * 1.75f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 28, OutlineSize = 8,
                PixelSize = 0.01f, Modulate = Toon.Butter, OutlineModulate = Toon.Ink, NoDepthTest = true,
            });
            var body = new StaticBody3D { CollisionLayer = FollowCam.WorldLayer, CollisionMask = 0 };
            body.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.4f, Height = 1.6f }, Position = Vector3.Up * 0.8f });
            npc.AddChild(body);
            G.AddChild(npc);
            Npcs[n.Id] = npc;
        }
        _ui.SetTracker(Tracker());
    }

    public override void _Process(double delta)
    {
        var me = G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());
        var near = me == null || InDialog ? null : NearestNpc(me.GlobalPosition);
        _ui.SetPrompt(near == null ? "" : $"[F] Talk to {Data.Npc(near).Name}");
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!e.IsActionPressed("interact") || Chat.Typing || InDialog) return;
        var me = G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());
        var npc = me == null ? null : NearestNpc(me.GlobalPosition);
        if (npc != null) RpcId(1, nameof(Talk), npc);
    }

    public string? NearestNpc(Vector3 from) =>
        Npcs.Where(n => n.Value.GlobalPosition.DistanceTo(from) < TalkRange).OrderBy(n => n.Value.GlobalPosition.DistanceTo(from)).Select(n => n.Key).FirstOrDefault();

    long Sender() { var id = Multiplayer.GetRemoteSenderId(); return id == 0 ? 1 : id; }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Talk(string npcId)
    {
        if (!Multiplayer.IsServer() || _npc != null || !Npcs.ContainsKey(npcId)) return;
        var id = Sender();
        var p = G.Players.GetNodeOrNull<Player>(id.ToString());
        if (p == null || p.GlobalPosition.DistanceTo(Npcs[npcId].GlobalPosition) > TalkRange + 1) return;
        var entry = Data.Npc(npcId).Entry.First(e => StoryFile.Ok(e.If, Vars));
        _speaker = id;
        ShowNode(npcId, entry.Goto);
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
        var texts = visible.Length > 0 ? visible.Select(i => StoryFile.Fill(choices[i].Text, Vars)).ToArray() : new[] { "Bye!" };
        var who = G.Roster.TryGetValue(speaker, out var r) ? r.Name : "?";
        _ui.Show(npc.Name, StoryFile.Fill(d.Text, Vars), texts, speaker == Multiplayer.GetUniqueId(), who);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Choose(int pick)
    {
        if (!Multiplayer.IsServer() || _npc == null || Sender() != _speaker) return;
        var npcId = _npc;
        var choices = Data.Npc(npcId).Nodes[_node!].Choices ?? System.Array.Empty<Choice>();
        if (_visible.Length == 0) { Rpc(nameof(Closed)); return; } // only the implicit "Bye!"
        if (pick < 0 || pick >= _visible.Length) return;
        var c = choices[_visible[pick]];
        StoryFile.Apply(c, Vars);
        GD.Print($"chose {npcId}/{_node}: {c.Text}");
        PushVars();
        if (c.Ending != null) Rpc(nameof(Ending), c.Ending);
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
        var e = Data.Endings.First(x => x.Id == id);
        var n = System.Array.IndexOf(Data.Endings, e) + 1;
        GD.Print($"ending {id}");
        _ui.ShowEnding(e.Title, e.Text, $"Ending {n} of {Data.Endings.Length}");
    }

    /// Host: a slime popped somewhere.
    public void OnPop()
    {
        foreach (var c in Data.OnPop.Where(c => StoryFile.Ok(c.If, Vars))) StoryFile.Apply(c, Vars);
        PushVars();
    }

    /// Host: a player left; drop the conversation if they were the speaker.
    public void PeerLeft(long id) { if (_npc != null && id == _speaker) Rpc(nameof(Closed)); }

    /// Host: send all story variables to everyone (also used to catch up late joiners).
    public void PushVars() => Rpc(nameof(SetVars), Vars.Keys.ToArray(), Vars.Values.ToArray());

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SetVars(string[] keys, int[] values)
    {
        if (!Multiplayer.IsServer())
        {
            Vars.Clear();
            for (var i = 0; i < keys.Length; i++) Vars[keys[i]] = values[i];
        }
        _ui.SetTracker(Tracker());
    }

    string Tracker() => string.Join("\n", Data.Trackers.Where(t => StoryFile.Ok(t.If, Vars)).Select(t => StoryFile.Fill(t.Text, Vars)));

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
