using System.Linq;
using Godot;

namespace Bytebloom;

/// Bottom-left chat log plus input line. Messages go through the host, which checks them and stamps the sender's name.
public partial class Chat : CanvasLayer
{
    public const int MaxLen = 100;
    public static bool Typing;
    VBoxContainer _log = null!;
    LineEdit _input = null!;

    public override void _Ready()
    {
        Layer = 0; // chat and notices stay under open windows, like the HUD
        var theme = new Theme { DefaultFontSize = 10 };
        // bottom left: the log grows upwards from just above the input line
        _log = new VBoxContainer
            { CustomMinimumSize = new Vector2(230, 0), Theme = theme, GrowVertical = Control.GrowDirection.Begin, Alignment = BoxContainer.AlignmentMode.End };
        _log.AddThemeConstantOverride("separation", 0);
        AddChild(_log);
        _log.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
        (_log.OffsetLeft, _log.OffsetTop, _log.OffsetBottom) = (6, -20, -20);
        _input = new LineEdit
        {
            MaxLength = MaxLen, Visible = false,
            Theme = theme, PlaceholderText = L.T("Chat_Placeholder")
        };
        _input.TextSubmitted += Submit;
        AddChild(_input);
        _input.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
        (_input.OffsetLeft, _input.OffsetRight, _input.OffsetTop, _input.OffsetBottom) = (6, 236, -18, -4);
    }

    public override void _Process(double delta) => _log.Visible = Settings.ShowChat || Typing; // hidden log comes back while typing

    public override void _UnhandledInput(InputEvent e)
    {
        if (!e.IsActionPressed("chat") || _input.Visible) return;
        _input.Visible = Typing = true;
        _input.GrabFocus();
        GetViewport().SetInputAsHandled();
    }

    void Submit(string text)
    {
        _input.Text = "";
        _input.ReleaseFocus();
        _input.Visible = Typing = false;
        text = text.StripEdges();
        if (text != "") RpcId(1, nameof(Send), text);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Send(string text)
    {
        if (!Multiplayer.IsServer()) return;
        long id = Multiplayer.GetRemoteSenderId();
        if (id == 0) id = 1;
        text = text.StripEdges();
        if (text.Length > MaxLen) text = text[..MaxLen];
        if (text == "" || !GetParent<Game>().Roster.ContainsKey(id)) return;
        Rpc(nameof(Show), id, text);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    void Show(long id, string text)
    {
        var game = GetParent<Game>();
        var name = game.Roster.TryGetValue(id, out var r) ? r.Name : "?";
        Add($"{name}: {text}", game.Roster.TryGetValue(id, out var rr) ? rr.Look.BodyColor : Colors.White);
        game.Players.GetNodeOrNull<Player>(id.ToString())?.Say(text);
        if (id != Multiplayer.GetUniqueId()) Audio.Play("chat", -4);
        GD.Print($"chat {name}: {text}");
    }

    /// Adds a local line (also used for join/leave notices). Keeps the last 7 lines.
    public void Add(string line, Color color)
    {
        var l = new Label
        {
            Text = L.Show(line), AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(230, 0)
        };
        l.AddThemeColorOverride("font_color", color.Lightened(0.3f));
        l.AddThemeColorOverride("font_outline_color", Toon.Ink);
        l.AddThemeConstantOverride("outline_size", 3);
        _log.AddChild(l);
        foreach (var old in _log.GetChildren().SkipLast(7)) old.QueueFree();
        GetTree().CreateTimer(20).Timeout += () =>
        {
            if (IsInstanceValid(l)) l.QueueFree();
        };
    }
}