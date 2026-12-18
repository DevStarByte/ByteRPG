using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// A cottage in town. If villagers live here (NpcDef.Home), it also has a room you can walk into, Stardew-style:
/// built far off to the side of the level like player rooms, in the wallpaper, floor and furniture its residents
/// bring (NpcDef.Room). The door is open 9 am to 8 pm, or any time once the party is good friends with someone inside.
[Tool, GlobalClass]
public partial class TownHouse : Prop
{
    public const double Opens = 9, Closes = 20;
    public const int FriendHearts = 4;
    Node3D? _room;

    public override void _Ready()
    {
        base._Ready();
        if (!Engine.IsEditorHint()) Callable.From(BuildRoom).CallDeferred(); // after the level's other nodes are in
    }

    /// Everyone who lives here according to the story (moved in or not).
    public IEnumerable<NpcDef> Residents => Story.Data.Npcs.Where(n => n.Home == Name);

    /// The room's middle in level coordinates: west of town (player rooms are east), each far from the others so a
    /// room is all you see from inside it, like its own little level.
    public Vector3 RoomCenter => new(-160 - Number % 4 * 70, 0, 160 + Number / 4 * 70);

    /// The villager house whose room this position is in, if any.
    public static TownHouse? RoomAt(SceneTree tree, Vector3 at) => tree.GetNodesInGroup("villager_house").OfType<TownHouse>()
        .FirstOrDefault(h => h._room != null && IsInstanceValid(h._room) && h._room.GlobalPosition.DistanceTo(at with { Y = 0 }) < 6);

    int Number => Name.ToString().TrimPrefix("House").ToInt();
    public Vector3 Inside => GetParent<Node3D>().GetParent<Node3D>().ToGlobal(RoomCenter + new Vector3(0, 0, Houses.RoomD / 2 - 1.2f));
    public Vector3 Outside => ToGlobal(new Vector3(0, 0, 2.6f));
    public Vector3 Mat => Inside + new Vector3(0, 0, 0.6f);

    void BuildRoom()
    {
        var who = Residents.ToList();
        if (who.Count == 0) return;
        AddToGroup("villager_house");
        var room = who.Select(n => n.Room).FirstOrDefault(r => r != null);
        var color = Look.Unpack(who[0].Look).Color;
        var style = new HouseStyle(string.Join(" & ", who.Select(n => n.Name)), color, color, color, Number % 2 == 0,
            room?.Wallpaper ?? "", room?.Floor ?? "");
        _room = PlayerHouse.BuildRoom(style, Houses.RoomW, Houses.RoomD, upstairs: false);
        _room.Name = "Room_" + Name;
        _room.Position = RoomCenter;
        GetParent().GetParent().AddChild(_room);
        Furnish(_room, who.SelectMany(n => n.Room?.Furniture ?? System.Array.Empty<string>()));
    }

    /// Spots along the walls of an 8x6 room (x, z, facing), in the order furniture fills them; the mat side stays clear.
    static readonly (float X, float Z, float Rot)[] Slots =
    {
        (-2.9f, -2.2f, 0), (2.9f, -2.2f, 0), (-1.2f, -2.5f, 0), (1.2f, -2.5f, 0), (0, -2.5f, 0),
        (-3.5f, -0.6f, Mathf.Pi / 2), (3.5f, -0.6f, -Mathf.Pi / 2), (-3.5f, 1.0f, Mathf.Pi / 2), (3.5f, 1.0f, -Mathf.Pi / 2),
        (-2.2f, 2.3f, Mathf.Pi), (2.2f, 2.3f, Mathf.Pi),
    };

    static void Furnish(Node3D room, IEnumerable<string> items)
    {
        var slot = 0;
        foreach (var item in items)
        {
            // a rug and a table go in the middle of the room, everything else along the walls
            var (x, z, rot) = item is "rug" or "table" ? (0f, -0.3f, 0f) : slot < Slots.Length ? Slots[slot++] : (0f, 0.6f, 0f);
            var v = Home.Build(item);
            v.Position = new Vector3(x, 0, z);
            v.Rotation = new Vector3(0, rot, 0);
            v.SetMeta("item", item);
            room.AddChild(v);
        }
    }

    public override void _ExitTree()
    {
        if (_room != null && IsInstanceValid(_room)) _room.QueueFree();
    }

    /// The door is open now, or someone inside likes the party enough to let them in any time.
    public bool Open(Game g) =>
        g.Sky.Time * 24 is >= Opens and < Closes || Residents.Any(n => Villagers.Hearts(g.Story.Vars, n.Id) >= FriendHearts);

    /// "Marigold & Poppy": who lives here now, for the door prompt.
    public string Names(Game g) => string.Join(" & ", Residents.Where(n => Story.Here(g.Story.Vars, n)).Select(n => n.Name));

    /// Somebody actually lives here yet (newcomers' houses stay shut until they move in).
    public bool Lived(Game g) => Residents.Any(n => Story.Here(g.Story.Vars, n));

    public static TownHouse? DoorNear(SceneTree tree, Vector3 at, Game g) => tree.GetNodesInGroup("villager_house")
        .OfType<TownHouse>().FirstOrDefault(h => h.IsInsideTree() && h.Lived(g) && h.ToGlobal(new Vector3(0, 0, 1.9f)).DistanceTo(at) < Houses.DoorRange);

    public static TownHouse? ExitNear(SceneTree tree, Vector3 at) => tree.GetNodesInGroup("villager_house")
        .OfType<TownHouse>().FirstOrDefault(h => h.IsInsideTree() && h.Mat.DistanceTo(at) < Houses.DoorRange);

    /// Where a resident stands while at home: around the middle of the room, each on their own side.
    public Vector3 HomeSpot(string npcId)
    {
        var i = Residents.Select(n => n.Id).ToList().IndexOf(npcId);
        return RoomCenter + new Vector3(i == 1 ? 1.6f : -1.6f, 0, 0); // out of talking range of the mat, so F there leaves
    }

    [Export]
    public Color Wall
    {
        get => _wall;
        set
        {
            _wall = value;
            Rebuild();
        }
    }

    [Export]
    public Color Roof
    {
        get => _roof;
        set
        {
            _roof = value;
            Rebuild();
        }
    }

    Color _wall = Toon.Cream, _roof = Toon.Pink;

    protected override void Build(Node3D g)
    {
        var trim = Toon.Cream;
        var stone = new Color("#c8bfd6");
        Toon.Add(g, new BoxMesh { Size = new Vector3(3.8f, 0.35f, 3.4f) }, stone, new Vector3(0, 0.17f, 0)); // base
        Toon.Add(g, new BoxMesh { Size = new Vector3(3.6f, 2.3f, 3.2f) }, Wall, new Vector3(0, 1.5f, 0));
        // roof with overhanging eaves and a cream trim line under it
        Toon.Add(g, new BoxMesh { Size = new Vector3(3.8f, 0.12f, 3.4f) }, trim, new Vector3(0, 2.7f, 0));
        Toon.Add(g, new PrismMesh { Size = new Vector3(4.6f, 1.7f, 4.0f) }, Roof, new Vector3(0, 3.6f, 0));
        // arched door with a step
        var door = Roof.Darkened(0.35f);
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.9f, 1.15f, 0.1f) }, door, new Vector3(0, 0.92f, 1.62f));
        Toon.Add(g, new CylinderMesh { TopRadius = 0.45f, BottomRadius = 0.45f, Height = 0.1f, RadialSegments = 14 }, door,
            new Vector3(0, 1.5f, 1.62f)).RotationDegrees = new Vector3(90, 0, 0);
        Toon.Add(g, new BoxMesh { Size = new Vector3(1.3f, 0.12f, 0.5f) }, stone, new Vector3(0, 0.06f, 1.85f));
        // framed windows with a flower box each
        foreach (var x in new[] { -1.15f, 1.15f })
        {
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.82f, 0.72f, 0.08f) }, trim, new Vector3(x, 1.75f, 1.61f));
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.66f, 0.56f, 0.1f) }, Toon.Sky, new Vector3(x, 1.75f, 1.63f));
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.85f, 0.18f, 0.22f) }, Roof.Darkened(0.2f),
                new Vector3(x, 1.3f, 1.72f));
            for (var i = -1; i <= 1; i++)
                Toon.Add(g, new SphereMesh { Radius = 0.1f, Height = 0.2f, RadialSegments = 8, Rings = 4 },
                    i == 0 ? Toon.Butter : Toon.Pink, new Vector3(x + i * 0.25f, 1.45f, 1.74f));
        }

        // chimney with a cap
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.45f, 1.0f, 0.45f) }, stone, new Vector3(1.0f, 4.2f, -0.6f));
        Toon.Add(g, new BoxMesh { Size = new Vector3(0.6f, 0.12f, 0.6f) }, stone.Darkened(0.15f),
            new Vector3(1.0f, 4.75f, -0.6f));
        Solid(g, new BoxShape3D { Size = new Vector3(3.6f, 4, 3.2f) }, Vector3.Up * 2);
    }
}
