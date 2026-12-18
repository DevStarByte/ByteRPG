using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Bytebloom;

/// Debug bot for doing things together (`--together-bot`, tests/together_test.sh). In co-op the host writes the
/// client a letter with a gift, both play the flute at the mailbox (a band), the host sets off a firework, builds a
/// campfire and roasts a marshmallow, then shares it on a picnic blanket the client sits on; the host tells the
/// client when (story var bot_step). Solo (`--visit-bot`): claim a house, furnish it, and a villager visits.
public partial class TogetherBot : Node
{
    public Game G = null!;
    public bool Visit;
    Player? Me => G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());
    long Id => Multiplayer.GetUniqueId();
    int Step => G.Story.Vars.GetValueOrDefault("bot_step");

    public override async void _Ready()
    {
        await Wait(2);
        if (Visit) await VisitRun();
        else if (Multiplayer.IsServer()) await Host();
        else await Client();
    }

    async Task Client()
    {
        await Until(() => Step >= 1, 15);
        await GoTo("mailbox");
        await Until(() => G.Mail.Unread > 0, 5);
        G.Mail.DebugTakeAll();
        await Wait(1);
        GD.Print($"bot client: letter gift berry {G.Loot.Count(Id, "berry")}");
        await Until(() => Step >= 2, 10);
        G.Loot.RequestUse("flute");
        await Until(() => Step >= 3, 15);
        if (G.GetTree().GetNodesInGroup("seat").OfType<Node3D>().FirstOrDefault(s => (string)s.GetMeta("item", "") == Hangout.Blanket) is { } b)
        {
            Teleport(b.GlobalPosition + new Vector3(0.5f, 0, 0));
            GD.Print("bot client: on the blanket");
        }

        await Wait(4);
    }

    async Task Host()
    {
        await Until(() => G.Roster.Count >= 2, 10);
        var friend = G.Roster.Keys.First(k => k != 1);
        foreach (var (item, n) in new[] { ("berry", 1), ("flute", 1), ("firework", 1), ("marshmallow", 1), ("campfire", 1), ("picnic_blanket", 1) })
            G.Loot.AddItem(1, item, n);
        G.Loot.AddItem(friend, "flute", 1);

        // a letter with a present
        await GoTo("mailbox");
        G.Mail.RequestPost(G.Roster[friend].Name, 2, "berry");
        await Wait(0.5);
        GD.Print($"bot: berries after posting {G.Loot.Count(Id, "berry")}");
        SetStep(1);
        await Wait(3.5); // the client walks to the mailbox and reads it

        // a band of two
        SetStep(2);
        await Wait(0.3);
        G.Loot.RequestUse("flute");
        await Wait(1.5);

        // fireworks, outdoors in town
        G.Loot.RequestUse("firework");
        await Wait(1.5);

        // a campfire and a picnic blanket somewhere free near the mailbox
        var level = G.World.Current;
        var at = Me!.GlobalPosition;
        foreach (var item in new[] { Hangout.Fire, Hangout.Blanket })
            for (var i = 0; i < 16 && !G.Home.Positions(item, level).Any(); i++)
            {
                G.Home.RequestPlaceAt(item, at + new Vector3(3 + i % 4 * 2.5f, 0, 3 + i / 4 * 2.5f), 0);
                await Wait(0.3);
            }

        var fire = G.Home.Positions(Hangout.Fire, level).FirstOrDefault();
        Teleport(fire + new Vector3(1.2f, 0, 0));
        await Wait(0.4);
        G.Hangout.RequestRoast();
        await Wait(1.8);
        GD.Print($"bot: toasted {G.Loot.Count(Id, Hangout.Toasted)}");

        var blanket = G.Home.Positions(Hangout.Blanket, level).FirstOrDefault();
        Teleport(blanket + new Vector3(-0.5f, 0, 0));
        SetStep(3);
        await Wait(2);
        G.Loot.RequestUse(Hangout.Toasted);
        await Wait(1);
        GD.Print("bot: together done");
    }

    async Task VisitRun()
    {
        Visits.Always = true;
        G.Story.Vars["hearts_mira"] = 3;
        G.Story.PushVars();
        G.RequestTravel(FarmBuild.Lane);
        await Wait(2);
        var plot = Houses.Plots(G.GetTree()).First(p => !G.Houses.Styles.ContainsKey(p.Index));
        Teleport(plot.SignPos);
        await Wait(0.4);
        G.Houses.RequestClaim(plot.Index);
        await Wait(0.6);
        G.Houses.Enter(plot.Index);
        await Wait(0.5);
        var room = Houses.RoomOrigin(plot.Index);
        var things = new[] { "bed_pink", "lamp", "rug", "chair_pink", "table", "shelf" };
        for (var i = 0; i < things.Length; i++)
        {
            G.Loot.AddItem(1, things[i], 1);
            G.Home.RequestPlaceAt(things[i], room + new Vector3(-2.5f + i % 3 * 2.5f, 0, -1.6f + i / 3 * 1.8f), 0);
            await Wait(0.3);
        }

        GD.Print($"bot: house pieces {G.Home.HouseItems(plot.Index).Count()}");
        await Sleep(); // the morning picks the visit
        G.Sky.Time = 15 / 24.0;
        G.Sky.Push();
        await Wait(0.6);
        Teleport(room + new Vector3(-1.6f, 0, 1.8f));
        await Wait(1);
        GD.Print($"bot: visitor away from town {G.Visits.Today is { } v && G.Visits.Away(v.Npc.Id)}");
        await Sleep(); // and the next one brings the thank-you letter
        GD.Print($"bot: mail {G.Mail.Unread}");
    }

    async Task Sleep()
    {
        G.Sky.Time = 0.8;
        G.Sky.Push();
        await Wait(0.3);
        Teleport(G.GetTree().GetNodesInGroup("bed").OfType<Node3D>().First(b => b.IsInsideTree()).GlobalPosition + new Vector3(1.0f, 0, 0));
        await Wait(0.3);
        var day = G.Sky.DayCount;
        G.Sky.RequestSleep();
        for (var i = 0; i < 30 && G.Sky.DayCount == day; i++) await Wait(0.3);
        await Wait(0.5);
    }

    void SetStep(int n)
    {
        G.Story.Vars["bot_step"] = n;
        G.Story.PushVars();
    }

    async Task Until(Func<bool> ok, double secs)
    {
        for (var t = 0.0; t < secs && !ok(); t += 0.2) await Wait(0.2);
    }

    async Task GoTo(string group)
    {
        var target = G.GetTree().GetNodesInGroup(group).OfType<Node3D>().First(n => n.IsInsideTree() && G.World.At(n.GlobalPosition) == G.World.Current);
        Teleport(target.GlobalPosition + target.GlobalBasis.Z * 1.3f);
        await Wait(0.4);
    }

    void Teleport(Vector3 at) => G.Teleport(at with { Y = 0 });
    Task Wait(double s) => ToSignal(GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout).ToTask();
}
