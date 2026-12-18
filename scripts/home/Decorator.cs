using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// Decorating mode in your own room (B / gamepad RT): pick furniture from the bar, a see-through preview follows
/// the mouse on a half-meter grid, R rotates, left click places, right click puts a piece back in your bag, B finishes.
/// On a gamepad the left stick moves the preview instead, d-pad left/right picks, up rotates, A places, X puts back.
/// On the farm the same mode builds instead: fences, paths, scarecrows, fruit trees and buildings (see FarmBuild).
public partial class Decorator : CanvasLayer
{
    public const float Grid = 0.5f;
    public bool Active;
    string? _item;
    float _rot;
    Node3D? _ghost;
    PanelContainer _bar = null!;
    HFlowContainer _items = null!;
    Label _hint = null!;
    readonly List<string> _entries = new(); // the bar's items in order, for d-pad picking
    Vector3? _cursor; // gamepad: where the preview is, on the room floor
    static bool IsRoomItem(string item) => ItemDef.Get(item)?.Slot is "wallpaper" or "floor";
    Game G => GetParent<Game>();

    int? Room => G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString()) is { } p
        ? G.Houses.InsideRoom(p.GlobalPosition)
        : null;

    public override void _Ready()
    {
        _bar = new PanelContainer { Visible = false, Theme = Ui.Cute(9) };
        _bar.AddThemeStyleboxOverride("panel", Ui.Panel(Ui.Paper));
        AddChild(_bar);
        StickerTab.For(_bar, L.T("Deco_Title"), Ui.Mint);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 2);
        _bar.AddChild(col);
        _items = new HFlowContainer();
        _items.AddThemeConstantOverride("separation", 3);
        col.AddChild(_items);
        var hint = _hint = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        hint.AddThemeFontSizeOverride("font_size", 8);
        hint.AddThemeColorOverride("font_color", Ui.Ink.Lightened(0.35f));
        col.AddChild(hint);
        G.Loot.Changed += () =>
        {
            if (Active) Fill();
        };
    }

    public bool CanStart => (Room is { } r && r == G.Houses.Mine) || Zone != null;

    /// Outdoors where decorating works (the farm, the town, around my own plot), or null.
    FarmBuild.Zone? Zone => Me is { } me && G.Houses.AreaAt(me.GlobalPosition) == null && G.Roster.TryGetValue(Multiplayer.GetUniqueId(), out var r)
        ? FarmBuild.ZoneFor(G, G.World.Current, me.GlobalPosition, r.Name)
        : null;

    bool Outside => Zone != null;

    Player? Me => G.Players.GetNodeOrNull<Player>(Multiplayer.GetUniqueId().ToString());

    public void Toggle()
    {
        if (!Active && !CanStart)
        {
            G.Chat.Add(L.T("Deco_OwnHouse"), Ui.Ink.Lightened(0.5f));
            return;
        }

        Active = !Active;
        _bar.Visible = Active;
        _cursor = null;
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

        var zone = Zone;
        var furniture = (G.Loot.Bags.GetValueOrDefault(Multiplayer.GetUniqueId()) ?? new())
            .Where(b => zone != null ? FarmBuild.Fits(zone, b.Key) : ItemDef.Get(b.Key)?.Slot is "furniture" or "wallpaper" or "floor")
            .OrderBy(b => ItemDef.Get(b.Key)!.Slot != "furniture").ToList();
        if (_item != null && furniture.All(f => f.Key != _item))
        {
            _item = null;
            ClearGhost();
        }

        if (furniture.Count == 0)
            _items.AddChild(new Label
            {
                Text = L.T(zone?.Kind == "farm" ? "Build_Nothing" : zone != null ? "Yard_Nothing" : "Deco_Nothing"),
                AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(Ui.Fit(290), 0)
            });
        _entries.Clear();
        _entries.AddRange(furniture.Select(f => f.Key));
        foreach (var (item, n) in furniture)
        {
            var it = item;
            var b = new Button { Text = $"{ItemDef.Get(item)!.Name} x{n}" };
            if (item == _item) b.AddThemeStyleboxOverride("normal", Ui.Sticker(Ui.Butter, 14));
            var roomItem = ItemDef.Get(item)!.Slot is "wallpaper" or "floor";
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

        _hint.CustomMinimumSize = new Vector2(Ui.Fit(290), 0);
        Ui.Place(_bar, Control.LayoutPreset.CenterTop, 30);
    }

    /// Gamepad: the next or previous thing on the bar (wallpaper and floors too; A puts those up).
    void Pick(int step)
    {
        if (_entries.Count == 0) return;
        var i = _item == null ? (step > 0 ? 0 : _entries.Count - 1) : (_entries.IndexOf(_item) + step + _entries.Count) % _entries.Count;
        _item = _entries[i];
        ClearGhost();
        Fill();
    }

    void ClearGhost()
    {
        _ghost?.QueueFree();
        _ghost = null;
    }

    /// Where the mouse (or the gamepad cursor) points on the room floor, snapped to the grid and kept inside the room.
    Vector3? Aim()
    {
        if (GetViewport().GetCamera3D() is not { } cam || Me is not { } me) return null;
        Vector3 o;
        float hx, hz;
        if (Zone is { } z) (o, hx, hz) = (z.Center, z.Half, z.Half);
        else if (G.Houses.AreaAt(me.GlobalPosition) is { } area) (o, hx, hz) = (area.Center, area.W / 2 - 0.6f, area.D / 2 - 0.6f);
        else return null;
        Vector3 hit;
        if (Ui.Pad)
        {
            var c = _cursor ?? me.GlobalPosition - me.Chibi.GlobalBasis.Z * 1.5f; // starts just in front of you
            hit = (_cursor = new Vector3(Mathf.Clamp(c.X, o.X - hx, o.X + hx), 0, Mathf.Clamp(c.Z, o.Z - hz, o.Z + hz))).Value;
        }
        else
        {
            var m = GetViewport().GetMousePosition();
            var from = cam.ProjectRayOrigin(m);
            var dir = cam.ProjectRayNormal(m);
            if (Mathf.Abs(dir.Y) < 0.001f) return null;
            hit = from + dir * (-from.Y / dir.Y);
        }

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

        _hint.Text = L.T(Ui.Pad ? "Deco_HintPad" : "Deco_Hint");
        if (Ui.Pad && _cursor is { } c && GetViewport().GetCamera3D() is { } cam)
        {
            // the stick moves the cursor relative to the camera (Aim keeps it inside the room)
            var stick = Input.GetVector("move_left", "move_right", "move_forward", "move_back");
            var move = cam.GlobalBasis * new Vector3(stick.X, 0, stick.Y);
            move.Y = 0;
            _cursor = c + move.Normalized() * stick.Length() * 3 * (float)delta;
        }

        if (_item == null || IsRoomItem(_item) || Aim() is not { } at)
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
        if (e is InputEventKey { Pressed: true, PhysicalKeycode: Key.R } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.DpadUp })
        {
            _rot += Mathf.Pi / 2;
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.DpadLeft or JoyButton.DpadRight } d)
        {
            Pick(d.ButtonIndex == JoyButton.DpadRight ? 1 : -1);
            GetViewport().SetInputAsHandled();
        }
        else if (e.IsActionPressed("interact") && _item != null)
        {
            if (IsRoomItem(_item)) G.Houses.RequestRoomItem(_item);
            else if (Aim() is { } spot) G.Home.RequestPlaceAt(_item, spot, _rot);
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.X } && Aim() is { } spot2 && G.Home.NearestPiece(spot2, Outside) is { } near)
        {
            G.Home.RequestPickUp(near);
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventMouseButton { Pressed: true } mb && Aim() is { } at)
        {
            if (mb.ButtonIndex == MouseButton.Left && _item != null) G.Home.RequestPlaceAt(_item, at, _rot);
            else if (mb.ButtonIndex == MouseButton.Right && G.Home.NearestPiece(at, Outside) is { } piece)
                G.Home.RequestPickUp(piece);
            else return;
            GetViewport().SetInputAsHandled();
        }
    }

    /// Debug: build an item from the bag on the farm, at an offset from the farm's center.
    public void DebugBuild(string item, Vector3 offset) =>
        G.Home.RequestPlaceAt(item, World.Origin(FarmBuild.Level) + offset, 0);

    /// Debug: place an item from the bag outdoors at an exact spot (town, a plot).
    public void DebugPlaceAt(string item, Vector3 at) => G.Home.RequestPlaceAt(item, at, 0);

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