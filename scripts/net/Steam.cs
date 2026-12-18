using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Godot;
using Steamworks;

namespace Bytebloom;

/// Steam: a friends-only lobby so friends join from the Steam friends list, and Steam's relay network for the
/// game traffic (SteamTransport, no port forwarding). Optional: when Steam isn't running, or the steam_api
/// library is missing (tools/get_steam_api.sh), Ready stays false and hosting and joining use IP as before.
public static class Steam
{
    /// Valve's public test app "Spacewar" until Bytebloom has its own App ID: friends see "Spacewar" in Steam,
    /// and "Join Game" only works while Bytebloom is already running (Steam would start Spacewar otherwise).
    public const uint AppId = 480;

    const string GameKey = "bytebloom"; // lobby data that marks our lobbies (480 is shared by many test games)

    public static bool Ready { get; private set; }
    public static CSteamID Lobby { get; private set; } = CSteamID.Nil;
    public static bool InLobby => Lobby != CSteamID.Nil;
    public static ulong Me => Ready ? SteamUser.GetSteamID().m_SteamID : 0;

    /// A friend's lobby to join: "Join Game" in the friends list or an accepted invite.
    public static event Action<ulong>? JoinRequested;

    static Callback<GameLobbyJoinRequested_t>? _lobbyJoin;
    static Callback<GameRichPresenceJoinRequested_t>? _presenceJoin;
    static Callback<SteamNetworkingMessagesSessionRequest_t>? _session;
    static CallResult<LobbyCreated_t>? _created;
    static CallResult<LobbyEnter_t>? _entered;
    static bool _resolver;

    public static void Init()
    {
        if (Ready || DisplayServer.GetName() == "headless") return; // tests and bots never use Steam
        try
        {
            if (!_resolver)
            {
                NativeLibrary.SetDllImportResolver(typeof(SteamAPI).Assembly, Resolve);
                _resolver = true;
            }

            // native setenv (OS.SetEnvironment), not System.Environment: .NET on Linux keeps a managed copy that
            // steam_api never reads. Started as a non-Steam shortcut, Steam sets these to the shortcut's id, and
            // the overlay then only offers "Invite to watch" instead of "Invite to game". SteamOverlayGameId stays
            // the shortcut's: the overlay is attached to the launched game, and changing it hides the overlay.
            foreach (var key in new[] { "SteamAppId", "SteamGameId" })
                OS.SetEnvironment(key, AppId.ToString());
            var result = SteamAPI.InitEx(out var why);
            Ready = result == ESteamAPIInitResult.k_ESteamAPIInitResult_OK;
            GD.Print(Ready ? $"steam: ready as {SteamFriends.GetPersonaName()}" : $"steam: not available ({why})");
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            GD.Print("steam: not available (no steam_api library, see tools/get_steam_api.sh)");
        }

        if (!Ready) return;
        _lobbyJoin = Callback<GameLobbyJoinRequested_t>.Create(r => JoinRequested?.Invoke(r.m_steamIDLobby.m_SteamID));
        _presenceJoin = Callback<GameRichPresenceJoinRequested_t>.Create(r =>
        {
            if (LobbyIn(r.m_rgchConnect) is { } l) JoinRequested?.Invoke(l);
        });
        // anyone who can message us found us through the lobby; RelayPeer decides who gets in
        _session = Callback<SteamNetworkingMessagesSessionRequest_t>.Create(r =>
        {
            var who = r.m_identityRemote;
            SteamNetworkingMessages.AcceptSessionWithUser(ref who);
        });
        _created = CallResult<LobbyCreated_t>.Create();
        _entered = CallResult<LobbyEnter_t>.Create();
    }

    /// Every frame: Steam delivers callbacks (join requests, lobby results) from here.
    public static void Tick()
    {
        if (Ready) SteamAPI.RunCallbacks();
    }

    public static void Shutdown()
    {
        if (!Ready) return;
        LeaveLobby();
        SteamAPI.Shutdown();
        Ready = false;
    }

    /// A lobby given at launch (+connect_lobby id): what Steam passes when a friend starts the game to join.
    public static ulong? LaunchLobby() => LobbyIn(string.Join(' ', OS.GetCmdlineArgs()));

    static ulong? LobbyIn(string connect)
    {
        var parts = connect.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var i = Array.IndexOf(parts, "+connect_lobby");
        return i >= 0 && i + 1 < parts.Length && ulong.TryParse(parts[i + 1], out var lobby) ? lobby : null;
    }

    /// Host: open a friends-only lobby for this game. ready runs once friends can join.
    public static void HostLobby(Action ready)
    {
        if (!Ready) return;
        _created!.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, Game.MaxPlayers),
            (r, ioFailure) =>
            {
                if (ioFailure || r.m_eResult != EResult.k_EResultOK)
                {
                    GD.Print($"steam: couldn't open a lobby ({r.m_eResult})");
                    return;
                }

                Lobby = new CSteamID(r.m_ulSteamIDLobby);
                SteamMatchmaking.SetLobbyData(Lobby, GameKey, "1");
                SteamMatchmaking.SetLobbyData(Lobby, "host", Me.ToString());
                SteamFriends.SetRichPresence("connect", $"+connect_lobby {Lobby.m_SteamID}");
                GD.Print($"steam: lobby {Lobby.m_SteamID}");
                ready();
            });
    }

    /// Client: enter a friend's lobby. joined gets the host's Steam ID; failed gets a text key.
    public static void JoinLobby(ulong lobby, Action<ulong> joined, Action<string> failed)
    {
        if (!Ready)
        {
            failed("Steam_NotRunning");
            return;
        }

        _entered!.Set(SteamMatchmaking.JoinLobby(new CSteamID(lobby)), (r, ioFailure) =>
        {
            var id = new CSteamID(r.m_ulSteamIDLobby);
            if (ioFailure || r.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            {
                failed("Steam_JoinFailed");
                return;
            }

            if (SteamMatchmaking.GetLobbyData(id, GameKey) != "1" ||
                !ulong.TryParse(SteamMatchmaking.GetLobbyData(id, "host"), out var host))
            {
                SteamMatchmaking.LeaveLobby(id);
                failed("Steam_NotBytebloom");
                return;
            }

            Lobby = id;
            SteamFriends.SetRichPresence("connect", $"+connect_lobby {id.m_SteamID}"); // their friends can follow
            joined(host);
        });
    }

    /// The Steam overlay's invite dialog for my lobby.
    public static void Invite()
    {
        if (Ready && InLobby) SteamFriends.ActivateGameOverlayInviteDialog(Lobby);
    }

    public static void LeaveLobby()
    {
        if (!Ready || !InLobby) return;
        SteamMatchmaking.LeaveLobby(Lobby);
        SteamFriends.ClearRichPresence();
        Lobby = CSteamID.Nil;
    }

    /// Finds steam_api64.dll / libsteam_api.so next to the game's assemblies (copied there from steam/ by
    /// Bytebloom.csproj) or in the project's steam/ folder.
    static IntPtr Resolve(string name, Assembly asm, DllImportSearchPath? path)
    {
        if (!name.Contains("steam_api")) return IntPtr.Zero;
        var file = OperatingSystem.IsWindows() ? "steam_api64.dll" :
            OperatingSystem.IsMacOS() ? "libsteam_api.dylib" : "libsteam_api.so";
        foreach (var dir in new[]
                 {
                     Path.GetDirectoryName(typeof(Steam).Assembly.Location),
                     ProjectSettings.GlobalizePath("res://steam"), Path.GetDirectoryName(OS.GetExecutablePath())
                 })
            if (!string.IsNullOrEmpty(dir) && NativeLibrary.TryLoad(Path.Combine(dir, file), out var handle))
                return handle;
        return IntPtr.Zero; // the default search, then DllNotFoundException
    }
}
