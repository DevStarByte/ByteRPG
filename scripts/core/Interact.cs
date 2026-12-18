using System.Linq;
using Godot;

namespace Bytebloom;

/// One F key for everything nearby: NPCs first, then houses, shops and boards, the mine, animals and things on the
/// ground, crafting stations, fields, ponds and trees. Also shows the prompt.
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
            G.Fishing.Fighting
            ? L.T("Prompt_Fight")
            : G.Fishing.Biting
            ? L.T("Prompt_Reel")
            : G.Fishing.Waiting
            ? L.T("Prompt_WaitBite")
            : G.Downed.Contains(Multiplayer.GetUniqueId())
            ? L.T("Prompt_Down")
            : G.Events.StarActive && G.World.Level is { Indoor: false }
            ? L.T("Prompt_Wish")
            : DownedFriend(me) is { } f
            ? L.T("Prompt_Revive", f.PlayerName)
            : G.Story.NearestNpc(me.GlobalPosition) is { } npc
            ? L.T("Prompt_Talk", Story.Data.Npc(npc).Name)
            : Arena.SignNear(GetTree(), me.GlobalPosition) != null
            ? (G.Arena.Active ? L.T("Prompt_ArenaBusy") : L.T("Prompt_ArenaStart"))
            : G.Houses.ExitNear(me.GlobalPosition) is not null || TownHouse.ExitNear(GetTree(), me.GlobalPosition) != null
            ? L.T("Prompt_Outside")
            : TownHouse.DoorNear(GetTree(), me.GlobalPosition, G) is { } vh
            ? L.T(vh.Open(G) ? "Prompt_EnterHouse" : "Prompt_Locked", vh.Names(G))
            : G.Houses.StairsNear(me.GlobalPosition) is { } st0
            ? (st0.Up ? L.T("Prompt_Upstairs") : L.T("Prompt_Downstairs"))
            : G.Houses.DoorNear(me.GlobalPosition) is { } door
            ? L.T("Prompt_EnterHouse", G.Houses.Styles[door].Owner)
            : G.Houses.SignNear(me.GlobalPosition) is { } plot
            ? (G.HouseUi.IsOpen ? "" : G.Houses.Prompt(plot))
            : me.Chibi.Rest != Resting.None
            ? L.T("Prompt_GetUp")
            : Beds.Bedtime(G.Sky.Time) && Beds.Near(GetTree(), me.GlobalPosition) != null
            ? L.T("Prompt_Sleep")
            : Beds.Near(GetTree(), me.GlobalPosition) != null
            ? L.T("Prompt_LieDown")
            : Resting.SeatNear(GetTree(), me.GlobalPosition) != null
            ? L.T("Prompt_Sit")
            : Hangout.FireNear(GetTree(), me.GlobalPosition) != null
            ? L.T("Prompt_Roast")
            : G.Home.TeapotNear(me.GlobalPosition) != null
            ? L.T("Prompt_Tea")
            : G.Home.TvNear(me.GlobalPosition) != null
            ? L.T("Prompt_Tv")
            : G.Home.KitchenNear(me.GlobalPosition) != null
            ? (G.Craft.IsOpen ? "" : L.T("Prompt_Use", L.T("Station_Kitchen")))
            : G.Home.TreeNear(me.GlobalPosition) is { } tree
            ? G.Home.TreePrompt(tree)
            : G.Home.NearestPiece(me.GlobalPosition) is { } piece
            ? (G.Home.IsChest(piece) ? (MenuOpen ? "" : L.T("Prompt_Chest")) : L.T("Prompt_PickUp", G.Home.NameOf(piece)))
            : Shop.Near(GetTree(), "shop", me.GlobalPosition) != null
            ? (G.Store.IsOpen ? "" : L.T("Prompt_Shop"))
            : Shop.Near(GetTree(), "sell_crate", me.GlobalPosition) != null
            ? (G.Store.IsOpen ? "" : L.T("Prompt_SellCrate"))
            : Shop.Near(GetTree(), "museum", me.GlobalPosition) != null
            ? (G.MuseumUi.IsOpen
            ? ""
            : L.T("Prompt_Collection"))
            : MenuOpen
            ? ""
            : G.Mine.OreNear(me.GlobalPosition) is { } ore
            ? G.Mine.OrePrompt(ore)
            : Mine.LadderNear(GetTree(), me.GlobalPosition) != null
            ? L.T("Prompt_Ladder", G.Mine.Floor + 1)
            : G.Animals.Near(me.GlobalPosition) is { } animal
            ? G.Animals.Prompt(animal)
            : Animals.GateNear(GetTree(), me.GlobalPosition) != null
            ? L.T("Prompt_Pen")
            : Requests.BoardNear(GetTree(), me.GlobalPosition) != null
            ? L.T("Prompt_Board")
            : Makers.Near(GetTree(), me.GlobalPosition) is { } maker
            ? G.Makers.Prompt(maker)
            : Projects.SiteNear(GetTree(), me.GlobalPosition, out var proj) != null
            ? L.T("Prompt_Project", L.T($"Project_{proj}"))
            : Mail.BoxNear(GetTree(), me.GlobalPosition) != null
            ? (G.Mail.Unread > 0 ? L.T("Prompt_MailN", G.Mail.Unread) : L.T("Prompt_Mail"))
            : Festivals.BoothNear(GetTree(), me.GlobalPosition) != null
            ? L.T("Prompt_Festival")
            : Events.CartNear(GetTree(), me.GlobalPosition) != null
            ? L.T("Prompt_Merchant")
            : G.Finds.Near(me.GlobalPosition) is { } find
            ? G.Finds.Prompt(find)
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
        if (G.Craft.IsOpen && NearStation(me.GlobalPosition) == null && G.Home.KitchenNear(me.GlobalPosition) == null)
            G.Craft.Close(); // walked away
        if (G.HouseUi.IsOpen && G.Houses.SignNear(me.GlobalPosition) == null)
            G.HouseUi.Close();
        if (G.Store.IsOpen && Shop.Near(GetTree(), G.Store.Mode is "shop" or "catalog" ? "shop" : "sell_crate", me.GlobalPosition) == null)
            G.Store.Close();
        if (G.MuseumUi.IsOpen && Shop.Near(GetTree(), "museum", me.GlobalPosition) == null)
            G.MuseumUi.Close();
        if (G.List.IsOpen && !G.List.Near())
            G.List.Close();
    }

    /// A small menu (board, mail, pen, ...) is open; the quest log doesn't count, it stays open while you play.
    bool MenuOpen => G.List.IsOpen && G.List.Id != "quests";

    double _emoteCd;

    /// The prop F was pressed at gives a little boing; null passes through, so it reads as the lookup it wraps.
    static Node3D? B(Node3D? n)
    {
        if (n != null) Fx.Boing(n);
        return n;
    }

    /// Esc / gamepad B closes the open window (decorating, a trade, a menu, the bag) before it opens the settings.
    bool CloseTop()
    {
        if (G.Decorator.Active) G.Decorator.Toggle();
        else if (G.Trade.IsOpen) G.Trade.Leave();
        else if (G.Craft.IsOpen) G.Craft.Close();
        else if (G.Store.IsOpen) G.Store.Close();
        else if (G.MuseumUi.IsOpen) G.MuseumUi.Close();
        else if (G.HouseUi.IsOpen) G.HouseUi.Close();
        else if (G.List.IsOpen) G.List.Close();
        else if (G.Bag.IsOpen) G.Bag.Close();
        else if (G.Map.IsOpen) G.Map.Close();
        else return false;
        return true;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsActionPressed("ui_cancel") && !Chat.Typing && CloseTop())
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        for (var n = 0; n < 4; n++)
            if (e.IsActionPressed($"emote_{n}") && !Chat.Typing && !G.Decorator.Active && Time.GetTicksMsec() / 1000.0 > _emoteCd)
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
        else if (G.Events.StarActive && G.World.Level is { Indoor: false })
            G.Events.Wish();
        else if (MenuOpen)
            G.List.Close();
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
        else if (B(Arena.SignNear(GetTree(), me.GlobalPosition)) != null)
        {
            if (!G.Arena.Active)
                G.Arena.RequestStart();
        }
        else if (G.Houses.ExitNear(me.GlobalPosition) is { } exitPlot)
            G.Houses.Leave(exitPlot);
        else if (TownHouse.ExitNear(GetTree(), me.GlobalPosition) is { } left)
            G.Teleport(left.Outside);
        else if (TownHouse.DoorNear(GetTree(), me.GlobalPosition, G) is { } visit)
        {
            if (visit.Open(G)) G.Teleport(visit.Inside);
            else G.Chat.Add(L.T("House_Locked", visit.Names(G)), Toon.Ink.Lightened(0.5f));
        }
        else if (G.Houses.StairsNear(me.GlobalPosition) is { } stairs)
            G.Houses.Climb(stairs.Plot, stairs.Up);
        else if (G.Houses.DoorNear(me.GlobalPosition) is { } doorPlot)
            G.Houses.Enter(doorPlot);
        else if (G.Houses.SignNear(me.GlobalPosition) is { } plot)
        {
            if (!G.Houses.Styles.TryGetValue(plot.Index, out var s))
            {
                if (G.Houses.Mine == null)
                    G.Houses.RequestClaim(plot.Index);
            }
            else if (plot.Index == G.Houses.Mine)
                G.HouseUi.Open(s);
        }
        else if (me.Chibi.Rest != Resting.None)
            me.GetUp();
        else if (Beds.Bedtime(G.Sky.Time) && Beds.Near(GetTree(), me.GlobalPosition) != null)
            G.Sky.RequestSleep(); // Sky.Sleeping lays you down
        else if (Beds.Near(GetTree(), me.GlobalPosition) is { } bed)
            me.RestAt(Resting.Lie, Resting.LieIn(bed));
        else if (Resting.SeatNear(GetTree(), me.GlobalPosition) is { } seat)
            me.RestAt(Resting.Sit, Resting.SitOn(seat, me.GlobalPosition));
        else if (B(Hangout.FireNear(GetTree(), me.GlobalPosition)) != null)
            G.Hangout.RequestRoast();
        else if (G.Home.TeapotNear(me.GlobalPosition) is { } teapot)
            G.Home.RequestTea(teapot);
        else if (G.Home.TvNear(me.GlobalPosition) != null)
        {
            Audio.Play("blip");
            G.Chat.Add(G.Sky.Forecast, Toon.Sky.Darkened(0.4f)); // Tomorrow is synced to every peer
        }
        else if (G.Home.KitchenNear(me.GlobalPosition) != null)
            G.Craft.Open(Recipe.Kitchen, L.T("Station_Kitchen"));
        else if (G.Home.TreeNear(me.GlobalPosition) is { } tree)
            G.Home.RequestPickFruit(tree);
        else if (G.Home.NearestPiece(me.GlobalPosition) is { } piece)
        {
            if (G.Home.IsChest(piece)) G.Home.OpenChest(piece); // picked up in decorating mode instead
            else G.Home.RequestPickUp(piece);
        }
        else if (B(Shop.Near(GetTree(), "shop", me.GlobalPosition)) != null)
            G.Store.Open("shop");
        else if (B(Shop.Near(GetTree(), "sell_crate", me.GlobalPosition)) != null)
            G.Store.Open("crate");
        else if (B(Shop.Near(GetTree(), "museum", me.GlobalPosition)) != null)
            G.MuseumUi.Open();
        else if (G.Mine.OreNear(me.GlobalPosition) is { } ore)
            G.Mine.RequestMine(ore);
        else if (Mine.LadderNear(GetTree(), me.GlobalPosition) != null)
            G.Mine.RequestDescend();
        else if (G.Animals.Near(me.GlobalPosition) is { } animal)
            G.Animals.RequestPet(animal);
        else if (B(Animals.GateNear(GetTree(), me.GlobalPosition)) != null)
            G.Animals.OpenMenu();
        else if (B(Requests.BoardNear(GetTree(), me.GlobalPosition)) != null)
            G.Requests.OpenMenu();
        else if (B(Makers.Near(GetTree(), me.GlobalPosition)) is Maker makerAt)
            G.Makers.Request(makerAt);
        else if (B(Projects.SiteNear(GetTree(), me.GlobalPosition, out var projId)) != null)
            G.Projects.OpenMenu(projId);
        else if (B(Mail.BoxNear(GetTree(), me.GlobalPosition)) != null)
            G.Mail.OpenMenu();
        else if (B(Festivals.BoothNear(GetTree(), me.GlobalPosition)) != null)
            G.Festivals.OpenMenu();
        else if (B(Events.CartNear(GetTree(), me.GlobalPosition)) != null)
            G.Events.OpenMerchant();
        else if (G.Finds.Near(me.GlobalPosition) is { } find)
            G.Finds.Request(find);
        else if (B(NearStation(me.GlobalPosition)) is CraftStation st)
            G.Craft.Open(st.Kind, st.Title);
        else if (G.Farm.TileNear(me.GlobalPosition) is { } tile)
            G.Farm.Request(tile.Key);
        else if (Fishing.NearestSpot(GetTree(), me.GlobalPosition) != null)
            G.Fishing.Press();
        else if (G.Gathering.Near(me.GlobalPosition) is { } g)
            G.Gathering.Request(g.Node);
        else if (G.Sky.Season == 3 && G.Sky.Outdoors(me.GlobalPosition))
            G.Home.RequestRollSnow(); // nothing else here: roll a snowman
        else
            return;

        GetViewport().SetInputAsHandled();
    }
}
