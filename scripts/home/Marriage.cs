using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ByteRPG;

/// Opt-in player marriage. Offer a Promise Pendant to someone next to you; they choose "Say yes!" or "Not now".
/// Married players share one house (both can decorate, paint and expand it) and get a heart by their names.
/// Spouses are kept by character name on the host and saved with the world.
public partial class Marriage : CanvasLayer
{
    public const float Range = 3.5f;
    public readonly Dictionary<string, string> Spouses = new(); // everyone: name -> partner's name (both directions)
    readonly Dictionary<long, long> _offers = new();             // host: target peer -> proposer peer
    long _from;                                                  // local: who is proposing to me
    PanelContainer _popup = null!;
    Label _question = null!;
    Game G => GetParent<Game>();

    public string? SpouseOf(string name) => Spouses.GetValueOrDefault(name);

    public override void _Ready()
    {
        _popup = new PanelContainer { Position = new Vector2(130, 70), Size = new Vector2(220, 80), Visible = false, Theme = Ui.Cute(10) };
        _popup.AddThemeStyleboxOverride("panel", Ui.Panel(Ui.Paper));
        AddChild(_popup);
        StickerTab.For(_popup, "A proposal", Ui.Bubblegum);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 4);
        _popup.AddChild(col);
        col.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
        _question = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(200, 0) };
        col.AddChild(_question);
        var row = new HBoxContainer();
        col.AddChild(row);
        var yes = new Button { Text = "Say yes!", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        yes.Pressed += () => Answer(true);
        var no = new Button { Text = "Not now", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        no.Pressed += () => Answer(false);
        row.AddChild(yes);
        row.AddChild(no);
    }

    long Sender() { var id = Multiplayer.GetRemoteSenderId(); return id == 0 ? 1 : id; }
    Player? P(long id) => G.Players.GetNodeOrNull<Player>(id.ToString());

    /// Host: someone used a Promise Pendant from their bag.
    public void Propose(long from)
    {
        if (!G.Roster.TryGetValue(from, out var me) || P(from) is not { } p) return;
        if (SpouseOf(me.Name) != null) { Tell(from, "You're already married."); return; }
        var target = G.Players.GetChildren().OfType<Player>().Where(o => o != p && o.GlobalPosition.DistanceTo(p.GlobalPosition) < Range)
            .OrderBy(o => o.GlobalPosition.DistanceTo(p.GlobalPosition)).FirstOrDefault();
        if (target == null) { Tell(from, "Stand next to someone to offer them the pendant."); return; }
        if (SpouseOf(target.PlayerName) != null) { Tell(from, $"{target.PlayerName} is already married."); return; }
        _offers[target.PeerId] = from;
        RpcId(target.PeerId, nameof(Ask), from, me.Name);
        Tell(from, $"You offered {target.PlayerName} your Promise Pendant...");
    }

    void Tell(long id, string text) => RpcId(id, nameof(Note), text);

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Note(string text) => G.Chat.Add(text, Ui.Bubblegum.Lightened(0.2f));

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Ask(long from, string name)
    {
        _from = from;
        _question.Text = $"{name} offers you a Promise Pendant. Do you want to marry {name} and share a home?";
        _popup.Visible = true;
        _popup.ResetSize();
    }

    public void Answer(bool yes)
    {
        _popup.Visible = false;
        if (_from != 0) RpcId(1, nameof(Reply), _from, yes);
        _from = 0;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Reply(long from, bool yes)
    {
        var me = Sender();
        if (!Multiplayer.IsServer() || !_offers.Remove(me, out var asked) || asked != from) return;
        if (!G.Roster.TryGetValue(from, out var a) || !G.Roster.TryGetValue(me, out var b)) return;
        if (!yes) { Tell(from, $"{b.Name} said \"not now\"."); return; }
        if (G.Loot.Count(from, "pendant") <= 0 || SpouseOf(a.Name) != null || SpouseOf(b.Name) != null) return;
        G.Loot.AddItem(from, "pendant", -1);
        G.Houses.MergeForWedding(a.Name, b.Name, me);
        Rpc(nameof(SetSpouses), a.Name, b.Name);
        Rpc(nameof(Wedding), from, me, a.Name, b.Name);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void SetSpouses(string a, string b)
    {
        if (b == "") { if (Spouses.Remove(a, out var old)) Spouses.Remove(old); }
        else { Spouses[a] = b; Spouses[b] = a; }
        foreach (var p in G.Players.GetChildren().OfType<Player>()) p.RefreshTag(SpouseOf(p.PlayerName) != null);
        GD.Print($"spouses now: {string.Join(", ", Spouses.Select(x => $"{x.Key}->{x.Value}"))}; my house: {G.Houses.Mine?.ToString() ?? "none"}");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Wedding(long a, long b, string nameA, string nameB)
    {
        G.Chat.Add($"{nameA} and {nameB} just got married! Congratulations~", Ui.Bubblegum);
        GD.Print($"married: {nameA} + {nameB}");
        foreach (var p in new[] { P(a), P(b) }.OfType<Player>())
            for (var i = 0; i < 4; i++)
            {
                Fx.Stars(G, p.GlobalPosition + new Vector3(Mathf.Cos(i * 1.6f), 1.2f, Mathf.Sin(i * 1.6f)), i % 2 == 0 ? Toon.Pink : Toon.Butter);
                p.Say("<3");
            }
    }

    /// Local: "Separate" at the mailbox.
    public void RequestSeparate() => RpcId(1, nameof(Separate));

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Separate()
    {
        if (!Multiplayer.IsServer() || !G.Roster.TryGetValue(Sender(), out var r) || SpouseOf(r.Name) is not { } partner) return;
        G.Houses.SplitAfterSeparation(r.Name, partner);
        Rpc(nameof(SetSpouses), r.Name, "");
        Rpc(nameof(Note), $"{r.Name} and {partner} went their separate ways.");
    }

    /// Host: send spouses to everyone (joiners, world load).
    public void SyncAll() { foreach (var (a, b) in Spouses.Where(x => string.CompareOrdinal(x.Key, x.Value) < 0)) Rpc(nameof(SetSpouses), a, b); }
    public void Import(Dictionary<string, string> s) { foreach (var (a, b) in s) Spouses[a] = b; }
}
