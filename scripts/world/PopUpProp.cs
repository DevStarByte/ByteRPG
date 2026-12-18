using Godot;

namespace Bytebloom;

/// A town piece that only shows on certain days (festival booth, merchant cart). It checks once a second and
/// rebuilds when that changes; in the editor it always shows.
[Tool]
public partial class PopUpProp : Prop
{
    bool _shown;
    double _t = 1; // first check on the first frame, so nothing stands at its editor spot for a second (villagers)

    protected bool Shown => Engine.IsEditorHint() || _shown;
    protected static Game? Game(Node n) => n.GetTree()?.Root.GetNodeOrNull<Game>("Main/Game");
    protected virtual bool ShowNow(Game g) => true;

    public override void _Process(double delta)
    {
        if (Engine.IsEditorHint() || (_t += delta) < 1) return;
        _t = 0;
        var now = Game(this) is { } g && ShowNow(g);
        if (now == _shown) return;
        _shown = now;
        Rebuild();
    }

    protected static Label3D Sign(string text, float y, Color c) => new()
    {
        Text = text, Position = Vector3.Up * y, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 24,
        OutlineSize = 8, PixelSize = 0.01f, Modulate = c, OutlineModulate = Toon.Ink,
    };
}
