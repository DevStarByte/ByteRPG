using System.Collections.Generic;
using Godot;

namespace ByteRPG;

/// The town's walkable road network, matching what TownGround draws: a ring around the plaza, four straight
/// streets and (if Ring > 0) a big ring road. Villagers walk along it, so they don't cut through houses.
/// Positions are level-local.
public class Roads
{
    readonly AStar3D _graph = new();
    readonly Dictionary<Vector3I, long> _ids = new();
    public const float Plaza = 6.6f; // around the paved plaza, clear of the pot, the workbench and the request board

    public Roads(float edge, float ring)
    {
        // plaza ring, 16 points (the street angles are among them)
        Loop(Plaza, 16);
        if (ring > 0) Loop(ring, 48);
        var stops = new List<float> { Plaza };
        for (var r = Plaza + 4; r < edge - 4; r += 4) stops.Add(r);
        if (ring > 0) stops.Add(ring);
        stops.Sort();
        for (var k = 0; k < 4; k++)
        {
            var dir = Dir(k * Mathf.Pi / 2);
            for (var i = 1; i < stops.Count; i++) Link(dir * stops[i - 1], dir * stops[i]);
        }
    }

    static Vector3 Dir(float a) => new(Mathf.Cos(a), 0, Mathf.Sin(a));

    void Loop(float r, int n)
    {
        for (var i = 0; i < n; i++) Link(Dir(i * Mathf.Tau / n) * r, Dir((i + 1) * Mathf.Tau / n) * r);
    }

    long Id(Vector3 p)
    {
        var key = new Vector3I(Mathf.RoundToInt(p.X * 10), 0, Mathf.RoundToInt(p.Z * 10));
        if (_ids.TryGetValue(key, out var id)) return id;
        id = _ids.Count;
        _graph.AddPoint(id, p);
        return _ids[key] = id;
    }

    void Link(Vector3 a, Vector3 b) => _graph.ConnectPoints(Id(a), Id(b));

    /// From a to b: onto the nearest road, along the roads, off to b.
    public List<Vector3> Path(Vector3 a, Vector3 b)
    {
        var path = new List<Vector3> { a with { Y = 0 } };
        path.AddRange(_graph.GetPointPath(_graph.GetClosestPoint(a), _graph.GetClosestPoint(b)));
        path.Add(b with { Y = 0 });
        return path;
    }

    /// The point d units along a path, the direction there, and whether d reached the end.
    public static (Vector3 Pos, Vector3 Dir, bool Done) Along(List<Vector3> path, double d)
    {
        for (var i = 1; i < path.Count; i++)
        {
            var seg = path[i] - path[i - 1];
            var len = seg.Length();
            if (d <= len && len > 0) return (path[i - 1] + seg * (float)(d / len), seg / len, false);
            d -= len;
        }

        var last = path.Count > 1 ? path[^1] - path[^2] : Vector3.Forward;
        return (path[^1], last.LengthSquared() > 0 ? last.Normalized() : Vector3.Forward, true);
    }
}
