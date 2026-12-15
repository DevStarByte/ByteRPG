using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ByteRPG;

/// Decorating mode in your own room (B): pick furniture from the bar, a see-through preview follows the mouse
/// on a half-meter grid, R rotates, left click places, right click puts a piece back in your bag, B finishes.
public partial class Decorator : CanvasLayer
{
    public const float Grid = 0.5f;
    public bool Active;
    string? _item;
    float _rot;
    Node3D? _ghost;
    PanelContainer _bar = null!;
    HFlowContainer _items = null!;
    Game G => GetParent<Game>();

    int? Room => G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString()) is { } p
        ? G.Houses.InsideRoom(p.GlobalPosition)
        : null;

    public override void _Ready()
    {
        _bar = new PanelContainer
            { Position = new Vector2(150, 30), Size = new Vector2(320, 48), Visible = false, Theme = Ui.Cute(9) };
        _bar.AddThemeStyleboxOverride("panel", Ui.Panel(Ui.Paper));
        AddChild(_bar);
        StickerTab.For(_bar, L.T("Deco_Title"), Ui.Mint);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 2);
        _bar.AddChild(col);
        _items = new HFlowContainer();
        _items.AddThemeConstantOverride("separation", 3);
        col.AddChild(_items);
        var hint = new Label
        {
            Text = L.T("Deco_Hint"), AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(290, 0)
        };
        hint.AddThemeFontSizeOverride("font_size", 8);
        hint.AddThemeColorOverride("font_color", Ui.Ink.Lightened(0.35f));
        col.AddChild(hint);
        G.Loot.Changed += () =>
        {
            if (Active) Fill();
        };
    }

    public bool CanStart => Room is { } r && r == G.Houses.Mine;

    public void Toggle()
    {
        if (!Active && !CanStart)
        {
            G.Chat.Add(L.T("Deco_OwnHouse"), Ui.Ink.Lightened(0.5f));
            return;
        }

        Active = !Active;
        _bar.Visible = Active;
        if (Active) Fill();
        else ClearGhost();
    }

    void Fill()
    {
        foreach (var c in _items.GetChildren())
        {
            _items.RemoveChild(c);
            c.QueueFree();
        }

        var furniture = (G.Loot.Bags.GetValueOrDefault(Multiplayer.GetUniqueId()) ?? new())
            .Where(b => ItemDef.Get(b.Key)?.Slot is "furniture" or "wallpaper" or "floor")
            .OrderBy(b => ItemDef.Get(b.Key)!.Slot != "furniture").ToList();
        if (_item != null && furniture.All(f => f.Key != _item))
        {
            _item = null;
            ClearGhost();
        }

        if (furniture.Count == 0)
            _items.AddChild(new Label
            {
                Text = L.T("Deco_Nothing"),
                AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(290, 0)
            });
        foreach (var (item, n) in furniture)
        {
            var it = item;
            var b = new Button { Text = $"{ItemDef.Get(item)!.Name} x{n}" };
            if (item == _item) b.AddThemeStyleboxOverride("normal", Ui.Sticker(Ui.Butter, 14));
            var roomItem = ItemDef.Get(item)!.Slot != "furniture";
            if (roomItem) b.AddThemeStyleboxOverride("normal", Ui.Sticker(Ui.Sky, 14));
            b.Pressed += () =>
            {
                if (roomItem) G.Houses.RequestRoomItem(it);
                else
                {
                    _item = it;
                    ClearGhost();
                    Fill();
                }
            };
            _items.AddChild(b);
        }
    }

    void ClearGhost()
    {
        _ghost?.QueueFree();
        _ghost = null;
    }

    /// Where the mouse points on the room floor, snapped to the grid and kept inside the room.
    Vector3? Aim()
    {
        if (GetViewport().GetCamera3D() is not { } cam || G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId()
                                                           .ToString()) is not { } me
                                                       || G.Houses.AreaAt(me.GlobalPosition) is not { } area)
            return null;
        var m = GetViewport().GetMousePosition();
        var from = cam.ProjectRayOrigin(m);
        var dir = cam.ProjectRayNormal(m);
        if (Mathf.Abs(dir.Y) < 0.001f) return null;
        var hit = from + dir * (-from.Y / dir.Y);
        var o = area.Center;
        float hx = area.W / 2 - 0.6f, hz = area.D / 2 - 0.6f;
        return new Vector3(Mathf.Clamp(Mathf.Snapped(hit.X - o.X, Grid), -hx, hx) + o.X, 0,
            Mathf.Clamp(Mathf.Snapped(hit.Z - o.Z, Grid), -hz, hz) + o.Z);
    }

    public override void _Process(double delta)
    {
        if (!Active) return;
        if (!CanStart)
        {
            Toggle();
            return;
        } // left the room

        if (_item == null || Aim() is not { } at)
        {
            ClearGhost();
            return;
        }

        if (_ghost == null)
        {
            _ghost = Home.Build(_item);
            foreach (var mi in _ghost.FindChildren("*", nameof(MeshInstance3D), true, false).OfType<MeshInstance3D>())
                mi.Transparency = 0.5f;
            G.AddChild(_ghost);
        }

        _ghost.GlobalPosition = at;
        _ghost.Rotation = new Vector3(0, _rot, 0);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsActionPressed("decorate") && !Chat.Typing)
        {
            Toggle();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (!Active) return;
        if (e is InputEventKey { Pressed: true, PhysicalKeycode: Key.R })
        {
            _rot += Mathf.Pi / 2;
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventMouseButton { Pressed: true } mb && Aim() is { } at)
        {
            if (mb.ButtonIndex == MouseButton.Left && _item != null) G.Home.RequestPlaceAt(_item, at, _rot);
            else if (mb.ButtonIndex == MouseButton.Right && G.Home.NearestPiece(at) is { } piece)
                G.Home.RequestPickUp(piece);
            else return;
            GetViewport().SetInputAsHandled();
        }
    }

    /// Debug: place the first furniture item from the bag at an offset from the room center.
    public void DebugPlace(Vector3 offset)
    {
        if (Room is not { } room) return;
        var item = (G.Loot.Bags.GetValueOrDefault(Multiplayer.GetUniqueId()) ?? new()).Keys.FirstOrDefault(k =>
            ItemDef.Get(k)?.Slot == "furniture");
        if (item != null)
            G.Home.RequestPlaceAt(item, Houses.RoomOrigin(room) + offset, offset.X > 0 ? Mathf.Pi / 2 : 0);
        // and use any wallpaper/floor from the bag
        foreach (var k in (G.Loot.Bags.GetValueOrDefault(Multiplayer.GetUniqueId()) ?? new()).Keys
                 .Where(k => ItemDef.Get(k)?.Slot is "wallpaper" or "floor").ToList())
            G.Houses.RequestRoomItem(k);
    }
}