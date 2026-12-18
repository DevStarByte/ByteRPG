using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// A Godot MultiplayerPeer over an INetTransport (Steam): the host is peer 1 and every client talks only to
/// the host. Godot's SceneMultiplayer relays client-to-client RPCs through the host (server relay), and
/// tells clients about each other, so this stays a simple star.
///
/// Packets start with a kind byte. Hello (client, with its peer id) is repeated until the host answers
/// Welcome; Data carries one Godot packet; Ping keeps a quiet link alive; Bye and Full end it. Someone not
/// heard from for Timeout seconds has left (the transport has no connections to drop).
public partial class RelayPeer : MultiplayerPeerExtension
{
    const byte Hello = 0, Welcome = 1, Data = 2, Ping = 3, Bye = 4, Full = 5;
    const double PingEvery = 1, Timeout = 10, ConnectTimeout = 15;

    readonly INetTransport _net;
    readonly bool _server;
    readonly int _id, _maxClients;
    readonly ulong _host;
    readonly Dictionary<int, ulong> _addr = new();   // peer id -> transport id
    readonly Dictionary<ulong, int> _peer = new();   // transport id -> peer id
    readonly Dictionary<int, double> _heard = new(); // peer id -> when we last got anything from them
    readonly Queue<(int From, byte[] Data, TransferModeEnum Mode)> _in = new();
    ConnectionStatus _status;
    TransferModeEnum _mode = TransferModeEnum.Reliable;
    int _target, _channel;
    bool _refuse;
    double _started, _lastPing;

    RelayPeer(INetTransport net, bool server, int id, ulong host, int maxClients)
    {
        (_net, _server, _id, _host, _maxClients) = (net, server, id, host, maxClients);
        _started = Now;
        _status = server ? ConnectionStatus.Connected : ConnectionStatus.Connecting;
    }

    public RelayPeer() : this(null!, false, 0, 0, 0) { } // for Godot; never used

    public static RelayPeer Host(INetTransport net, int maxPlayers) => new(net, true, 1, net.Me, maxPlayers - 1);

    public static RelayPeer Join(INetTransport net, ulong host)
    {
        var peer = new RelayPeer(net, false, Random.Shared.Next(2, int.MaxValue), host, 0); // like ENet: a random id above 1
        peer.SendHello();
        return peer;
    }

    static double Now => Time.GetTicksMsec() / 1000.0;

    void Send(ulong to, byte kind, bool reliable, byte[]? payload = null, byte extra = 0)
    {
        var buf = new byte[(kind == Data ? 2 : 1) + (payload?.Length ?? 0)];
        buf[0] = kind;
        if (kind == Data) buf[1] = extra;
        payload?.CopyTo(buf, kind == Data ? 2 : 1);
        _net.Send(to, buf, reliable);
    }

    void SendHello() => Send(_host, Hello, true, BitConverter.GetBytes(_id));

    // ---------- receiving ----------

    public override void _Poll()
    {
        if (_status == ConnectionStatus.Disconnected) return;
        while (_net.TryReceive(out var from, out var data) && data.Length > 0) Handle(from, data);
        var now = Now;
        if (now - _lastPing >= PingEvery)
        {
            _lastPing = now;
            if (_status == ConnectionStatus.Connecting) SendHello(); // in case it got lost
            else foreach (var to in _addr.Values) Send(to, Ping, false);
        }
        if (_status == ConnectionStatus.Connecting && now - _started > ConnectTimeout) { GD.Print("relay: no answer from the host"); _status = ConnectionStatus.Disconnected; return; }
        foreach (var (peer, at) in _heard.Where(h => now - h.Value > Timeout).ToList()) { GD.Print($"relay: lost peer {peer}"); Drop(peer); }
    }

    void Handle(ulong from, byte[] data)
    {
        if (_peer.TryGetValue(from, out var known)) _heard[known] = Now;
        switch (data[0])
        {
            case Hello when _server:
                if (_peer.ContainsKey(from)) { Send(from, Welcome, true); return; } // our Welcome got lost
                if (data.Length < 5) return;
                var id = BitConverter.ToInt32(data, 1);
                if (_refuse || _addr.Count >= _maxClients || id <= 1 || _addr.ContainsKey(id)) { Send(from, Full, true); return; }
                (_addr[id], _peer[from], _heard[id]) = (from, id, Now);
                Send(from, Welcome, true);
                EmitSignal(MultiplayerPeer.SignalName.PeerConnected, id);
                break;
            case Welcome when !_server && from == _host && _status == ConnectionStatus.Connecting:
                (_addr[1], _peer[from], _heard[1]) = (from, 1, Now);
                _status = ConnectionStatus.Connected;
                EmitSignal(MultiplayerPeer.SignalName.PeerConnected, 1);
                break;
            case Full when !_server && from == _host:
                GD.Print("relay: the host's game is full");
                _status = ConnectionStatus.Disconnected;
                break;
            case Data when data.Length >= 2 && _peer.TryGetValue(from, out var sender):
                _in.Enqueue((sender, data[2..], (TransferModeEnum)data[1]));
                break;
            case Bye when _peer.TryGetValue(from, out var leaving):
                Drop(leaving);
                break;
        }
    }

    void Drop(int peer)
    {
        if (!_addr.Remove(peer, out var addr)) return;
        _peer.Remove(addr);
        _heard.Remove(peer);
        _net.Forget(addr);
        EmitSignal(MultiplayerPeer.SignalName.PeerDisconnected, peer);
        if (!_server) _status = ConnectionStatus.Disconnected; // the host is the only peer a client has
    }

    public override int _GetAvailablePacketCount() => _in.Count;
    public override byte[] _GetPacketScript() => _in.TryDequeue(out var p) ? p.Data : Array.Empty<byte>();
    public override int _GetPacketPeer() => _in.TryPeek(out var p) ? p.From : 0;
    public override TransferModeEnum _GetPacketMode() => _in.TryPeek(out var p) ? p.Mode : TransferModeEnum.Reliable;
    public override int _GetPacketChannel() => 0;

    // ---------- sending ----------

    public override Error _PutPacketScript(byte[] packet)
    {
        if (_status != ConnectionStatus.Connected) return Error.Unconfigured;
        var reliable = _mode == TransferModeEnum.Reliable;
        IEnumerable<ulong> to = !_server ? _addr.Values // only the host; Godot relays the rest
            : _target == 0 ? _addr.Values
            : _target > 0 ? (_addr.TryGetValue(_target, out var one) ? new[] { one } : Array.Empty<ulong>())
            : _addr.Where(a => a.Key != -_target).Select(a => a.Value);
        foreach (var t in to.ToList()) Send(t, Data, reliable, packet, (byte)_mode);
        return Error.Ok;
    }

    public override void _SetTargetPeer(int peer) => _target = peer;
    public override void _SetTransferMode(TransferModeEnum mode) => _mode = mode;
    public override TransferModeEnum _GetTransferMode() => _mode;
    public override void _SetTransferChannel(int channel) => _channel = channel;
    public override int _GetTransferChannel() => _channel;
    public override int _GetMaxPacketSize() => 1 << 19; // Steam's reliable message limit is 512 KB

    // ---------- state ----------

    public override int _GetUniqueId() => _id;
    public override bool _IsServer() => _server;
    public override bool _IsServerRelaySupported() => true;
    public override ConnectionStatus _GetConnectionStatus() => _status;
    public override void _SetRefuseNewConnections(bool enable) => _refuse = enable;
    public override bool _IsRefusingNewConnections() => _refuse;

    public override void _DisconnectPeer(int peer, bool force)
    {
        if (_addr.TryGetValue(peer, out var addr)) Send(addr, Bye, true);
        Drop(peer);
    }

    public override void _Close()
    {
        if (_status == ConnectionStatus.Disconnected && _addr.Count == 0) return;
        foreach (var addr in _addr.Values) Send(addr, Bye, true);
        _addr.Clear();
        _peer.Clear();
        _heard.Clear();
        _in.Clear();
        _status = ConnectionStatus.Disconnected;
        _net?.Close();
    }
}
