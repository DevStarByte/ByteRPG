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
        .FirstOrDefault(p =>
            p != me && G.Downed.Contains(p.PeerId) &&
            p.GlobalPosition.DistanceTo(me.GlobalPosition) < Game.ReviveRange
        );

    Player? Me => G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());

    public override void _Process(double delta)
    {
        if (G.Story.InDialog || G.Decorator.Active || Me is not { } me)
        {
            G.Story.SetPrompt("");
            return;
        }

        G.Story.SetPrompt(
            G.Fishing.Biting
            ? L.T("Prompt_Reel")
            : G.Fishing.Waiting
            ? L.T("Prompt_WaitBite")
            : G.Downed.Contains(Multiplayer.GetUniqueId())
            ? L.T("Prompt_Down")
            : DownedFriend(me) is { } f
            ? L.T("Prompt_Revive", f.PlayerName)
            : G.Story.NearestNpc(me.GlobalPosition) is { } npc
            ? L.T("Prompt_Talk", Story.Data.Npc(npc).Name)
            : Arena.SignNear(GetTree(), me.GlobalPosition) != null
            ? (G.Arena.Active ? L.T("Prompt_ArenaBusy") : L.T("Prompt_ArenaStart"))
            : G.Houses.ExitNear(me.GlobalPosition) is not null
            ? L.T("Prompt_Outside")
            : G.Houses.StairsNear(me.GlobalPosition) is { } st0
            ? (st0.Up ? L.T("Prompt_Upstairs") : L.T("Prompt_Downstairs"))
            : G.Houses.DoorNear(me.GlobalPosition) is { } door
            ? L.T("Prompt_EnterHouse", G.Houses.Styles[door].Owner)
            : G.Houses.SignNear(me.GlobalPosition) is { } plot
            ? (G.HouseUi.IsOpen ? "" : G.Houses.Prompt(plot))
            : Beds.Bedtime(G.Sky.Time) && Beds.Near(GetTree(), me.GlobalPosition) != null
            ? L.T("Prompt_Sleep")
            : G.Home.NearestPiece(me.GlobalPosition) is { } piece
            ? L.T("Prompt_PickUp", G.Home.NameOf(piece))
            : Shop.Near(GetTree(), "shop", me.GlobalPosition) != null
            ? (G.Store.IsOpen ? "" : L.T("Prompt_Shop"))
            : Shop.Near(GetTree(), "sell_crate", me.GlobalPosition) != null
            ? (G.Store.IsOpen ? "" : L.T("Prompt_SellCrate"))
            : Shop.Near(GetTree(), "museum", me.GlobalPosition) != null
            ? (G.MuseumUi.IsOpen
            ? ""
            : L.T("Prompt_Collection"))
            : NearStation(me.GlobalPosition) is { } st
            ? (G.Craft.IsOpen ? "" : L.T("Prompt_Use", st.Title))
            : G.Farm.TileNear(me.GlobalPosition) is { } tile
            ? G.Farm.Prompt(tile.Key)
            : Fishing.NearestSpot(GetTree(), me.GlobalPosition) != null
            ? L.T("Prompt_Fish")
            : G.Gathering.Near(me.GlobalPosition) is { } g 
            ? L.T("Prompt_Gather", L.T(g.Verb))
            : ""
        );
        if (G.Craft.IsOpen && NearStation(me.GlobalPosition) == null)
            G.Craft.Close(); // walked away
        if (G.HouseUi.IsOpen && G.Houses.SignNear(me.GlobalPosition) == null)
            G.HouseUi.Close();
        if (G.Store.IsOpen && Shop.Near(GetTree(), G.Store.Mode == "shop" ? "shop" : "sell_crate", me.GlobalPosition) == null)
            G.Store.Close();
        if (G.MuseumUi.IsOpen && Shop.Near(GetTree(), "museum", me.GlobalPosition) == null)
            G.MuseumUi.Close();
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

        if (!e.IsActionPressed("interact") || Chat.Typing || G.Story.InDialog || G.Decorator.Active || Me is not { } me)
            return;
        if (G.Fishing.Waiting || G.Fishing.Biting)
            G.Fishing.Press();
        else if (G.Downed.Contains(Multiplayer.GetUniqueId()))
            return;
        else if (DownedFriend(me) is { } f)
            G.RequestRevive(f.PeerId);
        else if (G.Craft.IsOpen)
            G.Craft.Close();
        else if (G.Store.IsOpen)
            G.Store.Close();
        else if (G.MuseumUi.IsOpen)
            G.MuseumUi.Close();
        else if (G.Story.NearestNpc(me.GlobalPosition) is { } npc)
            G.Story.RequestTalk(npc);
        else if (G.HouseUi.IsOpen)
            G.HouseUi.Close();
        else if (Arena.SignNear(GetTree(), me.GlobalPosition) != null)
            if (!G.Arena.Active)
                G.Arena.RequestStart();
        else if (G.Houses.ExitNear(me.GlobalPosition) is { } exitPlot)
            G.Houses.Leave(exitPlot);
        else if (G.Houses.StairsNear(me.GlobalPosition) is { } stairs)
            G.Houses.Climb(stairs.Plot, stairs.Up);
        else if (G.Houses.DoorNear(me.GlobalPosition) is { } doorPlot)
            G.Houses.Enter(doorPlot);
        else if (G.Houses.SignNear(me.GlobalPosition) is { } plot)
        {
            if (!G.Houses.Styles.TryGetValue(plot.Index, out var s))
                if (G.Houses.Mine == null)
                    G.Houses.RequestClaim(plot.Index);
            else if (plot.Index == G.Houses.Mine)
                G.HouseUi.Open(s);
        }
        else if (Beds.Bedtime(G.Sky.Time) && Beds.Near(GetTree(), me.GlobalPosition) != null)
            G.Sky.RequestSleep();
        else if (G.Home.NearestPiece(me.GlobalPosition) is { } piece)
            G.Home.RequestPickUp(piece);
        else if (Shop.Near(GetTree(), "shop", me.GlobalPosition) != null)
            G.Store.Open("shop");
        else if (Shop.Near(GetTree(), "sell_crate", me.GlobalPosition) != null)
            G.Store.Open("crate");
        else if (Shop.Near(GetTree(), "museum", me.GlobalPosition) != null)
            G.MuseumUi.Open();
        else if (NearStation(me.GlobalPosition) is { } st)
            G.Craft.Open(st.Kind, st.Title);
        else if (G.Farm.TileNear(me.GlobalPosition) is { } tile)
            G.Farm.Request(tile.Key);
        else if (Fishing.NearestSpot(GetTree(), me.GlobalPosition) != null)
            G.Fishing.Press();
        else if (G.Gathering.Near(me.GlobalPosition) is { } g)
            G.Gathering.Request(g.Node);
        else
            return;

        GetViewport().SetInputAsHandled();
    }
}
