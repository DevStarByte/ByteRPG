using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// The Mine below the Crystal Cave. Every floor is the same level scene (scenes/levels/Mine.tscn), laid out by MineFloor
/// from the floor number, so every peer builds the same floor. Break ore rocks (a better pickaxe for iron and gold),
/// take the ladder down; slimes get tougher the deeper you go. Every 5th floor is a checkpoint: the cave portal
/// brings you back there. The floor travels with Game.Travel; the deepest floor is story var mine_deepest.
/// Everyone down the mine is on the same floor: the cave portal joins them, and the ladder takes them all.
public partial class Mine : Node
{
    public const string Path = "res://scenes/levels/Mine.tscn";
    public const float Reach = 1.8f;

    /// Everyone: the floor of the mine level that is loaded (set by Game.Travel).
    public int Floor = 1;

    readonly HashSet<int> _mined = new(); // host: ore rocks broken on this visit to the floor
    readonly RandomNumberGenerator _rng = new();
    Game G => GetParent<Game>();

    /// Where the cave portal brings you: the last checkpoint reached (1, 5, 10, ...).
    public int Checkpoint => Mathf.Max(1, G.Story.Vars.GetValueOrDefault("mine_deepest") / 5 * 5);

    /// Ore on a floor: deeper floors have iron (from 5) and gold (from 10).
    public static (string Item, int Tier) OreFor(int floor, float roll)
    {
        var gold = floor >= 10 ? Mathf.Min(0.1f + 0.02f * (floor - 10), 0.35f) : 0;
        var iron = floor >= 5 ? 0.3f : 0;
        return roll < gold ? ("gold_ore", 2) : roll < gold + iron ? ("iron_ore", 1) : roll < 0.8f ? ("copper_ore", 0) : ("stone", 0);
    }

    /// Host: a floor was just loaded.
    public void Loaded()
    {
        _mined.Clear();
        G.Villagers.Did("mine");
        if (Floor > G.Story.Vars.GetValueOrDefault("mine_deepest"))
        {
            G.Story.Set("mine_deepest", Floor);
            G.Quests.OnFloor();
            if (Floor % 5 == 0) Rpc(nameof(Note), L.Msg("Mine_Checkpoint", Floor));
        }
    }

    public Node3D? OreNear(Vector3 at) => GetTree().GetNodesInGroup("ore").OfType<Node3D>()
        .Where(n => n.IsInsideTree() && n.Visible && (n.GlobalPosition with { Y = at.Y }).DistanceTo(at) < Reach)
        .OrderBy(n => n.GlobalPosition.DistanceTo(at)).FirstOrDefault();

    public static Node3D? LadderNear(SceneTree tree, Vector3 at) => Shop.Near(tree, "ladder", at);

    public string OrePrompt(Node3D ore)
    {
        var item = (string)ore.GetMeta("item");
        return (int)ore.GetMeta("tier") > Tools.Pick(G.Loot, Multiplayer.GetUniqueId())
            ? L.T("Mine_NeedPick", ItemDef.Get(item)?.Name)
            : L.T("Prompt_Mine", ItemDef.Get(item)?.Name);
    }

    public void RequestMine(Node3D ore) => RpcId(1, nameof(Break), (int)ore.GetMeta("i"));

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Break(int i)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        var ore = GetTree().GetNodesInGroup("ore").OfType<Node3D>().FirstOrDefault(n => n.IsInsideTree() && (int)n.GetMeta("i") == i);
        if (ore == null || _mined.Contains(i) || G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p ||
            (ore.GlobalPosition with { Y = 0 }).DistanceTo(p.GlobalPosition with { Y = 0 }) > Reach + 1) return;
        var (item, tier) = ((string)ore.GetMeta("item"), (int)ore.GetMeta("tier"));
        if (tier > Tools.Pick(G.Loot, id)) return;
        _mined.Add(i);
        var n = _rng.RandiRange(1, 2) + (_rng.Randf() < 0.04f * G.Pets.Skill(id, Skills.Gathering) ? 1 : 0)
                + (G.Pets.Has(id, "miner") ? 1 : 0) + (G.Pets.Has(id, "prospector") && _rng.Randf() < 0.25f ? 1 : 0);
        G.Loot.AddItem(id, item, n);
        G.Pets.Count(id, "mine");
        G.GiveXp(p.GlobalPosition, 1 + tier);
        Rpc(nameof(Broken), i, item, n);
        GD.Print($"mined {item} x{n} on floor {Floor}");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Broken(int i, string item, int n)
    {
        if (GetTree().GetNodesInGroup("ore").OfType<Node3D>().FirstOrDefault(o => o.IsInsideTree() && (int)o.GetMeta("i") == i) is not { } ore) return;
        Fx.Stars(G, ore.GlobalPosition + Vector3.Up * 0.5f, ItemDef.Get(item)?.Color ?? Toon.Butter);
        Fx.Number(G, ore.GlobalPosition + Vector3.Up * 1.4f, $"+{ItemDef.Get(item)?.Name} x{n}", Toon.Butter);
        Audio.PlayAt(ore.GlobalPosition, "crack");
        G.NearestPlayer(ore.GlobalPosition)?.Chibi.Swing();
        ore.Visible = false;
        foreach (var body in ore.FindChildren("*", "StaticBody3D", true, false).OfType<StaticBody3D>())
            body.CollisionLayer = 0; // walk through the rubble
    }

    public void RequestDescend() => RpcId(1, nameof(Descend));

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Descend()
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        if (G.LevelOf(id) != Path || G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p || LadderNear(GetTree(), p.GlobalPosition) == null) return;
        G.TravelTo(Path, Floor + 1);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Note(string text) => G.Chat.Add(text, Toon.Butter);
}
