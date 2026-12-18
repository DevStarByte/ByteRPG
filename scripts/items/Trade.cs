using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Player-to-player trading. T next to a friend asks; T again (them) accepts. Both pick items and confirm;
/// any change clears both confirms. The host owns the trade and swaps items only after re-checking both bags.
public partial class Trade : CanvasLayer
{
    public const float Range = 3.5f;
    class Deal { public long A, B; public Dictionary<string, int> OfferA = new(), OfferB = new(); public bool OkA, OkB; }
    readonly Dictionary<long, Deal> _deals = new(); // host: each trading player -> their deal (both players point to it)
    readonly Dictionary<long, long> _invites = new(); // host: target -> asker
    long _partner;
    StickerTab _tab = null!;                                 // local: who I'm trading with (0 = none)
    PanelContainer _panel = null!;
    VBoxContainer _rows = null!;
    Game G => GetParent<Game>();
    long Me => Multiplayer.GetUniqueId();

    public bool IsOpen => _partner != 0;

    public override void _Ready()
    {
        _panel = new PanelContainer { Visible = false, Theme = Ui.Cute(10) };
        _panel.AddThemeStyleboxOverride("panel", Ui.Panel(Ui.Paper));
        AddChild(_panel);
        _tab = StickerTab.For(_panel, L.T("Trade_Title"), Ui.Mint);
        _rows = new VBoxContainer();
        _rows.AddThemeConstantOverride("separation", 0);
        _panel.AddChild(_rows);
        G.Loot.Changed += () => { if (IsOpen) Draw(_last); };
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!e.IsActionPressed("trade") || Chat.Typing || IsOpen) return;
        var me = G.Players.GetNodeOrNull<Player>(Me.ToString());
        var other = me == null ? null : G.Players.GetChildren().OfType<Player>()
            .Where(p => p != me && p.GlobalPosition.DistanceTo(me.GlobalPosition) < Range).OrderBy(p => p.GlobalPosition.DistanceTo(me.GlobalPosition)).FirstOrDefault();
        if (other == null) { G.Chat.Add(L.T("Trade_NoFriend"), Toon.Ink.Lightened(0.5f)); return; }
        RpcId(1, nameof(Ask), other.PeerId);
        GetViewport().SetInputAsHandled();
    }

    long Sender() { var id = Multiplayer.GetRemoteSenderId(); return id == 0 ? 1 : id; }
    bool Near(long a, long b) => G.Players.GetNodeOrNull<Player>(a.ToString()) is { } pa && G.Players.GetNodeOrNull<Player>(b.ToString()) is { } pb && pa.GlobalPosition.DistanceTo(pb.GlobalPosition) < Range + 1;

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Ask(long target)
    {
        if (!Multiplayer.IsServer()) return;
        var from = Sender();
        if (from == target || !G.Roster.ContainsKey(target) || !Near(from, target) || _deals.ContainsKey(from) || _deals.ContainsKey(target)) return;
        if (_invites.TryGetValue(from, out var asker) && asker == target) // they asked me first: accept
        {
            _invites.Remove(from);
            var deal = _deals[target] = _deals[from] = new Deal { A = target, B = from };
            GD.Print($"trade open {target} <-> {from}");
            Push(deal);
            return;
        }
        _invites[target] = from;
        RpcId(target, nameof(Notice), L.Msg("Trade_Wants", G.Roster[from].Name));
        RpcId(from, nameof(Notice), L.Msg("Trade_Asked", G.Roster[target].Name));
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Notice(string text) => G.Chat.Add(text, Toon.Lilac.Lightened(0.3f));

    /// Local: change my offer by delta of an item, confirm, or cancel.
    public void Offer(string item, int delta) => RpcId(1, nameof(Change), item, delta);
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Change(string item, int delta)
    {
        var id = Sender();
        if (!Multiplayer.IsServer() || !_deals.TryGetValue(id, out var d) || ItemDef.Get(item) == null) return;
        var offer = id == d.A ? d.OfferA : d.OfferB;
        var n = Mathf.Clamp(offer.GetValueOrDefault(item) + delta, 0, G.Loot.Count(id, item));
        if (n == 0) offer.Remove(item); else offer[item] = n;
        d.OkA = d.OkB = false; // any change: both must look again
        Push(d);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Confirm()
    {
        var id = Sender();
        if (!Multiplayer.IsServer() || !_deals.TryGetValue(id, out var d)) return;
        if (id == d.A) d.OkA = true; else d.OkB = true;
        if (!(d.OkA && d.OkB)) { Push(d); return; }
        // re-check both bags, then swap in one go
        bool Has(long who, Dictionary<string, int> o) => o.All(x => G.Loot.Count(who, x.Key) >= x.Value);
        if (!Near(d.A, d.B) || !Has(d.A, d.OfferA) || !Has(d.B, d.OfferB)) { End(d, L.Msg("Trade_Failed")); return; }
        foreach (var (item, n) in d.OfferA) { G.Loot.AddItem(d.A, item, -n); G.Loot.AddItem(d.B, item, n); }
        foreach (var (item, n) in d.OfferB) { G.Loot.AddItem(d.B, item, -n); G.Loot.AddItem(d.A, item, n); }
        GD.Print($"trade done {d.A} gave [{string.Join(",", d.OfferA.Select(x => $"{x.Key}:{x.Value}"))}] {d.B} gave [{string.Join(",", d.OfferB.Select(x => $"{x.Key}:{x.Value}"))}]");
        End(d, L.Msg("Trade_Complete"));
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Cancel()
    {
        var id = Sender();
        if (Multiplayer.IsServer() && _deals.TryGetValue(id, out var d)) End(d, L.Msg("Trade_Cancelled"));
    }

    /// Host: a player left or walked away.
    public void PeerLeft(long id) { _invites.Remove(id); if (_deals.TryGetValue(id, out var d)) End(d, L.Msg("Trade_Cancelled")); }

    public override void _Process(double delta)
    {
        if (!Multiplayer.IsServer()) return;
        foreach (var d in _deals.Values.Distinct().Where(d => !Near(d.A, d.B)).ToList()) End(d, L.Msg("Trade_TooFar"));
    }

    void End(Deal d, string msg)
    {
        _deals.Remove(d.A);
        _deals.Remove(d.B);
        foreach (var id in new[] { d.A, d.B }.Where(G.Roster.ContainsKey)) RpcId(id, nameof(Closed), msg);
    }

    void Push(Deal d)
    {
        foreach (var (me, other) in new[] { (d.A, d.B), (d.B, d.A) })
        {
            var (mine, theirs) = me == d.A ? (d.OfferA, d.OfferB) : (d.OfferB, d.OfferA);
            var (okMe, okThem) = me == d.A ? (d.OkA, d.OkB) : (d.OkB, d.OkA);
            RpcId(me, nameof(Show), other, mine.Keys.ToArray(), mine.Values.ToArray(), theirs.Keys.ToArray(), theirs.Values.ToArray(), okMe, okThem);
        }
    }

    (long, string[], int[], string[], int[], bool, bool) _last;

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Show(long partner, string[] mineK, int[] mineV, string[] theirK, int[] theirV, bool okMe, bool okThem)
    {
        _partner = partner;
        _last = (partner, mineK, mineV, theirK, theirV, okMe, okThem);
        Draw(_last);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Closed(string msg)
    {
        _partner = 0;
        _panel.Visible = false;
        G.Chat.Add(msg, Toon.Lilac.Lightened(0.3f));
    }

    void Draw((long Partner, string[] MineK, int[] MineV, string[] TheirK, int[] TheirV, bool OkMe, bool OkThem) s)
    {
        var opening = !_panel.Visible;
        var focus = Ui.FocusIndex(_panel);
        foreach (var c in _rows.GetChildren()) { _rows.RemoveChild(c); c.QueueFree(); }
        string List(string[] k, int[] v) => k.Length == 0 ? L.T("Trade_Nothing") : string.Join(", ", k.Zip(v, (a, b) => $"{ItemDef.Get(a)?.Name} x{b}"));
        var name = G.Roster.TryGetValue(s.Partner, out var r) ? r.Name : "?";
        _tab.Text = L.T("Trade_With", name);
        Line(L.T("Trade_YouGive", List(s.MineK, s.MineV)) + (s.OkMe ? "  ✓" : ""), Toon.Ink);
        Line(L.T("Trade_YouGet", List(s.TheirK, s.TheirV)) + (s.OkThem ? "  ✓" : ""), Toon.Ink);
        var bag = new HFlowContainer();
        _rows.AddChild(bag);
        foreach (var (item, n) in G.Loot.Bags.GetValueOrDefault(Me) ?? new())
        {
            var offered = s.MineK.Contains(item);
            var it = item;
            var step = item == "coin" ? 10 : 1; // coins go in tens
            bag.AddChild(Btn(step > 1 ? L.T("Trade_Coins", step, n) : $"+{ItemDef.Get(item)?.Name} ({n})", () => Offer(it, step)));
            if (offered) bag.AddChild(Btn("−", () => Offer(it, -step)));
        }
        var row = new HBoxContainer();
        _rows.AddChild(row);
        row.AddChild(Btn(s.OkMe ? L.T("Trade_Waiting") : L.T("Trade_Confirm"), () => RpcId(1, nameof(Confirm))));
        row.AddChild(Btn(L.T("Trade_Cancel"), () => RpcId(1, nameof(Cancel))));
        _panel.Visible = true;
        Ui.Place(_panel, Control.LayoutPreset.CenterTop);
        if (opening) Ui.FocusFirst(_panel);
        else Ui.Refocus(_panel, focus);
    }

    /// Local: back out of the trade (Esc / gamepad B).
    public void Leave() => RpcId(1, nameof(Cancel));

    void Line(string text, Color c)
    {
        var l = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(Ui.Fit(280), 0) };
        l.AddThemeColorOverride("font_color", c);
        _rows.AddChild(l);
    }

    static Button Btn(string text, System.Action a) { var b = new Button { Text = text }; b.Pressed += a; return b; }

    /// Debug bot helpers.
    public void DebugAsk(long target) => RpcId(1, nameof(Ask), target);
    public void DebugConfirm() => RpcId(1, nameof(Confirm));
}
