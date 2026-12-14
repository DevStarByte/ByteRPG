using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ByteRPG;

/// One play session. Solo uses the offline peer; Host/Join use ENet. The host (peer 1) owns the roster.
public partial class Game : Node3D
{
    public const int Port = 7777, MaxPlayers = 8, MaxName = 16;
    public readonly Dictionary<long, (string Name, Look Look)> Roster = new();
    public Node3D Players = new() { Name = "Players" };
    readonly FollowCam _cam = new();
    public readonly Chat Chat = new() { Name = "Chat" };
    public readonly Slimes Slimes = new() { Name = "Slimes" };
    public readonly Story Story = new() { Name = "Story" };
    public readonly Dictionary<long, int> Hp = new();
    readonly Hud _hud = new();
    bool _gotRoster;
    string _myName = "";
    Look _myLook;

    /// Returns an error message, or null when the session started.
    public string? Begin(string mode, string name, Look look, string ip)
    {
        _myName = name;
        _myLook = look;
        MultiplayerPeer peer = new OfflineMultiplayerPeer();
        if (mode != "solo")
        {
            var enet = new ENetMultiplayerPeer();
            var err = mode == "host" ? enet.CreateServer(Port, MaxPlayers - 1) : enet.CreateClient(ip, Port);
            if (err != Error.Ok) return mode == "host" ? $"Can't host on port {Port} ({err})" : $"Can't join {ip} ({err})";
            peer = enet;
        }
        Multiplayer.MultiplayerPeer = peer;
        AddChild(new World());
        AddChild(Players);
        AddChild(_cam);
        AddChild(Slimes);
        AddChild(Story);
        AddChild(Chat);
        AddChild(_hud);
        Multiplayer.PeerDisconnected += OnPeerLeft;
        Multiplayer.ConnectedToServer += OnConnected;
        Multiplayer.ConnectionFailed += OnFailed;
        Multiplayer.ServerDisconnected += OnHostLeft;
        if (Multiplayer.IsServer()) Register(_myName, _myLook.Pack());
        GD.Print($"session {mode} as {_myName} (peer {Multiplayer.GetUniqueId()})");
        return null;
    }

    public override void _ExitTree()
    {
        Multiplayer.PeerDisconnected -= OnPeerLeft;
        Multiplayer.ConnectedToServer -= OnConnected;
        Multiplayer.ConnectionFailed -= OnFailed;
        Multiplayer.ServerDisconnected -= OnHostLeft;
    }

    void OnConnected() => RpcId(1, nameof(Register), _myName, _myLook.Pack());
    void OnFailed() => GetParent<Main>().BackToMenu("Couldn't connect to host");
    void OnHostLeft() => GetParent<Main>().BackToMenu("The host left the game");
    void OnPeerLeft(long id)
    {
        if (!Multiplayer.IsServer() || !Roster.Remove(id)) return;
        Hp.Remove(id);
        Story.PeerLeft(id);
        PushRoster();
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Register(string name, int[] look)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1; // host calling itself directly
        name = name.StripEdges();
        if (name.Length > MaxName) name = name[..MaxName];
        if (name == "") name = "Bun";
        Roster[id] = (name, Look.Unpack(look));
        Hp[id] = Roster[id].Look.ClassDef.MaxHp;
        GD.Print($"joined: {name} (peer {id})");
        PushRoster();
    }

    // Poses go through Game, which exists on every peer before any player does, so an update that
    // overtakes the roster for a new joiner is just ignored instead of failing on a missing node.
    public void SendPose(Vector3 pos, float rot, bool walking) => Rpc(nameof(Pose), pos, rot, walking);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered)]
    void Pose(Vector3 pos, float rot, bool walking) =>
        Players.GetNodeOrNull<Player>(Multiplayer.GetRemoteSenderId().ToString())?.ApplyPose(pos, rot, walking);

    /// Host only.
    public void HurtPlayer(long id, int dmg)
    {
        if (!Hp.ContainsKey(id)) return;
        var fainted = Hp[id] - dmg <= 0;
        Hp[id] = fainted ? Roster[id].Look.ClassDef.MaxHp : Hp[id] - dmg;
        Rpc(nameof(SetHp), id, Hp[id], true);
        if (fainted) Rpc(nameof(Faint), id);
    }

    /// Host only.
    public void HealPlayer(long id, int amount)
    {
        if (!Hp.ContainsKey(id)) return;
        var max = Roster[id].Look.ClassDef.MaxHp;
        if (Hp[id] >= max) return;
        Hp[id] = Mathf.Min(max, Hp[id] + amount);
        Rpc(nameof(SetHp), id, Hp[id], false);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SetHp(long id, int hp, bool hurt)
    {
        var old = Hp.TryGetValue(id, out var o) ? o : hp;
        Hp[id] = hp;
        var p = Players.GetNodeOrNull<Player>(id.ToString());
        if (p != null && hurt) { p.Chibi.Bump(); Fx.Number(this, p.GlobalPosition + Vector3.Up * 1.6f, $"-{old - hp}", new Color("#ff6f9f")); }
        if (p != null && hp > old) Fx.Number(this, p.GlobalPosition + Vector3.Up * 1.6f, $"+{hp - old}", Toon.Mint);
        _hud.Refresh(this);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Faint(long id)
    {
        var p = Players.GetNodeOrNull<Player>(id.ToString());
        if (p == null) return;
        Chat.Add($"{p.PlayerName} fainted! Back to the fountain~", Toon.Peach);
        Fx.Stars(this, p.GlobalPosition + Vector3.Up, Toon.Pink);
        if (p.Cam != null) p.GlobalPosition = World.Spawn;
        GD.Print($"fainted: {p.PlayerName}");
    }

    void PushRoster()
    {
        var ids = Roster.Keys.ToArray();
        foreach (var id in ids) Rpc(nameof(SetHp), id, Hp[id], false);
        Story.PushVars();
        Rpc(nameof(SetRoster), ids, ids.Select(i => Roster[i].Name).ToArray(), ids.SelectMany(i => Roster[i].Look.Pack()).ToArray());
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SetRoster(long[] ids, string[] names, int[] looks)
    {
        var before = Players.GetChildren().Cast<Player>().ToDictionary(p => p.PeerId, p => p.PlayerName);
        if (!Multiplayer.IsServer())
        {
            Roster.Clear();
            for (var i = 0; i < ids.Length; i++) Roster[ids[i]] = (names[i], Look.Unpack(looks[(i * 4)..(i * 4 + 4)]));
        }
        foreach (var p in Players.GetChildren().Cast<Player>().Where(p => !Roster.ContainsKey(p.PeerId)))
            p.QueueFree();
        for (var i = 0; i < ids.Length; i++)
        {
            if (Players.HasNode(ids[i].ToString())) continue;
            var me = ids[i] == Multiplayer.GetUniqueId();
            var p = new Player
            {
                Name = ids[i].ToString(), PeerId = ids[i], PlayerName = names[i], Look = Roster[ids[i]].Look,
                Position = World.Spawn + new Vector3((i % 4 - 1.5f) * 1.2f, 0, i / 4 * 1.2f),
                Cam = me ? _cam : null,
            };
            p.SetMultiplayerAuthority((int)ids[i]);
            Players.AddChild(p);
            if (me) { _cam.Target = p; _cam.GlobalPosition = p.GlobalPosition; }
        }
        if (_gotRoster)
        {
            foreach (var (id, name) in before.Where(b => !Roster.ContainsKey(b.Key))) Chat.Add($"{name} left", Toon.Ink.Lightened(0.6f));
            foreach (var id in ids.Where(i => !before.ContainsKey(i))) Chat.Add($"{Roster[id].Name} joined!", Toon.Butter);
        }
        _gotRoster = true;
        _hud.Refresh(this);
        GD.Print($"roster: {string.Join(", ", names)}");
    }
}
