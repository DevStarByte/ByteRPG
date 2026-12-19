using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Root: shows the menu, starts and ends game sessions. Command-line flags after `--` skip the menu (used by tests).
public partial class Main : Node3D
{
    /// Set when a level was started directly with F6 in the editor; skips the menu and plays it solo.
    public static string? StartLevel;

    Menu? _menu;
    TitleScreen? _title;
    MenuBackdrop? _backdrop;
    Game? _game;

    public override void _Ready()
    {
        Updater.Startup(); // first: may install a downloaded update and restart
        GD.Print("Bytebloom ready");
        Assets.MakeUserDir();
        GD.Print($"drop-in art folder: {Assets.UserDir}");
        Inputs.Setup();
        Ui.InstallFonts();
        Save.Enabled = !Has("--no-save");
        Settings.Load(); // first: it picks the save slot
        Menu.LoadLast();
        L.Use(Arg("--lang", Settings.Language)); // --lang en|de overrides the setting (tests use en)
        AddChild(new Audio { Name = "Audio" });
        if (Has("--clean")) (Settings.ShowChat, Settings.ShowFps) = (false, false); // screenshots: no chat log or fps
        if (Has("--ui-scale")) Settings.UiScale = Arg("--ui-scale", "1").ToFloat(); // screenshots (saved only if a setting changes)
        if (Has("--colorblind")) Settings.Colorblind = Arg("--colorblind", "0").ToInt(); // screenshots: 1 red-, 2 green-, 3 blue-weak
        Settings.Apply(GetTree());
        AddChild(new FpsLabel());
        if (Has("--check-story"))
        {
            var story = StoryFile.Load(Arg("--check-story", "res://data/story/slice.json"));
            var errors = story.Validate().Concat(Routine.Check(story)).Concat(TownRating.Verify()).ToList();
            foreach (var e in errors) GD.PrintErr($"story: {e}");
            GD.Print(errors.Count == 0 ? "story OK" : $"story has {errors.Count} problem(s)");
            GetTree().Quit(errors.Count == 0 ? 0 : 1);
            return;
        }

        // --story-ending "season=3,crystal_choice=4;season=2": which ending Mira's Snowball Eve gives for each var set
        if (Has("--story-ending"))
        {
            var story = StoryFile.Load();
            foreach (var set in Arg("--story-ending", "").Split(';'))
            {
                var vars = new Dictionary<string, int>();
                foreach (var kv in set.Split(',', System.StringSplitOptions.RemoveEmptyEntries).Select(kv => kv.Split('=')))
                    vars[kv[0]] = kv[1].ToInt(); // later values win, so a case can override a shared base
                GD.Print($"story ending [{set}]: {story.EndingFor("mira", vars) ?? "none"}");
            }

            GetTree().Quit();
            return;
        }

        if (Has("--check-data"))
        {
            var errors = DataCheck.Run();
            foreach (var e in errors) GD.PrintErr($"data: {e}");
            GD.Print(errors.Count == 0 ? "data OK" : $"data has {errors.Count} problem(s)");
            GetTree().Quit(errors.Count == 0 ? 0 : 1);
            return;
        }

        if (Has("--check-sounds"))
        {
            var errors = Audio.Check(Arg("--check-sounds", ""));
            foreach (var e in errors) GD.PrintErr($"sound: {e}");
            GD.Print(errors.Count == 0 ? "sounds OK" : $"sounds have {errors.Count} problem(s)");
            GetTree().Quit(errors.Count == 0 ? 0 : 1);
            return;
        }

        if (Has("--check-lang"))
        {
            var errors = L.Check(StoryFile.Load("res://data/story/slice.json"));
            foreach (var e in errors) GD.PrintErr($"lang: {e}");
            L.Use("de");
            GD.Print($"lang sample: {L.T("Shop_Bought", ItemDef.Get("melon_seeds")!.Name, 80)} / {Calendar.Date(17)} {Calendar.Clock(0.9)}");
            GD.Print($"lang message: {L.Show(L.Msg("Farm_OnlyIn", L.ItemRef("melon"), L.Ref("Season_Summer")))} / {L.Show(L.Msg("Marry_Sweethearts", "Ann", "Bo"))}");
            GD.Print(errors.Count == 0 ? "lang OK" : $"lang has {errors.Count} problem(s)");
            GetTree().Quit(errors.Count == 0 ? 0 : 1);
            return;
        }

        // --fake-steam 24680: --steam-host / --steam-join 24680 run over UDP on this machine (tests/steam_test.sh)
        Pets.Easy = Has("--easy-pets"); // tests: every pet befriended after one try
        Game.Port = Arg("--port", "7777").ToInt();
        if (Has("--fake-steam")) Game.FakeSteamPort = Arg("--fake-steam", "24680").ToInt();
        Steam.Init();
        Steam.JoinRequested += JoinSteamLobby;
        var mode = Has("--host") ? "host"
            : Has("--join") ? "join"
            : Has("--steam-host") ? "steam-host"
            : Has("--steam-join") ? "steam-join"
            : Has("--solo") || StartLevel != null ? "solo" : null;
        World.LevelPath = StartLevel ?? Arg("--level", World.LevelPath);
        if (mode != null)
            StartGame(mode,
                    Arg("--name", "Bun"), new Look(
                        Arg("--species", "0").ToInt(),
                        Arg("--color", "0").ToInt(),
                        Arg("--hat", "0").ToInt(),
                        0, // class: there is only one since professions replaced classes
                        Arg("--outfit", "0").ToInt(),
                        Arg("--outfit-color", "4").ToInt(),
                        Arg("--pet", "0").ToInt(),
                        Arg("--eyes", "0").ToInt(),
                        Arg("--marks", "0").ToInt(),
                        Arg("--accessory", "0").ToInt()
                    ).Valid(),
                mode == "steam-join" ? Arg("--steam-join", "") : Arg("--join", "127.0.0.1"));
        else if (Steam.LaunchLobby() is { } lobby)
        {
            BackToMenu("");
            JoinSteamLobby(lobby);
        } // started by Steam to join a friend
        else
            BackToMenu("");

        DebugArgs();
    }

    public void StartGame(string mode, string name, Look look, string ip)
    {
        _menu?.QueueFree();
        _menu = null;
        _title?.QueueFree();
        _title = null;
        _backdrop?.QueueFree();
        _backdrop = null;
        _game = new Game { Name = "Game" };
        AddChild(_game);
        var err = _game.Begin(mode, name, look, ip);
        if (err != null)
            BackToMenu(err);
    }

    public void BackToMenu(string status)
    {
        Steam.LeaveLobby();
        if (status != "") GD.Print($"menu: {status}");
        _game?.SaveNow();
        Multiplayer.MultiplayerPeer?.Close();
        Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();
        _game?.QueueFree();
        _game = null;
        if (_backdrop == null) AddChild(_backdrop = new MenuBackdrop());
        Audio.Music("menu");
        if (status == "" && !Has("--creator"))
            ShowTitle();
        else
            ShowCreator(status); // errors go straight to the creator
    }

    void ShowTitle()
    {
        _title?.QueueFree();
        _menu?.QueueFree();
        _menu = null;
        _title = new TitleScreen
        {
            Play = () => ShowCreator(""), Quit = () => GetTree().Quit(), OpenSettings = () => OpenSettings(false),
            OpenEndings = OpenEndings
        };
        AddChild(_title);
        _title.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    SettingsUi? _settings;

    void OpenEndings()
    {
        var layer = new CanvasLayer { Layer = 50 };
        var ui = new EndingsUi();
        ui.Closed = () => layer.QueueFree();
        layer.AddChild(ui);
        AddChild(layer);
    }

    /// inGame adds "Leave game". Esc in a session toggles it.
    void OpenSettings(bool inGame)
    {
        if (_settings != null)
        {
            _settings.QueueFree();
            _settings = null;
            return;
        }

        _settings = new SettingsUi { Closed = () => OpenSettings(inGame), LanguageChanged = () => Relocalize(inGame), RestartToUpdate = RestartToUpdate };
        if (inGame)
            _settings.Leave = () =>
            {
                _settings?.QueueFree();
                _settings = null;
                BackToMenu("");
            };
        if (inGame && _game is { HasFarmhands: true } g)
            _settings.Farmhands = () =>
            {
                OpenSettings(inGame); // closes it
                g.ShowFarmhands();
            };
        if (inGame && Steam.InLobby)
            _settings.Invite = Steam.Invite;
        if (inGame && _game is { } pg)
        {
            _settings.Photo = () =>
            {
                OpenSettings(inGame); // closes it
                pg.Photo.Toggle();
            };
            _settings.Scrapbook = () =>
            {
                OpenSettings(inGame);
                pg.Scrapbook.Open();
            };
            _settings.Map = () =>
            {
                OpenSettings(inGame);
                if (!pg.Map.IsOpen) pg.Map.Toggle();
            };
        }
        var layer = new CanvasLayer { Layer = 50 };
        layer.AddChild(_settings);
        _settings.TreeExited += () => layer.QueueFree();
        AddChild(layer);
    }

    /// The language changed in the settings: rebuild the menus that are open. In a game the HUD and chat switch
    /// right away; a few panels built when the game started keep their old titles until the next game.
    void Relocalize(bool inGame)
    {
        OpenSettings(inGame); // closes it
        if (_title != null)
            ShowTitle();
        OpenSettings(inGame);
        if (inGame)
            _game?.Chat.Add(L.T("Settings_LanguageInGame"), Toon.Ink.Lightened(0.5f));
    }

    public override void _Process(double delta) => Steam.Tick();

    /// A friend's Steam lobby (friends list "Join Game", an invite): leave the current game, enter the lobby,
    /// then join its host over Steam as the character from the menu.
    void JoinSteamLobby(ulong lobby)
    {
        if (_game != null && Steam.Lobby.m_SteamID == lobby) // already there
            return; 
        if (_game != null)
            BackToMenu("");
        GD.Print($"steam: joining lobby {lobby}");
        Steam.JoinLobby(lobby, host => StartGame("steam-join", Menu.LastName, Menu.LastLook, host.ToString()), why => BackToMenu(L.T(why)));
    }

    bool _updateAnnounced;

    /// Settings button: save, close, and let Velopack install the downloaded version and start it again.
    void RestartToUpdate()
    {
        _game?.SaveNow();
        if (Updater.ApplyOnExit()) GetTree().Quit();
    }

    public override void _ExitTree()
    {
        Steam.Shutdown();
        // the whole game is going away: release static Godot references before .NET shuts down (#41)
        Toon.Release();
        Ui.Release();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest) _game?.SaveNow(); // closing the window saves first
        if (what == NotificationApplicationFocusOut || what == NotificationApplicationFocusIn)
            AudioServer.SetBusMute(0, what == NotificationApplicationFocusOut && Settings.MuteUnfocused);
    }

    /// Which device the player is on decides whether menus take focus (Ui.Pad) and which button prompts name.
    public override void _Input(InputEvent e)
    {
        if (e is InputEventJoypadButton { Pressed: true } or InputEventJoypadMotion { AxisValue: > 0.5f or < -0.5f })
            Ui.Pad = true;
        else if (e is InputEventKey { Pressed: true } or InputEventMouseButton { Pressed: true })
            Ui.Pad = false;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsActionPressed("ui_cancel") && _game != null && !Chat.Typing)
        {
            OpenSettings(true);
            GetViewport().SetInputAsHandled();
        }
    }

    void ShowCreator(string status)
    {
        _title?.QueueFree();
        _title = null;
        _menu?.QueueFree();
        _menu = new Menu { Status = status, Start = StartGame, Back = ShowTitle, SlotChanged = () => ShowCreator(status) };
        AddChild(_menu);
        _menu.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    /// Debug bot: walk to the nearest slime and attack it. The town is a safe zone, so every bot walks to the meadow.
    async void FightBot()
    {
        while (IsInstanceValid(this))
        {
            await ToSignal(GetTree().CreateTimer(0.3), SceneTreeTimer.SignalName.Timeout);
            if (_game != null && _game.World.Level?.SlimeCount == 0)
                _game.RequestTravel("res://scenes/levels/Meadow.tscn");
            var me = _game?.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());
            // the whole party goes for the slime nearest the host, like friends fighting together (shared XP range)
            var leader = _game?.Players.GetNodeOrNull<Player>("1") ?? me;
            var target = me == null ? null : _game!.Slimes.NearestSlime(leader!.GlobalPosition);
            if (me == null || target == null)
                continue;
            var d = target.Value - me.GlobalPosition;
            d.Y = 0;
            me.AutoMove = d.Length() > me.Look.ClassDef.Range * 0.7f ? d.Normalized() : Vector3.Zero;
            me.Chibi.Rotation = new Vector3(0, Mathf.Atan2(-d.X, -d.Z), 0);
            _game!.Slimes.RequestAttack(d.Normalized());
        }
    }

    /// Debug: every 3s equip/eat whatever is in the bag, and log the resulting stats.
    async void UseAllBot()
    {
        while (IsInstanceValid(this))
        {
            await ToSignal(GetTree().CreateTimer(3), SceneTreeTimer.SignalName.Timeout);
            if (_game == null)
                continue;
            var me = Multiplayer.GetUniqueId();
            foreach (var item in (_game.Loot.Bags.GetValueOrDefault(me) ?? new()).Keys.ToList())
                if (ItemDef.Get(item) is { } d && (d.Slot is "weapon" or "charm" || d.IsFood))
                    _game.Loot.RequestUse(item);
            if (_game.Roster.ContainsKey(me))
                GD.Print(
                    $"stats: maxhp {_game.MaxHp(me)} dmg x{_game.DamageMult(me):0.00} speed x{_game.Loot.SpeedMult(me):0.00} gear [{string.Join(",", (_game.Loot.Gear.GetValueOrDefault(me) ?? new()).Values)}] bag [{string.Join(",", (_game.Loot.Bags.GetValueOrDefault(me) ?? new()).Select(b => $"{b.Key}:{b.Value}"))}]");
        }
    }

    /// Debug bot: walk to the nearest pond and fish n times, reacting to bites like a player would.
    async void FishBot(int n)
    {
        await ToSignal(GetTree().CreateTimer(1.5), SceneTreeTimer.SignalName.Timeout);
        var me = _game?.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());
        var pond = GetTree().GetNodesInGroup("fishing_spot").OfType<Node3D>().FirstOrDefault();
        if (me == null || pond == null)
            return;
        if (!Has("--at")) me.GlobalPosition = pond.GlobalPosition + new Vector3(0, 0, 2.4f); // --at picks the spot (screenshots: the trees there block the camera)
        FishFight.Auto = true;
        for (var i = 0; i < n && IsInstanceValid(this); i++)
        {
            _game!.Fishing.Press();
            while (!_game.Fishing.Biting && _game.Fishing.Waiting)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree().CreateTimer(0.3), SceneTreeTimer.SignalName.Timeout);
            if (_game.Fishing.Biting)
                _game.Fishing.Press();
            while (_game.Fishing.Waiting) // hooked: the minigame plays itself (FishFight.Auto)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree().CreateTimer(0.5), SceneTreeTimer.SignalName.Timeout);
        }
    }

    static bool Has(string flag) => System.Array.IndexOf(OS.GetCmdlineUserArgs(), flag) >= 0;

    static string Arg(string flag, string def)
    {
        var a = OS.GetCmdlineUserArgs();
        var i = System.Array.IndexOf(a, flag);
        return i >= 0 && i + 1 < a.Length && !a[i + 1].StartsWith("--") ? a[i + 1] : def;
    }

    /// `--photo-bot [dir]`: real input into photo mode (the gamepad share button, pose, fly the camera, snap), the
    /// scrapbook and its View button, then photo mode from the Esc menu. Saves view.png (the photo shown) to dir.
    async void PhotoBot()
    {
        async System.Threading.Tasks.Task Wait(double s) => await ToSignal(GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout);
        async System.Threading.Tasks.Task Send(InputEvent down, InputEvent up, double hold = 0.1)
        {
            Input.ParseInputEvent(down);
            await Wait(hold);
            Input.ParseInputEvent(up);
            await Wait(0.4);
        }
        System.Threading.Tasks.Task Press(string action, double hold = 0.1) =>
            Send(new InputEventAction { Action = action, Pressed = true }, new InputEventAction { Action = action, Pressed = false }, hold);
        Button? Find(string text) => GetTree().Root.FindChildren("*", "Button", true, false).OfType<Button>()
            .FirstOrDefault(b => b.Text == text && b.IsVisibleInTree());

        await Wait(4);
        if (_game == null) return;
        await Send(new InputEventJoypadButton { ButtonIndex = JoyButton.Misc1, Pressed = true },
            new InputEventJoypadButton { ButtonIndex = JoyButton.Misc1, Pressed = false }); // the share button
        GD.Print($"bot: share button photo {PhotoMode.On}");
        await Press("emote_0"); // cheer
        await Press("move_back", 0.8); // the camera backs off, you stay put
        await Press("zoom_in", 0.6);
        GD.Print($"bot: photo {PhotoMode.On}, me {_game.Players.GetNodeOrNull<Player>("1")?.GlobalPosition.Snapped(Vector3.One * 0.1f)}");
        await Press("attack");
        await Press("inventory"); // the scrapbook
        GD.Print($"bot: photo {PhotoMode.On}, scrapbook {_game.Scrapbook.Count} open {_game.List.Id}");
        Find(L.T("Scrap_View"))?.EmitSignal(BaseButton.SignalName.Pressed);
        await Wait(0.5);
        GetViewport().GetTexture().GetImage().SavePng($"{Arg("--photo-bot", ".")}/view.png");
        await Press("interact"); // any key puts the photo away
        GD.Print($"bot: viewer closed, list still {_game.List.Id}");
        await Press("ui_cancel"); // closes the list
        await Press("ui_cancel"); // the Esc menu
        var menu = Find(L.T("Action_photo"));
        GD.Print($"bot: esc menu photo button {menu != null}");
        menu?.EmitSignal(BaseButton.SignalName.Pressed);
        await Wait(0.3);
        GD.Print($"bot: esc menu photo {PhotoMode.On}");
        await Press("ui_cancel");
        GD.Print($"bot: photo after esc {PhotoMode.On}");
    }

    /// `--walk` holds forward, `--fight` runs a slime-hunting bot, `--say text` chats after 2s (or --say-at N), `--shot out.png` saves a frame after 1.5s (or --shot-delay N) and quits, `--quit-in N` quits after N seconds.
    async void DebugArgs()
    {
        if (Has("--walk"))
            Input.ActionPress("move_forward");
        if (Has("--say"))
            GetTree().CreateTimer(Arg("--say-at", "2").ToFloat()).Timeout +=
                () => _game?.Chat.RpcId(1, "Send", Arg("--say", "hi"));
        if (Has("--press")) // --press interact: a real key press through the input system after 3s (or --press-at N)
            GetTree().CreateTimer(Arg("--press-at", "3").ToFloat()).Timeout += () =>
                Input.ParseInputEvent(new InputEventAction { Action = Arg("--press", "interact"), Pressed = true });
        if (Has("--fight"))
            FightBot();
        if (Has("--photo-bot")) PhotoBot();
        if (Has("--use-all"))
            UseAllBot();
        // --time 0.75 --weather 1 --day 45: host-only sky override for screenshots (needs --time or --weather)
        if (Has("--time") || Has("--weather"))
            GetTree().CreateTimer(0.5).Timeout += () =>
            {
                if (_game == null || !Multiplayer.IsServer()) return;
                if (Has("--day")) _game.Sky.DayCount = Arg("--day", "0").ToInt();
                _game.Sky.Time = Arg("--time", "0.3").ToFloat();
                _game.Sky.Weather = Arg("--weather", "0").ToInt();
                _game.Sky.Push();
            };
        // --travel "res://scenes/levels/A.tscn@3;res://scenes/levels/B.tscn@6": portal trips at given seconds (default 1.5)
        if (Has("--travel"))
            foreach (var trip in Arg("--travel", "").Split(';'))
            {
                var parts = trip.Split('@');
                GetTree().CreateTimer(parts.Length > 1 ? parts[1].ToFloat() : 1.5).Timeout +=
                    () => _game?.RequestTravel(parts[0]);
            }

        if (Has("--kill-boss"))
            GetTree().CreateTimer(Arg("--kill-boss", "4").ToFloat()).Timeout += () =>
            {
                if (Multiplayer.IsServer()) _game?.Slimes.DebugKillBoss();
            };
        if (Has("--fish")) FishBot(Arg("--fish", "3").ToInt());
        // --at x,z: stand there (screenshots); --farm-demo: fill the farm plots with crops (host)
        if (Has("--at"))
            GetTree().CreateTimer(Arg("--at-time", "1").ToFloat()).Timeout += () =>
            {
                var xz = Arg("--at", "0,0").Split(',');
                if (_game != null) _game.Teleport(World.Origin(_game.World.Current) + new Vector3(xz[0].ToFloat(), 0, xz[1].ToFloat())); // x,z in the current level
            };
        if (Has("--farm-demo"))
            GetTree().CreateTimer(3.5).Timeout += () =>
            {
                if (Multiplayer.IsServer()) _game?.Farm.DebugDemo();
            };
        if (Has("--projects")) // screenshots: every town project built (host)
            GetTree().CreateTimer(1).Timeout += () =>
            {
                if (_game == null || !Multiplayer.IsServer()) return;
                foreach (var p in Projects.All) _game.Story.Vars[$"project_{p.Id}"] = 1;
                foreach (var n in Story.Data.Npcs.Where(n => n.MovesIn != null)) _game.Story.Vars[$"resident_{n.Id}"] = 1;
                _game.Story.PushVars();
            };
        if (Has("--var")) // --var finale_done=1: set a story variable (host), e.g. to open Lantern Vale
            GetTree().CreateTimer(1).Timeout += () =>
            {
                if (_game == null || !Multiplayer.IsServer()) return;
                var kv = Arg("--var", "").Split('=');
                _game.Story.Set(kv[0], kv.Length > 1 ? kv[1].ToInt() : 1);
            };
        if (Has("--stars")) // screenshots: the town rating, e.g. --stars 5 (host)
            GetTree().CreateTimer(1).Timeout += () =>
            {
                if (_game == null || !Multiplayer.IsServer()) return;
                _game.Story.Vars["town_stars"] = Arg("--stars", "5").ToInt();
                _game.Story.PushVars();
            };
        if (Has("--animals")) // screenshots: a full pen (host)
            GetTree().CreateTimer(1).Timeout += () =>
            {
                if (_game == null || !Multiplayer.IsServer()) return;
                foreach (var (kind, n) in new[] { ("chicken", 3), ("cow", 2), ("sheep", 2) }) _game.Story.Vars["animals_" + kind] = n;
                _game.Story.Vars["farm_pet"] = 1; // and the farm dog
                _game.Story.Vars["merchant_day"] = _game.Sky.DayCount;
                _game.Story.PushVars();
            };
        if (Has("--remove-farmhand")) // tests/farmhand_test.sh: what the host's Farmhands list does
            GetTree().CreateTimer(1).Timeout += () => _game?.RemoveFarmhand(Arg("--remove-farmhand", ""));
        if (Has("--cozy-bot"))
            GetTree().CreateTimer(0.5).Timeout += () =>
            {
                if (_game != null) _game.AddChild(new CozyBot { G = _game });
            };
        if (Has("--farm-bot"))
            GetTree().CreateTimer(0.5).Timeout += () =>
            {
                if (_game != null) _game.AddChild(new FarmBot { G = _game });
            };
        if (Has("--yard-bot"))
            GetTree().CreateTimer(0.5).Timeout += () =>
            {
                if (_game != null) _game.AddChild(new YardBot { G = _game });
            };
        if (Has("--village-bot"))
            GetTree().CreateTimer(0.5).Timeout += () =>
            {
                if (_game != null) _game.AddChild(new VillageBot { G = _game });
            };
        if (Has("--together-bot") || Has("--visit-bot"))
            GetTree().CreateTimer(0.5).Timeout += () =>
            {
                if (_game != null) _game.AddChild(new TogetherBot { G = _game, Visit = Has("--visit-bot") });
            };
        if (Has("--life-bot"))
            GetTree().CreateTimer(0.5).Timeout += () =>
            {
                if (_game != null) _game.AddChild(new LifeBot { G = _game });
            };
        if (Has("--open")) // screenshots: open a window; --pad first acts like a gamepad user (focus on the first button)
            GetTree().CreateTimer(Arg("--open-at", "2").ToFloat()).Timeout += async () =>
            {
                Ui.Pad = Has("--pad");
                // windows at a station close when you're not near it: stand there first
                var group = Arg("--open", "") switch { "store" => "shop", "craft" => "station", _ => null };
                if (group != null && GetTree().GetFirstNodeInGroup(group) is Node3D at
                    && _game?.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString()) is { } me)
                {
                    me.GlobalPosition = at.GlobalPosition + new Vector3(0, 0, 1.5f);
                    await ToSignal(GetTree().CreateTimer(0.4), SceneTreeTimer.SignalName.Timeout);
                }
                switch (Arg("--open", ""))
                {
                    case "settings": OpenSettings(_game != null); break;
                    case "creator": ShowCreator(""); break;
                    case "store": _game?.Store.Open("shop"); break;
                    case "craft": _game?.Craft.Open(((CraftStation)GetTree().GetFirstNodeInGroup("station")).Kind, "Workbench"); break;
                    case var action: Input.ParseInputEvent(new InputEventAction { Action = action, Pressed = true }); break; // inventory, quests
                }
            };
        if (Has("--craft"))
            GetTree().CreateTimer(3).Timeout += async () =>
            {
                foreach (var rid in Arg("--craft", "").Split(','))
                {
                    var r = Recipe.Get(rid);
                    var me = _game?.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());
                    var st = GetTree().GetNodesInGroup("station").OfType<CraftStation>()
                        .FirstOrDefault(s => s.Kind == r?.Station);
                    if (r == null || me == null || st == null) continue;
                    me.GlobalPosition = st.GlobalPosition + new Vector3(0, 0, 1.5f);
                    await ToSignal(GetTree().CreateTimer(0.4), SceneTreeTimer.SignalName.Timeout);
                    _game!.Loot.RequestCraft(rid);
                }
            };
        if (Has("--trade-bot"))
            GetTree().CreateTimer(3).Timeout += async () =>
            {
                if (_game == null) return;
                var me = _game.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());
                var other = _game.Players.GetChildren().OfType<Player>().FirstOrDefault(p => p != me);
                if (me == null || other == null) return;
                me.GlobalPosition = Multiplayer.IsServer() ? new Vector3(0, 0, 8) : new Vector3(1.5f, 0, 8);
                await ToSignal(GetTree().CreateTimer(Multiplayer.IsServer() ? 0.5 : 1.2),
                    SceneTreeTimer.SignalName.Timeout);
                _game.Trade.DebugAsk(other.PeerId); // host asks first, client's ask accepts
                for (var i = 0; i < 100 && !_game.Trade.IsOpen; i++)
                    await ToSignal(GetTree().CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);
                var first =
                    (_game.Loot.Bags.GetValueOrDefault(Multiplayer.GetUniqueId()) ?? new()).Keys.FirstOrDefault();
                if (first != null) _game.Trade.Offer(first, 1);
                await ToSignal(GetTree().CreateTimer(1), SceneTreeTimer.SignalName.Timeout);
                _game.Trade.DebugConfirm();
            };
        if (Has("--down-me"))
            GetTree().CreateTimer(3).Timeout += () =>
            {
                if (Multiplayer.IsServer()) _game?.HurtPlayer(1, 9999);
            };
        if (Has("--revive-host"))
            GetTree().CreateTimer(4.5).Timeout += () =>
            {
                var me = _game?.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());
                var host = _game?.Players.GetNodeOrNull<Player>("1");
                if (me == null || host == null) return;
                me.GlobalPosition = host.GlobalPosition + new Vector3(1, 0, 0);
                GetTree().CreateTimer(0.3).Timeout += () => _game!.RequestRevive(1);
            };
        if (Has("--wedding")) // screenshots: the ceremony with a villager (--wedding iris), without marrying anyone
            GetTree().CreateTimer(Arg("--wedding-at", "1.5").ToFloat()).Timeout += () =>
            {
                if (_game == null || !Multiplayer.IsServer()) return;
                var npc = Story.Data.Npc(Arg("--wedding", "iris"));
                _game.Wedding.Start(1, 0, npc.Id, L.Msg("Marry_NpcMarried", _game.Roster[1].Name, npc.Name));
            };
        if (Has("--emote"))
            GetTree().CreateTimer(2.5).Timeout += () => _game?.SendEmote(1);
        if (Has("--furnish"))
            GetTree().CreateTimer(2).Timeout += () =>
            {
                if (Multiplayer.IsServer()) _game?.Home.DebugFurnish();
            };
        if (Has("--duel-bot"))
            GetTree().CreateTimer(3).Timeout += async () =>
            {
                if (_game == null) return;
                var me = _game.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());
                var other = _game.Players.GetChildren().OfType<Player>().FirstOrDefault(p => p != me);
                if (me == null || other == null) return;
                me.GlobalPosition = Multiplayer.IsServer() ? new Vector3(0, 0, 8) : new Vector3(1.2f, 0, 8);
                await ToSignal(GetTree().CreateTimer(Multiplayer.IsServer() ? 0.5 : 1.2),
                    SceneTreeTimer.SignalName.Timeout);
                _game.Duel.RequestDuel(other.PeerId);
                for (var i = 0; i < 80 && IsInstanceValid(this); i++)
                {
                    await ToSignal(GetTree().CreateTimer(0.5), SceneTreeTimer.SignalName.Timeout);
                    if (!_game.Duel.InDuel(Multiplayer.GetUniqueId())) continue;
                    var d = other.GlobalPosition - me.GlobalPosition;
                    d.Y = 0;
                    _game.Slimes.RequestAttack(d.Normalized());
                }
            };
        if (Has("--settings") || Has("--controls"))
            GetTree().CreateTimer(1).Timeout += () =>
            {
                OpenSettings(_game != null);
                if (Has("--controls")) _settings!.ShowControls();
            };
        if (Has("--endings"))
            GetTree().CreateTimer(1).Timeout += OpenEndings;
        if (Has("--claim"))
            GetTree().CreateTimer(Arg("--claim-at", "3").ToFloat()).Timeout += () =>
            {
                var me = _game?.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());
                if (me == null || _game!.Houses.Plot(Arg("--claim", "0").ToInt()) is not { } plot)
                    return;
                me.GlobalPosition = plot.SignPos + new Vector3(0, 0, 0.5f);
                GetTree().CreateTimer(0.3).Timeout += () =>
                {
                    _game.Houses.RequestClaim(plot.Index);
                    if (Has("--paint"))
                        GetTree().CreateTimer(0.5).Timeout += () =>
                        {
                            var c = System.Array.ConvertAll(Arg("--paint", "6,0,4,0").Split(','), int.Parse);
                            _game.Houses.RequestPaint(new HouseStyle("", c[0], c[1], c[2], c[3] == 1));
                        };
                };
            };
        if (Has("--enter"))
            GetTree().CreateTimer(Arg("--enter-at", "5").ToFloat()).Timeout += () =>
            {
                if (_game?.Houses.Mine is not { } mine)
                    return;
                for (var i = 0; i < Arg("--expand", "0").ToInt(); i++)
                    _game.Houses.RequestExpand();
                GetTree().CreateTimer(0.5).Timeout += () =>
                {
                    _game.Houses.Enter(mine);
                    if (Has("--upstairs")) GetTree().CreateTimer(0.5).Timeout += () => _game.Houses.Climb(mine, true);
                };
            };
        if (Has("--decorate"))
            GetTree().CreateTimer(Arg("--decorate-at", "6").ToFloat()).Timeout += async () =>
            {
                if (_game == null)
                    return;
                _game.Decorator.Toggle();
                foreach (var off in new[]
                         {
                             new Vector3(-2.5f, 0, -1.5f), new Vector3(2.5f, 0, -1.5f), new Vector3(0, 0, -1),
                             new Vector3(-2, 0, 1)
                         })
                {
                    _game.Decorator.DebugPlace(off);
                    await ToSignal(GetTree().CreateTimer(0.3), SceneTreeTimer.SignalName.Timeout);
                }
            };
        if (Has("--gather"))
            GetTree().CreateTimer(2.5).Timeout += async () =>
            {
                // debug bot: visit the nearest trees/rocks/crystals one by one and gather each twice (second time is on cooldown)
                var me = _game?.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());
                if (me == null)
                    return;
                var spots = new[] { "tree", "rock", "crystal" }
                    .SelectMany(g => GetTree().GetNodesInGroup(g).OfType<Node3D>().Take(3)).ToList();
                foreach (var s in spots)
                    for (var k = 0; k < 2; k++)
                    {
                        me.GlobalPosition = s.GlobalPosition + new Vector3(1.2f, 0, 0);
                        await ToSignal(GetTree().CreateTimer(0.3),
                        SceneTreeTimer.SignalName.Timeout);
                        _game!.Gathering.Request(s);
                    }
            };
        // --visit: walk into someone else's house and try to take a piece of their furniture (should be refused)
        if (Has("--visit"))
            GetTree().CreateTimer(Arg("--visit-at", "8").ToFloat()).Timeout += () =>
            {
                if (_game == null)
                    return;
                var other = _game.Houses.Styles.Keys.FirstOrDefault(k => k != _game.Houses.Mine, -1);
                if (other < 0)
                    return;
                _game.Houses.Enter(other);
                GetTree().CreateTimer(0.5).Timeout += () =>
                {
                    var at = Houses.RoomOrigin(other) + new Vector3(-2.5f, 0, -1.5f);
                    GD.Print(
                        $"visit: trying to take {(_game.Home.NearestPiece(at) is { } p ? _game.Home.NameOf(p) : "nothing")}");
                    if (_game.Home.NearestPiece(at) is { } piece)
                        _game.Home.RequestPickUp(piece);
                    _game.Decorator.Toggle(); // not my house: must refuse
                };
            };
        if (Has("--propose"))
            GetTree().CreateTimer(Arg("--propose-at", "6").ToFloat()).Timeout += () =>
            {
                var me = _game?.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());
                var other = _game?.Players.GetChildren().OfType<Player>().FirstOrDefault(p => p != me);
                if (me == null || other == null) return;
                me.GlobalPosition = other.GlobalPosition + new Vector3(1.2f, 0, 0);
                GetTree().CreateTimer(0.4).Timeout += () => _game!.Loot.RequestUse("bouquet");
                GetTree().CreateTimer(1.4).Timeout += () => _game!.Loot.RequestUse("pendant");
            };
        if (Has("--accept"))
            GetTree().CreateTimer(1).Timeout += async () =>
            {
                for (var i = 0; i < 100 && IsInstanceValid(this); i++)
                {
                    await ToSignal(GetTree().CreateTimer(0.2), SceneTreeTimer.SignalName.Timeout);
                    _game?.Marriage.Answer(true);
                }
            };
        if (Has("--arena-length")) Arena.Length = Arg("--arena-length", "90").ToFloat();
        if (Has("--snowball"))
            GetTree().CreateTimer(Arg("--snowball-at", "4").ToFloat()).Timeout += async () =>
            {
                // debug bot: start a round (host), then keep throwing at the nearest opponent
                if (_game == null) return;
                if (Multiplayer.IsServer()) _game.Arena.RequestStart();
                for (var i = 0; i < 200 && IsInstanceValid(this); i++)
                {
                    await ToSignal(GetTree().CreateTimer(0.45), SceneTreeTimer.SignalName.Timeout);
                    var me = _game.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());
                    if (me == null || !_game.Arena.InRound(me.PeerId)) continue;
                    var foe = _game.Players.GetChildren().OfType<Player>().FirstOrDefault(p =>
                        _game.Arena.Teams.GetValueOrDefault(p.PeerId, -1) is var t && t >= 0 &&
                        t != _game.Arena.Teams[me.PeerId]);
                    if (foe == null) continue;
                    var d = foe.GlobalPosition - me.GlobalPosition;
                    d.Y = 0;
                    if (d.Length() > 6) me.AutoMove = d.Normalized();
                    else me.AutoMove = Vector3.Zero;
                    _game.Slimes.RequestAttack(d.Normalized());
                }
            };
        if (Has("--bag"))
            GetTree().CreateTimer(2).Timeout += () =>
                Input.ParseInputEvent(new InputEventAction { Action = "inventory", Pressed = true });
        // --give a,b,c: host-only test items for the host's own bag (clients can't use it)
        if (Has("--give"))
            GetTree().CreateTimer(1).Timeout += () =>
            {
                if (_game != null && Multiplayer.IsServer())
                    foreach (var it in Arg("--give", "").Split(','))
                        _game.Loot.AddItem(1, it, 1);
            };
        if (Has("--talk"))
        {
            // --talk "npc:0,1;npc:0" --talk-at "2;15": conversations (choice numbers from 0) and when to start each
            var talks = Arg("--talk", "").Split(';');
            var times = Arg("--talk-at", "2").Split(';');
            for (var t = 0; t < talks.Length; t++)
            {
                var spec = talks[t].Split(':');
                var picks = spec.Length > 1 && spec[1] != ""
                    ? System.Array.ConvertAll(spec[1].Split(','), int.Parse)
                    : System.Array.Empty<int>();
                GetTree().CreateTimer(times[Mathf.Min(t, times.Length - 1)].ToFloat()).Timeout +=
                    () => _game?.Story.DebugTalk(spec[0], picks);
            }
        }

        // look for a new version in the background; a ready one is announced in-game and waits in the settings
        Updater.Changed += () =>
        {
            if (Updater.ReadyVersion is { } v && _game != null && !_updateAnnounced)
            {
                _updateAnnounced = true;
                _game.Chat.Add(L.T("Update_ReadyChat", v), Toon.Mint);
            }
        };
        GetTree().CreateTimer(3).Timeout += () => _ = Updater.CheckAsync();
        if (Has("--check-update")) // tests: check, download, then install and restart
            Updater.Changed += () =>
            {
                GD.Print($"update: version {Updater.CurrentVersion}, {Updater.Status}");
                if (Updater.ReadyVersion != null) RestartToUpdate();
            };
        if (Has("--quit-in"))
            GetTree().CreateTimer(Arg("--quit-in", "5").ToFloat()).Timeout += () =>
            {
                _game?.SaveNow();
                GetTree().Quit();
            };
        if (!Has("--shot"))
            return;
        await ToSignal(GetTree().CreateTimer(Arg("--shot-delay", "1.5").ToFloat()), SceneTreeTimer.SignalName.Timeout);
        foreach (var n in GetTree().GetNodesInGroup("players"))
            if (n is Player p)
                GD.Print($"pos {p.PlayerName}: {p.GlobalPosition.Snapped(Vector3.One * 0.1f)} rot {p.Chibi.RotationDegrees.Y:0}");
        GetViewport().GetTexture().GetImage().SavePng(Arg("--shot", "shot.png"));
        GetTree().Quit();
    }
}