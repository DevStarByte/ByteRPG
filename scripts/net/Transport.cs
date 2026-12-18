using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Steamworks;

namespace Bytebloom;

/// Moves packets between players addressed by a 64-bit id (a Steam ID). RelayPeer turns this into a
/// Godot MultiplayerPeer. No connections: packets just arrive from someone.
public interface INetTransport
{
    ulong Me { get; }
    void Send(ulong to, byte[] data, bool reliable);
    bool TryReceive(out ulong from, out byte[] data);

    /// That player is gone: drop anything kept for them.
    void Forget(ulong who);

    void Close();
}

/// Steam's relay network (ISteamNetworkingMessages): reaches friends behind any router, no port forwarding.
public sealed class SteamTransport : INetTransport
{
    readonly IntPtr[] _buf = new IntPtr[64];
    readonly Queue<(ulong From, byte[] Data)> _in = new();

    public ulong Me => Steam.Me;

    public void Send(ulong to, byte[] data, bool reliable)
    {
        var id = new SteamNetworkingIdentity();
        id.SetSteamID64(to);
        var flags = (reliable ? Constants.k_nSteamNetworkingSend_Reliable : Constants.k_nSteamNetworkingSend_Unreliable)
                    | Constants.k_nSteamNetworkingSend_AutoRestartBrokenSession;
        var pin = GCHandle.Alloc(data, GCHandleType.Pinned);
        try
        {
            SteamNetworkingMessages.SendMessageToUser(ref id, pin.AddrOfPinnedObject(), (uint)data.Length, flags, 0);
        }
        finally
        {
            pin.Free();
        }
    }

    public bool TryReceive(out ulong from, out byte[] data)
    {
        if (_in.Count == 0)
        {
            var n = SteamNetworkingMessages.ReceiveMessagesOnChannel(0, _buf, _buf.Length);
            for (var i = 0; i < n; i++)
            {
                var m = SteamNetworkingMessage_t.FromIntPtr(_buf[i]);
                var bytes = new byte[m.m_cbSize];
                Marshal.Copy(m.m_pData, bytes, 0, m.m_cbSize);
                _in.Enqueue((m.m_identityPeer.GetSteamID64(), bytes));
                SteamNetworkingMessage_t.Release(_buf[i]);
            }
        }

        if (_in.TryDequeue(out var p))
        {
            (from, data) = p;
            return true;
        }

        (from, data) = (0, Array.Empty<byte>());
        return false;
    }

    public void Forget(ulong who)
    {
        var id = new SteamNetworkingIdentity();
        id.SetSteamID64(who);
        SteamNetworkingMessages.CloseSessionWithUser(ref id);
    }

    public void Close()
    {
    }
}

/// Stand-in for Steam in tests (--fake-steam): every game is a UDP port on this machine, and that port is
/// its "Steam ID". Lets tests/steam_test.sh run RelayPeer for real without Steam.
public sealed class UdpTransport : INetTransport
{
    readonly UdpClient _udp;
    public ulong Me { get; }

    public UdpTransport(int port)
    {
        _udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
        // Windows reports "port unreachable" from an earlier send as an error on the next receive; ignore those
        if (OperatingSystem.IsWindows()) _udp.Client.IOControl(-1744830452 /* SIO_UDP_CONNRESET */, new byte[4], null);
        Me = (ulong)((IPEndPoint)_udp.Client.LocalEndPoint!).Port;
    }

    public void Send(ulong to, byte[] data, bool reliable)
    {
        try
        {
            _udp.Send(data, data.Length, new IPEndPoint(IPAddress.Loopback, (int)to));
        }
        catch (SocketException)
        {
        } // like Steam: a send to someone who left just goes nowhere
    }

    public bool TryReceive(out ulong from, out byte[] data)
    {
        while (_udp.Available > 0)
        {
            try
            {
                var ep = new IPEndPoint(IPAddress.Any, 0);
                data = _udp.Receive(ref ep);
                from = (ulong)ep.Port;
                return true;
            }
            catch (SocketException)
            {
            }
        }

        (from, data) = (0, Array.Empty<byte>());
        return false;
    }

    public void Forget(ulong who)
    {
    }

    public void Close() => _udp.Dispose();
}
