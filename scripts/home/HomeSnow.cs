using System.Linq;
using Godot;

namespace Bytebloom;

/// Snowmen players build: in winter, F on open snow outdoors rolls one into your bag, and you put it down with the
/// decorating mode (B) like any yard piece (saved, synced, picked up again). They all melt when spring comes.
public partial class Home
{
    public const string Snowman = "snowman";
    public const int SnowmenEach = 3; // placed ones per player, so the town doesn't fill up

    public void RequestRollSnow() => RpcId(1, nameof(RollSnow));

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void RollSnow()
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        if (G.Sky.Season != 3 || G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p || !G.Roster.TryGetValue(id, out var r) ||
            G.World.LevelNode(G.LevelOf(id)) is not { Indoor: false } || G.Sky.InRoom(p.GlobalPosition)) return;
        if (G.Loot.Count(id, Snowman) > 0)
        {
            RpcId(id, nameof(Note), L.Msg("Snow_HaveOne"));
            GD.Print($"snowman refused: {r.Name} has one");
            return;
        }
        if (_pieces.Values.Count(x => x.Item == Snowman && x.Placer == r.Name) >= SnowmenEach)
        {
            RpcId(id, nameof(Note), L.Msg("Snow_Plenty", SnowmenEach));
            GD.Print($"snowman refused: {r.Name} has {SnowmenEach} out");
            return;
        }
        G.Loot.AddItem(id, Snowman, 1);
        RpcId(id, nameof(Note), L.Msg("Snow_Rolled"));
        GD.Print($"snowman rolled by {r.Name}");
    }

    /// Host, mornings: a new season that isn't winter melts every snowman, placed or in a bag.
    /// shortcut: only bags of players online now melt; a farmhand who comes back in spring keeps one they can't place.
    void Melt(bool seasonChanged)
    {
        if (!seasonChanged || G.Sky.Season == 3) return;
        foreach (var x in _pieces.Values.Where(x => x.Item == Snowman).ToList())
        {
            _pieces.Remove(x.Id);
            Rpc(nameof(Removed), x.Id);
        }
        foreach (var id in G.Roster.Keys)
            if (G.Loot.Count(id, Snowman) is var n and > 0) G.Loot.AddItem(id, Snowman, -n);
    }
}
