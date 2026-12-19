using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Fishing: cast, wait for the host to say a fish bites, press F again in time to hook it, then reel it in with the
/// FishFight minigame. The host rolls the catch at the bite, checks the hook timing and that the fight took a
/// believable time, and hands out the fish.
public partial class Fishing : Node
{
    public const double Window = 1.1; // seconds to react after a bite
    const double MinFight = 1.2; // a fight can't be won faster than this
    readonly Dictionary<long, double> _bites = new(); // host: when each player's fish bites
    readonly Dictionary<long, (string Item, double Start)> _fights = new(); // host: hooked fish being reeled in
    readonly RandomNumberGenerator _rng = new();
    readonly FishFight _fight = new() { Name = "FishFight" };
    public bool Waiting, Biting;
    public bool Fighting => _fight.Active;
    bool _wasFighting;

    /// How hard each catch fights, 0..1 (anything not listed: 0.4).
    static readonly Dictionary<string, float> Difficulty = new()
    {
        ["boot"] = 0.1f, ["fish"] = 0.3f, ["carp"] = 0.35f, ["sunfish"] = 0.4f, ["icefish"] = 0.5f, ["trout"] = 0.55f,
        ["salmon"] = 0.6f, ["catfish"] = 0.65f, ["koi"] = 0.8f, ["golden_fish"] = 0.9f,
        ["sardine"] = 0.3f, ["crab"] = 0.45f, ["pufferfish"] = 0.6f, ["octopus"] = 0.7f, ["swordfish"] = 0.85f, ["starfin"] = 0.95f,
    };

    /// The local chibi holds a rod while fishing (see Chibi.Angling); Player sends it to the others with the pose.
    /// Walking away from the pond (out of FishingSpot.Range) stops fishing, at any stage.
    public override void _Process(double delta)
    {
        if (P(Multiplayer.GetUniqueId()) is not { } p) return;
        if ((Waiting || Biting || Fighting) && NearestSpot(GetTree(), p.GlobalPosition) == null)
        {
            Waiting = Biting = _wasFighting = false;
            _fight.Stop();
            RpcId(1, nameof(Cancel));
            G.Chat.Add(L.T("Fish_Left"), Toon.Ink.Lightened(0.5f));
            GD.Print("fishing: left the pond");
        }
        p.Chibi.Angling = Fighting ? 3 : Biting ? 2 : Waiting ? 1 : 0;
    }

    /// Host: the player left the pond; no bite comes and a hooked fish is gone.
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Cancel()
    {
        if (!Multiplayer.IsServer()) return;
        var id = Sender();
        _bites.Remove(id);
        _fights.Remove(id);
    }

    public override void _Ready()
    {
        AddChild(_fight);
        _fight.Done = won => RpcId(1, nameof(Land), won);
    }

    /// What can bite: item, seasons (bit 0 = spring .. bit 3 = winter), when (0 any, 1 day, 2 night), weight,
    /// and where (0 anywhere, 1 ponds, 2 the sea at Sunny Shore, which is open in summer, 3 the pond in Lantern Vale,
    /// which also has every pond fish).
    public static readonly (string Item, int Seasons, int When, float Weight, int Water)[] Catches =
    {
        ("fish", 0b1111, 0, 30, 0), ("boot", 0b1111, 0, 10, 0), ("golden_fish", 0b1111, 0, 6, 0),
        ("carp", 0b0011, 0, 22, 1), ("koi", 0b0001, 1, 6, 1), ("sunfish", 0b0010, 1, 18, 1), ("catfish", 0b1111, 2, 14, 1),
        ("salmon", 0b0100, 0, 22, 1), ("trout", 0b1100, 0, 18, 1), ("icefish", 0b1000, 0, 24, 1),
        ("sardine", 0b0010, 0, 26, 2), ("crab", 0b0010, 0, 16, 2), ("pufferfish", 0b0010, 1, 10, 2), ("octopus", 0b0010, 2, 10, 2),
        ("swordfish", 0b0010, 1, 4, 2), ("starfin", 0b1111, 2, 8, 3),
    };

    static bool Night(double time) => time < 0.25 || time > 0.8;

    /// Host: roll a catch for this season, time of day and water. Luck makes the rare fish (golden, koi, swordfish) likelier.
    string Catch(int season, double time, float luck, int water)
    {
        var can = Catches.Where(c => (c.Seasons >> season & 1) == 1 && (c.When == 0 || (c.When == 2) == Night(time)) &&
                                     (c.Water == 0 || c.Water == water || water == 3 && c.Water == 1))
            .Select(c => (c.Item, Weight: c.Item is "golden_fish" or "koi" or "swordfish" or "starfin" ? c.Weight * luck : c.Weight)).ToList();
        var r = _rng.Randf() * can.Sum(c => c.Weight);
        foreach (var c in can) if ((r -= c.Weight) <= 0) return c.Item;
        return "fish";
    }
    Game G => GetParent<Game>();
    static double Now => Time.GetTicksMsec() / 1000.0;

    public static Node3D? NearestSpot(SceneTree tree, Vector3 from) =>
        tree.GetNodesInGroup("fishing_spot").OfType<Node3D>().Where(s => s.IsInsideTree() && s.GlobalPosition.DistanceTo(from) < FishingSpot.Range).FirstOrDefault();

    /// Local: F pressed while fishing or next to a pond.
    public void Press()
    {
        if (Fighting) return; // the minigame reads the held button itself
        if (Biting) RpcId(1, nameof(Reel));
        else if (!Waiting && P(Multiplayer.GetUniqueId()) is { } me && NearestSpot(GetTree(), me.GlobalPosition) is { } spot)
        {
            Waiting = true;
            Audio.Play("splash", -4);
            var d = spot.GlobalPosition - me.GlobalPosition; // turn to the water before casting
            me.Chibi.Rotation = new Vector3(0, Mathf.Atan2(-d.X, -d.Z), 0);
            me.Chibi.Swing();
            RpcId(1, nameof(Cast));
        }
    }

    long Sender() { var id = Multiplayer.GetRemoteSenderId(); return id == 0 ? 1 : id; }
    Player? P(long id) => G.Players.GetNodeOrNull<Player>(id.ToString());

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Cast()
    {
        if (!Multiplayer.IsServer()) return;
        var id = Sender();
        if (P(id) is not { } p || NearestSpot(GetTree(), p.GlobalPosition) == null) { RpcId(id, nameof(Result), ""); return; }
        var at = Now + _rng.RandfRange(1.5f, 4f);
        _bites[id] = at;
        GetTree().CreateTimer(at - Now).Timeout += () => { if (_bites.GetValueOrDefault(id) == at && G.Roster.ContainsKey(id)) RpcId(id, nameof(Bite)); };
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Bite()
    {
        Biting = true;
        if (P(Multiplayer.GetUniqueId()) is { } p) Fx.Number(G, p.GlobalPosition + Vector3.Up * 2, "!", Toon.Butter);
        Audio.Play("bite");
        Settings.Buzz(0.6f, 0.3f, 0.25f);
        GetTree().CreateTimer(Window + 1.0).Timeout += () => { if (Biting) { Biting = Waiting = false; G.Chat.Add(L.T("Fish_GotAway"), Toon.Ink.Lightened(0.5f)); } };
    }

    /// Host: F pressed after the bite. In time: the fish is hooked and the minigame starts on that player's screen.
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Reel()
    {
        if (!Multiplayer.IsServer()) return;
        var id = Sender();
        // fishing skill and the copper rod give more time to react, better luck and a bigger net
        var (skill, rod) = (G.Pets.Skill(id, Skills.Fishing), Tools.Rod(G.Loot, id));
        var steady = G.Pets.Has(id, "steady");
        var window = Window + 0.04 * skill + (rod ? 0.3 : 0) + (steady ? 0.3 : 0);
        var spot = P(id) is { } p ? NearestSpot(GetTree(), p.GlobalPosition) : null;
        var ok = _bites.Remove(id, out var at) && Now >= at && Now <= at + window && spot != null;
        if (!ok) { RpcId(id, nameof(Result), ""); return; }
        var water = spot!.IsInGroup("sea") ? 2 : G.World.At(spot.GlobalPosition) == Finds.Valley ? 3 : 1;
        var item = Catch(G.Sky.Season, G.Sky.Time, 1 + 0.1f * skill + (rod ? 1 : 0) + (G.Pets.Has(id, "lucky") ? 0.6f : 0), water);
        _fights[id] = (item, Now);
        GD.Print($"hooked {item} (water {water})");
        RpcId(id, nameof(Hooked), Difficulty.GetValueOrDefault(item, 0.4f), 0.24f + 0.012f * skill + (rod ? 0.06f : 0) + (steady ? 0.05f : 0));
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Hooked(float difficulty, float net)
    {
        Biting = false;
        _wasFighting = true;
        Audio.Play("splash", -2);
        _fight.Start(difficulty, net);
    }

    /// Host: the minigame ended on the player's screen.
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Land(bool won)
    {
        if (!Multiplayer.IsServer()) return;
        var id = Sender();
        if (!_fights.Remove(id, out var f)) return;
        var item = won && Now - f.Start >= MinFight ? f.Item : "";
        GD.Print($"fish fight {f.Item}: {(item != "" ? "landed" : "got away")}");
        if (item != "") { G.Loot.AddItem(id, item, G.Pets.Has(id, "netter") && _rng.Randf() < 0.2f ? 2 : 1); G.Pets.Count(id, "fish"); }
        RpcId(id, nameof(Result), item);
    }

    /// Host: a player left mid-fight.
    public void PeerLeft(long id) { _fights.Remove(id); _bites.Remove(id); }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Result(string item)
    {
        Waiting = Biting = false;
        _fight.Stop();
        if (item == "") { if (_wasFighting) G.Chat.Add(L.T("Fish_GotAway"), Toon.Ink.Lightened(0.5f)); _wasFighting = false; return; }
        _wasFighting = false;
        G.Chat.Add(L.T("Fish_Caught", ItemDef.Get(item)?.Name), Toon.Sky);
        Audio.Play("catch");
        P(Multiplayer.GetUniqueId())?.Chibi.Hop();
        GD.Print($"caught {item}");
        G.Villagers.Did("fish");
    }
}
