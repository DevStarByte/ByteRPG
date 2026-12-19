using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// One play session. Solo uses the offline peer; Host/Join use ENet. The host (peer 1) owns the roster.
public partial class Game : Node3D
{
    public const int MaxPlayers = 8, MaxName = 16;
    public static int Port = 7777; // --port N: tests pick a random one so parallel runs do not collide

    /// Tests: "steam-host"/"steam-join" use UDP on this machine instead of Steam (--fake-steam port).
    public static int? FakeSteamPort;

    public readonly Dictionary<long, (string Name, Look Look)> Roster = new();
    public Node3D Players = new() { Name = "Players" };
    readonly FollowCam _cam = new();
    public readonly Chat Chat = new() { Name = "Chat" };
    public readonly Slimes Slimes = new() { Name = "Slimes" };
    public readonly Story Story = new() { Name = "Story" };
    public readonly Loot Loot = new() { Name = "Loot" };
    public readonly Sky Sky = new() { Name = "Sky" };
    public readonly Fishing Fishing = new() { Name = "Fishing" };
    public CraftUi Craft = null!;
    public InventoryUi Bag = null!;
    public readonly Trade Trade = new() { Name = "Trade" };
    public readonly Home Home = new() { Name = "Home" };
    public readonly Duel Duel = new() { Name = "Duel" };
    public readonly Houses Houses = new() { Name = "Houses" };
    public HouseUi HouseUi = null!;
    public readonly Decorator Decorator = new() { Name = "Decorator" };
    public readonly Gathering Gathering = new() { Name = "Gathering" };
    public readonly Marriage Marriage = new() { Name = "Marriage" };
    public readonly Wedding Wedding = new() { Name = "Wedding" };
    public readonly Arena Arena = new() { Name = "Arena" };
    public readonly Farm Farm = new() { Name = "Farm" };
    public readonly Shop Shop = new() { Name = "Shop" };
    public readonly Villagers Villagers = new() { Name = "Villagers" };
    public readonly Pets Pets = new() { Name = "Pets" };
    public readonly Finds Finds = new() { Name = "Finds" };
    public readonly Animals Animals = new() { Name = "Animals" };
    public readonly Requests Requests = new() { Name = "Requests" };
    public readonly Festivals Festivals = new() { Name = "Festivals" };
    public readonly Mail Mail = new() { Name = "Mail" };
    public readonly Events Events = new() { Name = "Events" };
    public readonly Quests Quests = new() { Name = "Quests" };
    public readonly Mine Mine = new() { Name = "Mine" };
    public readonly Projects Projects = new() { Name = "Projects" };
    public readonly Makers Makers = new() { Name = "Makers" };
    public readonly Band Band = new() { Name = "Band" };
    public readonly Hangout Hangout = new() { Name = "Hangout" };
    public readonly Visits Visits = new() { Name = "Visits" };
    public ListUi List = null!;
    public Scrapbook Scrapbook = null!;
    public PhotoMode Photo = null!;
    public WorldMap Map = null!;
    public StoreUi Store = null!;
    public MuseumUi MuseumUi = null!;
    public readonly World World = new();
    public FollowCam Cam => _cam;
    public readonly Dictionary<long, int> Hp = new();
    public readonly Dictionary<long, (int Lv, int Xp)> Levels = new();
    public const float XpShareRange = 15;

    public static int XpToNext(int lv) => 30 + lv * 20;
    public int Lv(long id) => Levels.TryGetValue(id, out var l) ? l.Lv : 1;

    /// Each level adds 10% HP and 8% damage on top of the class base.
    public int MaxHp(long id) =>
        Mathf.RoundToInt(Roster[id].Look.ClassDef.MaxHp * (1 + 0.1f * (Lv(id) - 1))) + Loot.BonusHp(id)
        + Skills.BonusHp(Pets.StatsOf(id));

    public float DamageMult(long id) =>
        (1 + 0.08f * (Lv(id) - 1)) * Loot.DamageMult(id) * (1 + 0.02f * Pets.Skill(id, Skills.Combat))
        * Skills.DamageMult(Pets.StatsOf(id));
    public void RefreshHud() => _hud.Refresh(this);

    /// The guide's goal under the coins (null hides it).
    public void Goal(string? text) => _hud.Goal(text);
    public void Fade(double secs, string caption = "") => _hud.Fade(secs, caption);

    /// Host: after gear changes, keep HP within the new max.
    public void ClampHp(long id)
    {
        if (!Hp.ContainsKey(id)) return;
        Hp[id] = Mathf.Min(Hp[id], MaxHp(id));
        Rpc(nameof(SetHp), id, Hp[id], 0);
    }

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
        if (mode is "steam-host" or "steam-join")
        {
            // ip is the host's Steam ID when joining
            INetTransport net;
            try
            {
                net = FakeSteamPort is { } port 
                    ? new UdpTransport(mode == "steam-host" ? port : 0)
                    : Steam.Ready 
                    ? new SteamTransport()
                    : throw new System.InvalidOperationException(L.T("Steam_NotRunning"));
            }
            catch (System.Exception e) when
                (e is System.Net.Sockets.SocketException or System.InvalidOperationException)
            {
                return L.T("Steam_Failed", e.Message);
            }

            if (mode == "steam-join" && !ulong.TryParse(ip, out _))
                return L.T("Steam_Failed", ip);
            peer = mode == "steam-host" ? RelayPeer.Host(net, MaxPlayers) : RelayPeer.Join(net, ulong.Parse(ip));
            if (mode == "steam-host" && net is SteamTransport)
                Steam.HostLobby(() => Chat.Add(L.T("Steam_LobbyReady"), Toon.Butter));
        }
        else if (mode != "solo")
        {
            var enet = new ENetMultiplayerPeer();
            var err = mode == "host" ? enet.CreateServer(Port, MaxPlayers - 1) : enet.CreateClient(ip, Port);
            if (err != Error.Ok)
                return mode == "host" ? L.T("Game_CantHost", Port, err) : L.T("Game_CantJoin", ip, err);
            peer = enet;
        }

        Multiplayer.MultiplayerPeer = peer;
        // remembered for saving, which must still work after the connection is gone (host left)
        (_me, _isHost) = (Multiplayer.GetUniqueId(), Multiplayer.IsServer());
        AddChild(World);
        AddChild(Players);
        AddChild(_cam);
        AddChild(Slimes);
        AddChild(Story);
        AddChild(Loot);
        AddChild(Sky);
        AddChild(Fishing);
        AddChild(new Interact());
        AddChild(Craft = new CraftUi { Loot = Loot });
        AddChild(Trade);
        AddChild(Home);
        AddChild(Duel);
        AddChild(Houses);
        AddChild(HouseUi = new HouseUi { Houses = Houses });
        AddChild(Decorator);
        AddChild(Gathering);
        AddChild(Marriage);
        AddChild(Wedding);
        AddChild(Arena);
        AddChild(Farm);
        AddChild(Shop);
        AddChild(Villagers);
        AddChild(Pets);
        AddChild(Finds);
        AddChild(Animals);
        AddChild(Requests);
        AddChild(Festivals);
        AddChild(Mail);
        AddChild(Events);
        AddChild(Quests);
        AddChild(Mine);
        AddChild(Projects);
        AddChild(Makers);
        AddChild(Band);
        AddChild(Hangout);
        AddChild(Visits);
        AddChild(List = new ListUi { G = this });
        AddChild(Store = new StoreUi { G = this });
        AddChild(MuseumUi = new MuseumUi { G = this });
        AddChild(Bag = new InventoryUi { Loot = Loot });
        AddChild(Chat);
        AddChild(_hud);
        AddChild(new Guide { G = this });
        AddChild(Scrapbook = new Scrapbook { G = this });
        AddChild(Photo = new PhotoMode { G = this });
        AddChild(new Seasonal { G = this, Name = "Seasonal" });
        AddChild(Map = new WorldMap { G = this });
        Loot.Changed += RefreshHud; // coins in the corner
        Multiplayer.PeerDisconnected += OnPeerLeft;
        Multiplayer.ConnectedToServer += OnConnected;
        Multiplayer.ConnectionFailed += OnFailed;
        Multiplayer.ServerDisconnected += OnHostLeft;
        if (Multiplayer.IsServer())
        {
            LoadWorld();
            Register(_myName, _myLook.Pack(), MyProgress(), Steam.Me.ToString());
        }

        var autosave = new Timer { WaitTime = 30, Autostart = true };
        autosave.Timeout += SaveNow;
        AddChild(autosave);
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

    void OnConnected() => RpcId(1, nameof(Register), _myName, _myLook.Pack(), MyProgress(), Steam.Me.ToString());

    /// My saved level, bag and gear, sent to the host when joining (empty for a new character).
    static string MyProgress() => System.Text.Json.JsonSerializer.Serialize(Save.LoadCharacter());

    // host: friends' characters kept in this world (like Stardew's farmhands), and which key each peer has
    readonly Dictionary<string, CharacterSave> _farmhands = new();
    readonly Dictionary<long, string> _farmhandKey = new();

    /// A player's character as it is now; stats and pets come from Pets (the host's copy or my own).
    CharacterSave? Snapshot(long id, Dictionary<string, int> stats, int[] pets) =>
        Roster.TryGetValue(id, out var r) && Levels.TryGetValue(id, out var lv)
            ? new CharacterSave(r.Name, r.Look.Pack(), lv.Lv, lv.Xp,
                new Dictionary<string, int>(Loot.Bags.GetValueOrDefault(id) ?? new()),
                new Dictionary<string, string>(Loot.Gear.GetValueOrDefault(id) ?? new()), stats, pets)
            : null;

    public bool HasFarmhands => _isHost && _farmhands.Count > 0;
    string? _removing; // farmhand key whose Remove was pressed once

    /// Host: the friends' characters this world keeps; one who isn't playing right now can be removed (asks twice).
    public void ShowFarmhands() => List.Open("farmhands", L.T("Farmhands_Title"), Toon.Mint, () =>
    {
        var online = _farmhandKey.Values.ToHashSet();
        return _farmhands.OrderBy(f => f.Value.Name).Select(f => online.Contains(f.Key)
            ? new ListUi.Row(L.T("Farmhands_Row", f.Value.Name, f.Value.Level) + " · " + L.T("Farmhands_Online"))
            : new ListUi.Row(L.T("Farmhands_Row", f.Value.Name, f.Value.Level),
                L.T(_removing == f.Key ? "Menu_SaveDeleteSure" : "Farmhands_Remove"), () =>
                {
                    if (_removing != f.Key) _removing = f.Key;
                    else RemoveFarmhand(f.Key);
                    List.Refresh();
                })).DefaultIfEmpty(new ListUi.Row(L.T("Farmhands_None"))).ToList();
    });

    /// Host: forget an offline friend's character; next time they join they bring their own again.
    public void RemoveFarmhand(string key)
    {
        if (_farmhandKey.ContainsValue(key) || !_farmhands.Remove(key, out var c)) return;
        _removing = null;
        GD.Print($"farmhand removed: {c.Name} ({key})");
        SaveNow();
    }

    /// Host: copy a friend's character into the world's farmhands (before they leave, and on every save).
    void KeepFarmhand(long id)
    {
        if (_farmhandKey.TryGetValue(id, out var key) && Pets.Progress(id) is { } p && Snapshot(id, p.Stats, p.Pets) is { } c)
            _farmhands[key] = c;
    }

    /// The host saves their own character and the world, friends' characters included; a friend's game saves
    /// nothing, since their character lives in the host's world. Runs every 30s, on leave and on quit.
    long _me;

    bool _isHost;

    public void SaveNow()
    {
        if (!_isHost) return;
        if (Snapshot(_me, new Dictionary<string, int>(Pets.MyStats), Pets.MyPets.OrderBy(p => p).ToArray()) is { } mine)
            Save.SaveCharacter(mine);
        foreach (var id in _farmhandKey.Keys) KeepFarmhand(id);
        Save.SaveWorld(new WorldSave(new Dictionary<string, int>(Story.Vars), Home.Export(), World.Current,
                Houses.Styles.Select(h => new HouseSave(h.Key, h.Value.Owner, h.Value.Wall, h.Value.Roof, h.Value.Door, h.Value.Round, h.Value.Wallpaper, h.Value.Floor, h.Value.Tier)).ToList(),
                new Dictionary<string, string>(Marriage.Spouses), new Dictionary<string, string>(Marriage.Sweethearts),
                Sky.DayCount, Sky.Time, Farm.Export(), Shop.Export(),
                new Dictionary<string, string>(Villagers.Museum), Mail.Export(),
                new Dictionary<string, CharacterSave>(_farmhands)));
    }

    /// Host: restore story, furniture and the host's level from the world save.
    void LoadWorld()
    {
        if (Save.LoadWorld() is not { } w) return;
        foreach (var (k, v) in w.Vars ?? new()) Story.Vars[k] = v;
        Story.Vars["season"] = Calendar.Season(w.Day);
        Story.Vars["museum_count"] = w.Museum?.Count ?? 0; // saves from before the var
        Story.PushVars();
        Home.Import(w.Furniture ?? new());
        Marriage.Import(w.Spouses ?? new(), w.Sweethearts ?? new());
        Sky.Restore(w.Day, w.Time);
        Farm.Import(w.Crops ?? new());
        Shop.Import(w.Crate ?? new());
        Villagers.Import(w.Museum ?? new());
        Mail.Import(w.Mail ?? new());
        foreach (var (k, c) in w.Farmhands ?? new()) _farmhands[k] = c;
        Houses.Import((w.Houses ?? new()).Where(h => h.Plot is >= 0 and < 8 && h.Owner != "")
            .Select(h => (
                h.Plot, new HouseStyle(
                    h.Owner,
                    Mathf.Clamp(h.Wall, 0, 7),
                    Mathf.Clamp(h.Roof, 0, 7),
                    Mathf.Clamp(h.Door, 0, 7), h.Round,
                    ItemDef.Get(h.Wallpaper ?? "")?.Slot == "wallpaper" ? h.Wallpaper! : "",
                    ItemDef.Get(h.Floor ?? "")?.Slot == "floor" ? h.Floor! : "",
                    Mathf.Clamp(h.Tier, 0, Houses.Expansions.Length)
                )
            ))
        );
        if (!string.IsNullOrEmpty(w.Level) && w.Level != World.Current && w.Level.StartsWith("res://scenes/levels/") && ResourceLoader.Exists(w.Level))
            Move(1, w.Level, Mine.Checkpoint);
        else
        {
            Home.SyncAll();
            Houses.SyncAll();
            Farm.Push();
        }

        Marriage.SyncAll();
        Villagers.Push();
        GD.Print($"world loaded: {w.Vars?.Count ?? 0} story vars, {w.Furniture?.Count ?? 0} furniture");
    }

    void OnFailed() => GetParent<Main>().BackToMenu(L.T("Game_ConnectFailed"));
    void OnHostLeft() => GetParent<Main>().BackToMenu(L.T("Game_HostLeft"));

    void OnPeerLeft(long id)
    {
        if (!Multiplayer.IsServer() || !Roster.ContainsKey(id)) return;
        KeepFarmhand(id); // while their bag and stats are still here
        _farmhandKey.Remove(id);
        Roster.Remove(id);
        Hp.Remove(id);
        Levels.Remove(id);
        Downed.Remove(id);
        Loot.PeerLeft(id);
        Trade.PeerLeft(id);
        Duel.PeerLeft(id);
        Arena.PeerLeft(id);
        Story.PeerLeft(id);
        Fishing.PeerLeft(id);
        Sky.PeerLeft(id);
        Pets.PeerLeft(id);
        if (Where.Remove(id, out var was)) Sweep(was);
        // short delay: when several players quit together, don't send to peers that are mid-disconnect
        GetTree().CreateTimer(0.3).Timeout += () =>
        {
            if (IsInstanceValid(this)) PushRoster(catchUp: false);
        };
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Register(string name, int[] look, string progress, string steamId)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1; // host calling itself directly
        name = name.StripEdges();
        if (name.Length > MaxName) name = name[..MaxName];
        if (name == "") name = "Bun";
        Where[id] = World.Current; // a joiner starts where the host is
        if (World.Current != World.LevelPath && id != 1)
            RpcId(id, nameof(Travel), World.Current, Mine.Floor);
        CharacterSave? saved = null;
        try
        {
            saved = System.Text.Json.JsonSerializer.Deserialize<CharacterSave>(progress);
        }
        catch (System.Text.Json.JsonException) { }

        // a friend who already has a character in this world gets it back, whatever they picked in their menu;
        // otherwise they bring the character from their own save, and from now on this world keeps it
        if (id != 1)
        {
            var key = steamId is "" or "0" ? $"name:{name.ToLowerInvariant()}" : $"steam:{steamId}";
            _farmhandKey[id] = key;
            if (_farmhands.TryGetValue(key, out var kept))
            {
                saved = kept;
                name = kept.Name;
                look = kept.Look;
                GD.Print($"farmhand back: {name} ({key})");
            }
        }

        Roster[id] = (name, Pets.Restore(id, saved, Look.Unpack(look))); // a pet comes along only once befriended
        var (lvl, xp, bag, gear) = Save.Sanitize(saved);
        Levels[id] = (lvl, xp);
        Loot.Restore(id, bag, gear);
        Hp[id] = MaxHp(id);
        GD.Print($"joined: {name} (peer {id})");
        PushRoster();
        Mail.Joined(id);
    }

    // Poses go through Game, which exists on every peer before any player does, so an update that
    // overtakes the roster for a new joiner is just ignored instead of failing on a missing node.
    public void SendPose(Vector3 pos, float rot, bool walking, int rest, int angling) => Rpc(nameof(Pose), pos, rot, walking, rest, angling);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered)]
    void Pose(Vector3 pos, float rot, bool walking, int rest, int angling) =>
        Players.GetNodeOrNull<Player>(Multiplayer.GetRemoteSenderId().ToString())
            ?.ApplyPose(pos, rot, walking, Mathf.Clamp(rest, Resting.None, Resting.Lie), Mathf.Clamp(angling, 0, 3));

    /// Host: which level each player is in. Players go places on their own, like farmhands in Stardew Valley.
    public readonly Dictionary<long, string> Where = new();

    public string LevelOf(long id) => Where.GetValueOrDefault(id, World.Current);
    public IEnumerable<long> PeersIn(string level) => Roster.Keys.Where(id => LevelOf(id) == level);

    readonly Dictionary<long, double> _travelCd = new();
    readonly Dictionary<long, string> _lastTrip = new();
    string _asking = ""; // a trip the host has not confirmed yet (clients only)
    double _askedAt;
    int _asks;

    static bool TravelPath(string path) => path.StartsWith("res://scenes/levels/") && ResourceLoader.Exists(path);

    /// Local player stepped into a portal. A client goes there itself first: the host's reply is only a
    /// confirmation, so a lost or delayed Steam relay packet cannot leave a joiner standing in the portal.
    public void RequestTravel(string path)
    {
        RpcId(1, nameof(TravelRequest), path);
        if (Multiplayer.IsServer() || !TravelPath(path)) return;
        _asking = "";
        Travel(path, path == Mine.Path ? Mine.Checkpoint : 1); // a direct call, not the RPC
        _asking = path;
        _askedAt = Time.GetTicksMsec() / 1000.0;
        _asks = 0;
    }

    /// Keep asking until the host replies, so its idea of where we are catches up with us.
    public override void _Process(double delta)
    {
        if (_asking == "" || Multiplayer.IsServer()) return;
        var now = Time.GetTicksMsec() / 1000.0;
        if (now - _askedAt < 2.5) return;
        _askedAt = now;
        if (++_asks >= 3) { _asking = ""; return; }
        RpcId(1, nameof(TravelRequest), _asking);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void TravelRequest(string path)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        var now = Time.GetTicksMsec() / 1000.0;
        if (!TravelPath(path)) return;
        // Repeats of the same trip are fine (a client retries until it hears back); jumping straight to a
        // different place inside the cooldown is not.
        if (now < _travelCd.GetValueOrDefault(id) && _lastTrip.GetValueOrDefault(id) != path) return;
        _travelCd[id] = now + 3;
        _lastTrip[id] = path;
        // the cave portal: join friends already down the mine, else the last checkpoint
        var floor = path != Mine.Path ? 0 : World.Has(Mine.Path) && PeersIn(Mine.Path).Any() ? Mine.Floor : Mine.Checkpoint;
        Move(id, path, floor);
    }

    /// Host: take everyone in the mine to another floor (the floor is a fresh copy of the mine level).
    public void TravelTo(string path, int floor = 0)
    {
        var who = PeersIn(path).ToList();
        Sweep(path, force: true);
        foreach (var id in who)
        {
            _travelCd[id] = Time.GetTicksMsec() / 1000.0 + 3;
            Move(id, path, floor);
        }
    }

    /// Host: take a player to a level (the couple to their wedding in town), unless they are there already.
    public void SendTo(long id, string path)
    {
        if (LevelOf(id) != path) Move(id, path, 0);
    }

    /// Host: send one player to a level, loading it here first if nobody is there yet.
    void Move(long id, string path, int floor)
    {
        var old = LevelOf(id);
        Where[id] = path;
        if (path == Mine.Path && !World.Has(path)) Mine.Floor = Mathf.Max(1, floor);
        if (World.Ensure(path)) LevelReady(path);
        // the host's copy jumps now, so per-level updates already count this player as there
        if (id != 1 && Players.GetNodeOrNull<Player>(id.ToString()) is { } p) p.Snap(World.SpawnOf(path));
        RpcId(id, nameof(Travel), path, Mine.Floor);
        if (old != path) Sweep(old);
        CallDeferred(MethodName.CatchUp, id);
    }

    /// Host: a level was just loaded here.
    void LevelReady(string path)
    {
        if (path == Mine.Path) Mine.Loaded();
        Houses.CallDeferred(Houses.MethodName.Rebuild); // the town's plots carry the house rooms
        Sky.LevelLoaded();
        Story.CallDeferred(Story.MethodName.RefreshNpcs); // the host checks talk range against every level's villagers
        GetTree().CreateTimer(0.3).Timeout += () =>
        {
            if (IsInstanceValid(Finds) && World.Has(path)) Finds.OnLevel(path); // once its colliders are in the physics space
        };
    }

    /// Host: unload a level nobody is in any more (the host's own level stays, unless forced for a fresh mine floor).
    void Sweep(string level, bool force = false)
    {
        if (!force && (level == "" || level == World.Current || PeersIn(level).Any())) return;
        Slimes.ResetLevel(level);
        Loot.ClearDrops(level);
        World.Unload(level, force);
        Story.CallDeferred(Story.MethodName.RefreshNpcs);
    }

    /// Host: what a player who just arrived somewhere needs to see there.
    void CatchUp(long id)
    {
        if (!Roster.ContainsKey(id)) return;
        Farm.Push();
        Home.SyncTo(id);
        Loot.SyncDrops(id);
        Finds.Push();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Travel(string path, int floor)
    {
        // The client already made its own portal trip; this copy from the host just confirms it. A new mine
        // floor still needs a fresh load, so only an identical arrival is skipped.
        var confirming = !Multiplayer.IsServer() && _asking == path && floor == Mine.Floor;
        _asking = "";
        if (confirming) return;
        Mine.Floor = Mathf.Max(1, floor); // before the level loads: MineFloor lays out this floor
        if (!Multiplayer.IsServer() && path == World.Current) World.Unload(path, force: true); // the next mine floor
        World.Load(path);
        Finds.ClearViews();
        Animals.LevelLoaded();
        List.Close();
        Slimes.ClearViews();
        Home.ClearViews();
        Farm.ClearViews();
        Sky.LevelLoaded();
        Store.Close();
        MuseumUi.Close();
        Houses.CallDeferred(Houses.MethodName.Rebuild); // after the new level's plots are in the tree
        if (Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString()) is { } me)
        {
            var spot = World.Spawn + new Vector3((me.GetIndex() % 4 - 1.5f) * 1.2f, 0, 0);
            me.GlobalPosition = spot;
            me.Velocity = Vector3.Zero;
            _cam.GlobalPosition = spot;
        }

        Story.CallDeferred(Story.MethodName.RefreshNpcs);
        Chat.Add($"~ {L.Place(World.Level?.Title ?? path)} ~", Toon.Lilac.Lightened(0.3f));
        Audio.Play("portal");
    }

    /// Local player only: move instantly (doors, interiors) and snap the camera along.
    public void Teleport(Vector3 to)
    {
        if (Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString()) is not { } p) return;
        p.GlobalPosition = to;
        p.Velocity = Vector3.Zero;
        Audio.Play("door"); // every teleport is a door, stairs or a house mat
        _cam.GlobalPosition = to;
    }

    /// Host only.
    public void HurtPlayer(long id, int dmg)
    {
        if (!Hp.ContainsKey(id) || Downed.Contains(id)) return;
        var down = Hp[id] - dmg <= 0;
        Hp[id] = down ? 0 : Hp[id] - dmg;
        Rpc(nameof(SetHp), id, Hp[id], -dmg);
        if (!down) return;
        Downed.Add(id);
        Rpc(nameof(SetDowned), id, true);
        // nobody came: wake up at the arrival point (quicker when playing alone)
        GetTree().CreateTimer(Roster.Count > 1 ? 12 : 3).Timeout += () =>
        {
            if (IsInstanceValid(this) && Downed.Contains(id)) StandUp(id, MaxHp(id), true);
        };
    }

    public readonly HashSet<long> Downed = new(); // everyone
    public const float ReviveRange = 2.2f;

    /// Host: get a downed player back up with hp; respawn = also move them to the arrival point.
    void StandUp(long id, int hp, bool respawn)
    {
        if (!Downed.Remove(id) || !Hp.ContainsKey(id)) return;
        Hp[id] = hp;
        Rpc(nameof(SetHp), id, hp, respawn ? 0 : hp);
        Rpc(nameof(SetDowned), id, false);
        if (respawn) RpcId(id, nameof(Respawn));
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SetDowned(long id, bool down)
    {
        if (down)
            Downed.Add(id);
        else
            Downed.Remove(id);
        var p = Players.GetNodeOrNull<Player>(id.ToString());
        if (p == null)
            return;
        p.Chibi.Rotation = p.Chibi.Rotation with { X = down ? -Mathf.Pi / 2 : 0 }; // lie down / stand up
        p.Chibi.Position = down ? new Vector3(0, 0.3f, 0) : Vector3.Zero;
        if (down)
        {
            Fx.Stars(this, p.GlobalPosition + Vector3.Up, Toon.Pink);
            Audio.PlayAt(p.GlobalPosition, "down");
            Chat.Add(L.T("Game_Down", p.PlayerName), Toon.Peach);
        }

        GD.Print(down ? $"downed: {p.PlayerName}" : $"up: {p.PlayerName}");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Respawn()
    {
        if (Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString()) is { } p)
            p.GlobalPosition = World.Spawn;
    }

    /// Local: F next to a downed friend.
    public void RequestRevive(long target) => RpcId(1, nameof(Revive), target);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Revive(long target)
    {
        if (!Multiplayer.IsServer())
            return;

        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0)
            id = 1;

        bool Close() => id != target && Downed.Contains(target) && !Downed.Contains(id) &&
                        Players.GetNodeOrNull<Player>(id.ToString()) is { } a
                        && Players.GetNodeOrNull<Player>(target.ToString()) is { } b &&
                        a.GlobalPosition.DistanceTo(b.GlobalPosition) < ReviveRange + 0.5f;

        if (!Close())
            return;

        Rpc(nameof(Reviving), id, target);
        GetTree().CreateTimer(1.5).Timeout += () =>
        {
            if (IsInstanceValid(this) && Close())
                StandUp(target, MaxHp(target) * 4 / 10, false);
        };
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Reviving(long who, long target)
    {
        if (Players.GetNodeOrNull<Player>(target.ToString()) is { } p)
        {
            Fx.Ring(this, p.GlobalPosition, Toon.Mint, 1.5f);
            Audio.PlayAt(p.GlobalPosition, "revive");
        }
    }

    static readonly string[] EmoteText = { "hi~", "<3", "!!", "zzz" };

    /// Who is doing something at a spot (pulling a crop, mining a rock): the closest player within reach, if any.
    public Player? NearestPlayer(Vector3 at, float range = 2.5f) => Players.GetChildren().OfType<Player>()
        .Where(p => p.GlobalPosition.DistanceTo(at) < range).MinBy(p => p.GlobalPosition.DistanceTo(at));

    /// Local: an emote key was pressed. Everyone sees it above the sender's head.
    public void SendEmote(int n) => Rpc(nameof(Emote), n);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    void Emote(int n)
    {
        var id = Multiplayer.GetRemoteSenderId();
        if (id == 0)
            id = Multiplayer.GetUniqueId();
        if (n < 0 || n >= EmoteText.Length || Players.GetNodeOrNull<Player>(id.ToString()) is not { } p)
            return;
        p.Say(EmoteText[n]);
        p.Chibi.Bump();
        Audio.PlayAt(p.GlobalPosition, "emote");
        if (n == 1) Hug(p);
    }

    /// "<3" next to your sweetheart or spouse is a hug: you turn to each other and hearts pop up between you.
    /// Every peer does this for itself, so nothing more goes over the network.
    void Hug(Player p)
    {
        var partner = Marriage.SpouseOf(p.PlayerName) ?? Marriage.SweetheartOf(p.PlayerName);
        if (partner == null) return;
        Vector3 at;
        if (Marriage.IsNpc(partner))
        {
            if (!Story.Npcs.TryGetValue(partner[Marriage.NpcMark.Length..], out var spot) || !spot.Visible) return;
            at = spot.GlobalPosition;
        }
        else if (Players.GetChildren().OfType<Player>().FirstOrDefault(o => o.PlayerName == partner && o.Visible) is { } o)
        {
            at = o.GlobalPosition;
            o.Face(p.GlobalPosition - at, 1);
            o.Chibi.Hop();
        }
        else return;
        if (at.DistanceTo(p.GlobalPosition) > Marriage.Range) return;
        p.Face(at - p.GlobalPosition, 1);
        p.Say(L.T("Emote_Hug"));
        Fx.Stars(this, (at + p.GlobalPosition) / 2 + Vector3.Up * 1.3f, Toon.Pink);
    }

    /// Host only.
    public void HealPlayer(long id, int amount)
    {
        if (!Hp.ContainsKey(id))
            return;
        var max = MaxHp(id);
        if (Hp[id] >= max)
            return;
        var healed = Mathf.Min(max - Hp[id], amount);
        Hp[id] += healed;
        Rpc(nameof(SetHp), id, Hp[id], healed);
    }

    /// Host only: everyone within XpShareRange of pos gets the XP, so friends level together.
    public void GiveXp(Vector3 pos, int xp)
    {
        foreach (var p in Players.GetChildren().Cast<Player>().Where(p => p.GlobalPosition.DistanceTo(pos) < XpShareRange && Levels.ContainsKey(p.PeerId)))
        {
            var (lv, cur) = Levels[p.PeerId];
            cur += xp;
            var up = false;
            while (cur >= XpToNext(lv))
            {
                cur -= XpToNext(lv);
                lv++;
                up = true;
            }

            Levels[p.PeerId] = (lv, cur);
            if (up)
                Hp[p.PeerId] = MaxHp(p.PeerId); // full heal on level up
            Rpc(nameof(SetLevel), p.PeerId, lv, cur, up);
            if (up)
                Rpc(nameof(SetHp), p.PeerId, Hp[p.PeerId], 0);
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SetLevel(long id, int lv, int xp, bool levelUp)
    {
        Levels[id] = (lv, xp);
        var p = Players.GetNodeOrNull<Player>(id.ToString());
        if (levelUp && p != null)
        {
            Fx.Stars(this, p.GlobalPosition + Vector3.Up, Toon.Butter);
            Fx.Number(this, p.GlobalPosition + Vector3.Up * 2f, L.T("Game_LevelUp"), Toon.Butter);
            Chat.Add(L.T("Game_ReachedLevel", p.PlayerName, lv), Toon.Butter);
            if (id == Multiplayer.GetUniqueId())
                Audio.Play("levelup");
            else
                Audio.PlayAt(p.GlobalPosition, "levelup", -6);
            GD.Print($"level up: {p.PlayerName} -> {lv}");
        }

        _hud.Refresh(this);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    /// change: the damage (negative) or healing (positive) to show as a number; 0 = just a sync.
    void SetHp(long id, int hp, int change)
    {
        Hp[id] = hp;
        var p = Players.GetNodeOrNull<Player>(id.ToString());
        if (p != null && change < 0)
        {
            p.Chibi.Bump();
            Audio.PlayAt(p.GlobalPosition, "hurt");
            Fx.Number(this, p.GlobalPosition + Vector3.Up * 1.6f, change.ToString(), new Color("#ff6f9f"));
        }

        if (p != null && change > 0)
        {
            Fx.Number(this, p.GlobalPosition + Vector3.Up * 1.6f, $"+{change}", Toon.Mint);
            Audio.PlayAt(p.GlobalPosition, "heal");
        }

        _hud.Refresh(this);
    }

    /// catchUp also resends levels, HP, story, loot and sky, which only a newly joined player needs.
    void PushRoster(bool catchUp = true)
    {
        var ids = Roster.Keys.ToArray();
        if (catchUp)
        {
            foreach (var id in ids)
            {
                Rpc(nameof(SetLevel), id, Levels[id].Lv, Levels[id].Xp, false);
                Rpc(nameof(SetHp), id, Hp[id], 0);
            }

            Story.PushVars();
            Loot.SyncAll();
            Home.SyncAll();
            Houses.SyncAll();
            Marriage.SyncAll();
            Farm.Push();
            Villagers.Push();
            Sky.Push();
            Finds.Push();
        }

        Rpc(nameof(SetRoster), ids, ids.Select(i => Roster[i].Name).ToArray(), ids.SelectMany(i => Roster[i].Look.Pack()).ToArray());
    }

    /// Host: a player's pet changed (befriended, or switched in the bag).
    public void SetPet(long id, int pet)
    {
        if (!Roster.TryGetValue(id, out var r) || r.Look.Pet == pet)
            return;
        Rpc(nameof(LookChanged), id, (r.Look with { Pet = pet }).Pack());
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void LookChanged(long id, int[] look)
    {
        if (!Roster.TryGetValue(id, out var r))
            return;
        Roster[id] = (r.Name, Look.Unpack(look));
        if (Players.GetNodeOrNull<Player>(id.ToString()) is { } p)
        {
            p.Look = Roster[id].Look;
            p.RefreshPet(sparkle: true);
        }

        GD.Print($"look: {r.Name} pet {Roster[id].Look.Pet}");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SetRoster(long[] ids, string[] names, int[] looks)
    {
        var before = Players.GetChildren().Cast<Player>().ToDictionary(p => p.PeerId, p => p.PlayerName);
        if (!Multiplayer.IsServer())
        {
            Roster.Clear();
            for (var i = 0; i < ids.Length; i++)
                Roster[ids[i]] = (names[i], Look.Unpack(looks[(i * Look.Size)..((i + 1) * Look.Size)]));
        }

        foreach (var p in Players.GetChildren().Cast<Player>().Where(p => !Roster.ContainsKey(p.PeerId)))
            p.QueueFree();
        for (var i = 0; i < ids.Length; i++)
        {
            if (Players.HasNode(ids[i].ToString()))
                continue;

            var me = ids[i] == Multiplayer.GetUniqueId();
            var p = new Player
            {
                Name = ids[i].ToString(), PeerId = ids[i], PlayerName = names[i], Look = Roster[ids[i]].Look,
                Position = World.Spawn + new Vector3((i % 4 - 1.5f) * 1.2f, 0, i / 4 * 1.2f),
                Cam = me ? _cam : null,
            };
            p.SetMultiplayerAuthority((int)ids[i]);
            Players.AddChild(p);
            if (me)
            {
                _cam.Target = p;
                _cam.GlobalPosition = p.GlobalPosition;
            }
        }

        if (_gotRoster)
        {
            foreach (var (id, name) in before.Where(b => !Roster.ContainsKey(b.Key)))
                Chat.Add(L.T("Game_Left", name), Toon.Ink.Lightened(0.6f));
            foreach (var id in ids.Where(i => !before.ContainsKey(i)))
                Chat.Add(L.T("Game_Joined", Roster[id].Name), Toon.Butter);
        }

        _gotRoster = true;
        _hud.Refresh(this);
        GD.Print($"roster: {string.Join(", ", names)}");
    }
}
