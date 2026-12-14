using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ByteRPG;

/// Player-to-player trading. T next to a friend asks; T again (them) accepts. Both pick items and confirm;
/// any change clears both confirms. The host owns the trade and swaps items only after re-checking both bags.
public partial class Trade : CanvasLayer
{
    public const float Range = 3.5f;
    class Deal { public long A, B; public Dictionary<string, int> OfferA = new(), OfferB = new(); public bool OkA, OkB; }
    // shortcut: one trade at a time for the whole party; make this a per-pair dictionary if groups trade a lot
    Deal? _deal;
    readonly Dictionary<long, long> _invites = new(); // host: target -> asker
    long _partner;                                 // local: who I'm trading with (0 = none)
    PanelContainer _panel = null!;
    VBoxContainer _rows = null!;
    Game G => GetParent<Game>();
    long Me => Multiplayer.GetUniqueId();

    public bool IsOpen => _partner != 0;

    public override void _Ready()
    {
        _panel = new PanelContainer { Position = new Vector2(90, 24), Size = new Vector2(300, 170), Visible = false, Theme = new Theme { DefaultFontSize = 10 } };
        var sb = new StyleBoxFlat { BgColor = Toon.Cream, BorderColor = Toon.Ink };
        sb.SetBorderWidthAll(2);
        sb.SetCornerRadiusAll(8);
        sb.SetContentMarginAll(6);
        _panel.AddThemeStyleboxOverride("panel", sb);
        AddChild(_panel);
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
        if (other == null) { G.Chat.Add("Stand next to a friend to trade (T).", Toon.Ink.Lightened(0.5f)); return; }
        RpcId(1, nameof(Ask), other.PeerId);
        GetViewport().SetInputAsHandled();
    }

    long Sender() { var id = Multiplayer.GetRemoteSenderId(); return id == 0 ? 1 : id; }
    bool Near(long a, long b) => G.Players.GetNodeOrNull<Player>(a.ToString()) is { } pa && G.Players.GetNodeOrNull<Player>(b.ToString()) is { } pb && pa.GlobalPosition.DistanceTo(pb.GlobalPosition) < Range + 1;

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Ask(long target)
    {
        if (!Multiplayer.IsServer() || _deal != null) return;
        var from = Sender();
        if (from == target || !G.Roster.ContainsKey(target) || !Near(from, target)) return;
        if (_invites.TryGetValue(from, out var asker) && asker == target) // they asked me first: accept
        {
            _invites.Remove(from);
            _deal = new Deal { A = target, B = from };
            GD.Print($"trade open {target} <-> {from}");
            Push();
            return;
        }
        _invites[target] = from;
        RpcId(target, nameof(Notice), $"{G.Roster[from].Name} wants to trade: stand close and press T");
        RpcId(from, nameof(Notice), $"Asked {G.Roster[target].Name} to trade...");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Notice(string text) => G.Chat.Add(text, Toon.Lilac.Lightened(0.3f));

    /// Local: change my offer by delta of an item, confirm, or cancel.
    public void Offer(string item, int delta) => RpcId(1, nameof(Change), item, delta);
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Change(string item, int delta)
    {
        var id = Sender();
        if (!Multiplayer.IsServer() || _deal is not { } d || (id != d.A && id != d.B) || ItemDef.Get(item) == null) return;
        var offer = id == d.A ? d.OfferA : d.OfferB;
        var n = Mathf.Clamp(offer.GetValueOrDefault(item) + delta, 0, G.Loot.Count(id, item));
        if (n == 0) offer.Remove(item); else offer[item] = n;
        d.OkA = d.OkB = false; // any change: both must look again
        Push();
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Confirm()
    {
        var id = Sender();
        if (!Multiplayer.IsServer() || _deal is not { } d || (id != d.A && id != d.B)) return;
        if (id == d.A) d.OkA = true; else d.OkB = true;
        if (!(d.OkA && d.OkB)) { Push(); return; }
        // re-check both bags, then swap in one go
        bool Has(long who, Dictionary<string, int> o) => o.All(x => G.Loot.Count(who, x.Key) >= x.Value);
        if (!Near(d.A, d.B) || !Has(d.A, d.OfferA) || !Has(d.B, d.OfferB)) { End("Trade failed: items changed"); return; }
        foreach (var (item, n) in d.OfferA) { G.Loot.AddItem(d.A, item, -n); G.Loot.AddItem(d.B, item, n); }
        foreach (var (item, n) in d.OfferB) { G.Loot.AddItem(d.B, item, -n); G.Loot.AddItem(d.A, item, n); }
        GD.Print($"trade done {d.A} gave [{string.Join(",", d.OfferA.Select(x => $"{x.Key}:{x.Value}"))}] {d.B} gave [{string.Join(",", d.OfferB.Select(x => $"{x.Key}:{x.Value}"))}]");
        End("Trade complete!");
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Cancel()
    {
        var id = Sender();
        if (Multiplayer.IsServer() && _deal is { } d && (id == d.A || id == d.B)) End("Trade cancelled");
    }

    /// Host: a player left or walked away.
    public void PeerLeft(long id) { _invites.Remove(id); if (_deal is { } d && (d.A == id || d.B == id)) End("Trade cancelled"); }

    public override void _Process(double delta)
    {
        if (Multiplayer.IsServer() && _deal is { } d && !Near(d.A, d.B)) End("Trade cancelled: too far apart");
    }

    void End(string msg)
    {
        if (_deal is not { } d) return;
        _deal = null;
        foreach (var id in new[] { d.A, d.B }.Where(G.Roster.ContainsKey)) RpcId(id, nameof(Closed), msg);
    }

    void Push()
    {
        var d = _deal!;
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
        foreach (var c in _rows.GetChildren()) { _rows.RemoveChild(c); c.QueueFree(); }
        string List(string[] k, int[] v) => k.Length == 0 ? "nothing" : string.Join(", ", k.Zip(v, (a, b) => $"{ItemDef.Get(a)?.Name} x{b}"));
        var name = G.Roster.TryGetValue(s.Partner, out var r) ? r.Name : "?";
        Line($"Trading with {name}", Toon.Pink.Darkened(0.35f));
        Line($"You give: {List(s.MineK, s.MineV)}{(s.OkMe ? "  ✓" : "")}", Toon.Ink);
        Line($"You get: {List(s.TheirK, s.TheirV)}{(s.OkThem ? "  ✓" : "")}", Toon.Ink);
        var bag = new HFlowContainer();
        _rows.AddChild(bag);
        foreach (var (item, n) in G.Loot.Bags.GetValueOrDefault(Me) ?? new())
        {
            var offered = s.MineK.Contains(item);
            var it = item;
            bag.AddChild(Btn($"+{ItemDef.Get(item)?.Name} ({n})", () => Offer(it, 1)));
            if (offered) bag.AddChild(Btn("−", () => Offer(it, -1)));
        }
        var row = new HBoxContainer();
        _rows.AddChild(row);
        row.AddChild(Btn(s.OkMe ? "Waiting..." : "Confirm", () => RpcId(1, nameof(Confirm))));
        row.AddChild(Btn("Cancel", () => RpcId(1, nameof(Cancel))));
        _panel.Visible = true;
        _panel.ResetSize();
    }

    void Line(string text, Color c)
    {
        var l = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(280, 0) };
        l.AddThemeColorOverride("font_color", c);
        _rows.AddChild(l);
    }

    static Button Btn(string text, System.Action a) { var b = new Button { Text = text }; b.Pressed += a; return b; }

    /// Debug bot helpers.
    public void DebugAsk(long target) => RpcId(1, nameof(Ask), target);
    public void DebugConfirm() => RpcId(1, nameof(Confirm));
}
