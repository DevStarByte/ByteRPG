using System.Linq;
using Godot;

namespace ByteRPG;

/// One F key for everything nearby: NPCs first, then crafting stations, then fishing ponds. Also shows the prompt.
public partial class Interact : Node
{
    Game G => GetParent<Game>();

    CraftStation? NearStation(Vector3 at) => GetTree().GetNodesInGroup("station").OfType<CraftStation>()
        .Where(s => s.IsInsideTree() && s.GlobalPosition.DistanceTo(at) < CraftStation.Range).FirstOrDefault();

    Player? Me => G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());

    public override void _Process(double delta)
    {
        if (G.Story.InDialog || Me is not { } me) { G.Story.SetPrompt(""); return; }
        G.Story.SetPrompt(
            G.Fishing.Biting ? "!!! [F] Reel it in !!!" :
            G.Fishing.Waiting ? "Waiting for a bite..." :
            G.Story.NearestNpc(me.GlobalPosition) is { } npc ? $"[F] Talk to {Story.Data.Npc(npc).Name}" :
            NearStation(me.GlobalPosition) is { } st ? (G.Craft.IsOpen ? "" : $"[F] Use {st.Title}") :
            Fishing.NearestSpot(GetTree(), me.GlobalPosition) != null ? "[F] Fish" : "");
        if (G.Craft.IsOpen && NearStation(me.GlobalPosition) == null) G.Craft.Close(); // walked away
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!e.IsActionPressed("interact") || Chat.Typing || G.Story.InDialog || Me is not { } me) return;
        if (G.Fishing.Waiting || G.Fishing.Biting) G.Fishing.Press();
        else if (G.Craft.IsOpen) G.Craft.Close();
        else if (G.Story.NearestNpc(me.GlobalPosition) is { } npc) G.Story.RequestTalk(npc);
        else if (NearStation(me.GlobalPosition) is { } st) G.Craft.Open(st.Kind, st.Title);
        else if (Fishing.NearestSpot(GetTree(), me.GlobalPosition) != null) G.Fishing.Press();
        else return;
        GetViewport().SetInputAsHandled();
    }
}
