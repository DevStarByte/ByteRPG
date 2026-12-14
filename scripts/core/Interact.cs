using Godot;

namespace ByteRPG;

/// One F key for everything nearby: NPCs first, then crafting stations, then fishing ponds. Also shows the prompt.
public partial class Interact : Node
{
    Game G => GetParent<Game>();

    Player? Me => G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());

    public override void _Process(double delta)
    {
        if (G.Story.InDialog || Me is not { } me) { G.Story.SetPrompt(""); return; }
        G.Story.SetPrompt(
            G.Fishing.Biting ? "!!! [F] Reel it in !!!" :
            G.Fishing.Waiting ? "Waiting for a bite..." :
            G.Story.NearestNpc(me.GlobalPosition) is { } npc ? $"[F] Talk to {Story.Data.Npc(npc).Name}" :
            Fishing.NearestSpot(GetTree(), me.GlobalPosition) != null ? "[F] Fish" : "");
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!e.IsActionPressed("interact") || Chat.Typing || G.Story.InDialog || Me is not { } me) return;
        if (G.Fishing.Waiting || G.Fishing.Biting) G.Fishing.Press();
        else if (G.Story.NearestNpc(me.GlobalPosition) is { } npc) G.Story.RequestTalk(npc);
        else if (Fishing.NearestSpot(GetTree(), me.GlobalPosition) != null) G.Fishing.Press();
        else return;
        GetViewport().SetInputAsHandled();
    }
}
