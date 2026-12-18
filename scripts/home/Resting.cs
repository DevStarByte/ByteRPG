using System.Linq;
using Godot;

namespace Bytebloom;

/// Sitting on placed seats and lying in beds: F next to one, any move gets you up. Purely a pose; the owning peer
/// sends it with its position (Game.Pose), so friends see you sit.
public static class Resting
{
    public const int None = 0, Sit = 1, Lie = 2;
    public const float Range = 1.6f;

    /// Placed items you can sit on, with their seat height.
    public static readonly (string Item, float Height)[] Seats =
    {
        ("chair_pink", 0.5f), ("chair_sky", 0.5f), ("chair_mint", 0.5f), ("stool", 0.45f),
        ("cushion_pink", 0.28f), ("cushion_sky", 0.28f), ("cushion_mint", 0.28f), ("park_bench", 0.49f), ("picnic_blanket", 0.06f),
    };

    public static bool IsSeat(string item) => Seats.Any(s => s.Item == item);

    public static Node3D? SeatNear(SceneTree tree, Vector3 at) => tree.GetNodesInGroup("seat").OfType<Node3D>()
        .Where(s => s.IsInsideTree() && !s.IsQueuedForDeletion() && (s.GlobalPosition with { Y = at.Y }).DistanceTo(at) < Range)
        .OrderBy(s => s.GlobalPosition.DistanceTo(at)).FirstOrDefault();

    /// Where the chibi's feet go and which way it faces: on the seat, back to the backrest (seats face +Z).
    /// A bench has room for two, so you take the end you walked up to.
    public static (Vector3 At, float Yaw) SitOn(Node3D seat, Vector3 from)
    {
        var item = (string)seat.GetMeta("item", "");
        var x = item == "park_bench" ? Mathf.Clamp(seat.ToLocal(from).X, -0.45f, 0.45f) : 0;
        if (item == "picnic_blanket") // room for everyone: sit where you walked up, facing the middle
        {
            var at = (seat.ToLocal(from) with { Y = 0 }).LimitLength(0.6f);
            var face = seat.GlobalBasis * -at;
            return (seat.ToGlobal(at with { Y = 0.06f - 0.07f }), at.Length() < 0.05f ? seat.GlobalRotation.Y : Mathf.Atan2(-face.X, -face.Z));
        }
        // seats that aren't placed items (the summer boat) carry their own height
        var h = seat.HasMeta("height") ? (float)seat.GetMeta("height") : Seats.First(s => s.Item == item).Height;
        return (seat.ToGlobal(new Vector3(x, h - 0.07f, 0.04f)), seat.GlobalRotation.Y + Mathf.Pi);
    }

    /// On the mattress, head on the pillow (beds have it at -Z).
    public static (Vector3 At, float Yaw) LieIn(Node3D bed) =>
        (bed.ToGlobal(new Vector3(0, 0.88f, 0.35f)), bed.GlobalRotation.Y + Mathf.Pi);
}
