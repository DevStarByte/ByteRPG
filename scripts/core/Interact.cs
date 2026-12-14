using System.Linq;
using Godot;

namespace ByteRPG;

/// One F key for everything nearby: NPCs first, then crafting stations, then fishing ponds. Also shows the prompt.
public partial class Interact : Node
{
    Game G => GetParent<Game>();

    CraftStation? NearStation(Vector3 at) => GetTree().GetNodesInGroup("station").OfType<CraftStation>()
        .Where(s => s.IsInsideTree() && s.GlobalPosition.DistanceTo(at) < CraftStation.Range).FirstOrDefault();

    Player? DownedFriend(Player me) => G.Players.GetChildren().OfType<Player>()
        .FirstOrDefault(p => p != me && G.Downed.Contains(p.PeerId) && p.GlobalPosition.DistanceTo(me.GlobalPosition) < Game.ReviveRange);

    Player? Me => G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());

    public override void _Process(double delta)
    {
        if (G.Story.InDialog || Me is not { } me) { G.Story.SetPrompt(""); return; }
        G.Story.SetPrompt(
            G.Fishing.Biting ? "!!! [F] Reel it in !!!" :
            G.Fishing.Waiting ? "Waiting for a bite..." :
            G.Downed.Contains(Multiplayer.GetUniqueId()) ? "You're down... wait for a friend" :
            DownedFriend(me) is { } f ? $"[F] Revive {f.PlayerName}" :
            G.Story.NearestNpc(me.GlobalPosition) is { } npc ? $"[F] Talk to {Story.Data.Npc(npc).Name}" :
            G.Home.NearestPiece(me.GlobalPosition) is { } piece ? $"[F] Pick up {G.Home.NameOf(piece)}" :
            NearStation(me.GlobalPosition) is { } st ? (G.Craft.IsOpen ? "" : $"[F] Use {st.Title}") :
            Fishing.NearestSpot(GetTree(), me.GlobalPosition) != null ? "[F] Fish" : "");
        if (G.Craft.IsOpen && NearStation(me.GlobalPosition) == null) G.Craft.Close(); // walked away
    }

    double _emoteCd;

    public override void _UnhandledInput(InputEvent e)
    {
        for (var n = 0; n < 4; n++)
            if (e.IsActionPressed($"emote_{n}") && !Chat.Typing && Time.GetTicksMsec() / 1000.0 > _emoteCd)
            {
                _emoteCd = Time.GetTicksMsec() / 1000.0 + 1;
                G.SendEmote(n);
                return;
            }
        if (!e.IsActionPressed("interact") || Chat.Typing || G.Story.InDialog || Me is not { } me) return;
        if (G.Fishing.Waiting || G.Fishing.Biting) G.Fishing.Press();
        else if (G.Downed.Contains(Multiplayer.GetUniqueId())) return;
        else if (DownedFriend(me) is { } f) G.RequestRevive(f.PeerId);
        else if (G.Craft.IsOpen) G.Craft.Close();
        else if (G.Story.NearestNpc(me.GlobalPosition) is { } npc) G.Story.RequestTalk(npc);
        else if (G.Home.NearestPiece(me.GlobalPosition) is { } piece) G.Home.RequestPickUp(piece);
        else if (NearStation(me.GlobalPosition) is { } st) G.Craft.Open(st.Kind, st.Title);
        else if (Fishing.NearestSpot(GetTree(), me.GlobalPosition) != null) G.Fishing.Press();
        else return;
        GetViewport().SetInputAsHandled();
    }
}
