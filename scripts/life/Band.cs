using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Instruments (flute, drum and lute from the workbench): use one from the bag to play a little tune that everyone
/// nearby hears, and villagers close by bounce along. Two or more friends playing within a few seconds of each other
/// are a band: each villager listening gains a heart (once a day each). A tune near your sweetheart or spouse villager
/// is a serenade: a heart once a day. The host decides.
public partial class Band : Node
{
    public static readonly string[] Instruments = { "flute", "drum", "lute" };
    public const float Range = 8;        // who hears it
    public const double Together = 6;    // seconds: tunes this close together are one song
    readonly Dictionary<long, double> _played = new(); // host: when each player last played
    readonly HashSet<string> _heard = new();           // host: villagers who had a band heart today, "serenade|name"
    double _announceCd;
    Game G => GetParent<Game>();

    public static bool Is(string item) => Instruments.Contains(item);

    public override void _Ready()
    {
        if (Multiplayer.IsServer()) G.Sky.DayStarted += _ => _heard.Clear();
    }

    static double Now => Time.GetTicksMsec() / 1000.0;

    /// Host: called from Loot.Use with an instrument the player has.
    public void Play(long id, string item)
    {
        if (Now - _played.GetValueOrDefault(id, -99) < 2 || G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p ||
            !G.Roster.TryGetValue(id, out var r)) return;
        _played[id] = Now;
        Rpc(nameof(Played), id, item);
        var level = G.LevelOf(id);
        var band = G.Players.GetChildren().OfType<Player>().Where(o => Now - _played.GetValueOrDefault(o.PeerId, -99) < Together &&
            G.LevelOf(o.PeerId) == level && o.GlobalPosition.DistanceTo(p.GlobalPosition) < Range).Select(o => o.PlayerName).ToList();
        var listeners = G.Story.Npcs.Where(n => G.Story.Here(n.Key) && n.Value.Visible && n.Value.GlobalPosition.DistanceTo(p.GlobalPosition) < Range)
            .Select(n => n.Key).ToList();
        var changed = false;
        if (band.Count >= 2)
        {
            if (Now > _announceCd)
            {
                _announceCd = Now + 20;
                Rpc(nameof(BandPlays), string.Join(", ", band));
                GD.Print($"band: {string.Join(", ", band)}, {listeners.Count} listening");
            }

            foreach (var npc in listeners.Where(_heard.Add)) changed |= Heart(id, npc);
        }

        var partner = G.Marriage.SpouseOf(r.Name) ?? G.Marriage.SweetheartOf(r.Name);
        if (partner != null && Marriage.IsNpc(partner) && listeners.Contains(partner[Marriage.NpcMark.Length..]) && _heard.Add($"serenade|{r.Name}"))
        {
            var npc = partner[Marriage.NpcMark.Length..];
            changed |= Heart(id, npc);
            Rpc(nameof(Serenaded), npc, r.Name);
            GD.Print($"serenade: {r.Name} to {npc}");
        }

        if (changed) G.Story.PushVars();
    }

    bool Heart(long id, string npc)
    {
        var before = Villagers.Hearts(G.Story.Vars, npc);
        var after = Mathf.Min(before + 1, Villagers.Cap(G.Story.Vars, npc));
        if (after == before) return false;
        G.Story.Vars[$"hearts_{npc}"] = after;
        G.Mail.HeartsChanged(id, npc, before, after);
        GD.Print($"band: {npc} hearts {after}");
        return true;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Played(long id, string item)
    {
        if (G.Players.GetNodeOrNull<Player>(id.ToString()) is not { } p) return;
        p.Chibi.Hop();
        Audio.PlayAt(p.GlobalPosition, item);
        var color = ItemDef.Get(item)?.Color ?? Toon.Pink;
        for (var i = 0; i < 3; i++)
        {
            var side = new Vector3((i - 1) * 0.35f, 0, 0);
            GetTree().CreateTimer(i * 0.35).Timeout += () =>
            {
                if (IsInstanceValid(p)) Fx.Number(G, p.GlobalPosition + Vector3.Up * 1.9f + side, "~", color.Lightened(0.2f));
            };
        }

        foreach (var spot in G.Story.Npcs.Values.OfType<NpcSpot>().Where(s => s.Visible && s.GlobalPosition.DistanceTo(p.GlobalPosition) < Range))
            spot.Hop();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void BandPlays(string names)
    {
        G.Chat.Add(L.T("Band_Together", names), Toon.Lilac.Darkened(0.1f));
        Audio.Play("sparkle");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Serenaded(string npc, string from)
    {
        G.Chat.Add(L.T("Band_Serenade", from, Story.Data.Npc(npc).Name), Toon.Pink);
        if (!G.Story.Npcs.TryGetValue(npc, out var spot)) return;
        Fx.Number(G, spot.GlobalPosition + Vector3.Up * 2.2f, "<3", Toon.Pink);
        Audio.PlayAt(spot.GlobalPosition, "gift", -4);
    }
}
