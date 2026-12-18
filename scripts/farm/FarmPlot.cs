using Godot;

namespace Bytebloom;

/// A bed of soil tiles for crops (Cols x Rows). Give every FarmPlot in a level its own node name: crops are saved
/// by level, plot name and tile number. Everyone shares every plot.
[Tool, GlobalClass]
public partial class FarmPlot : Prop
{
    public const float Tile = 1.2f;
    [Export(PropertyHint.Range, "1,8,1")] public int Cols { get => _cols; set { _cols = value; Rebuild(); } }
    [Export(PropertyHint.Range, "1,8,1")] public int Rows { get => _rows; set { _rows = value; Rebuild(); } }
    int _cols = 4, _rows = 3;
    public static readonly Color Soil = new("#b98a68"), WetSoil = new("#8a6248");

    public int Count => Cols * Rows;

    /// Local position of tile i's center.
    public Vector3 TileCenter(int i) => new((i % Cols - (Cols - 1) / 2f) * Tile, 0, (i / Cols - (Rows - 1) / 2f) * Tile);

    protected override void Build(Node3D g)
    {
        AddToGroup("farm_plot");
        // a low wooden border around the whole bed
        var w = Cols * Tile + 0.3f;
        var d = Rows * Tile + 0.3f;
        var wood = new Color("#c9a27e");
        foreach (var (pos, size) in new[]
        {
            (new Vector3(0, 0.08f, -d / 2), new Vector3(w, 0.16f, 0.12f)), (new Vector3(0, 0.08f, d / 2), new Vector3(w, 0.16f, 0.12f)),
            (new Vector3(-w / 2, 0.08f, 0), new Vector3(0.12f, 0.16f, d)), (new Vector3(w / 2, 0.08f, 0), new Vector3(0.12f, 0.16f, d)),
        })
            Toon.Add(g, new BoxMesh { Size = size }, wood, pos, false);
        foreach (var x in new[] { -w / 2, w / 2 }) // round corner posts
        foreach (var z in new[] { -d / 2, d / 2 })
            Post(g, 0.09f, 0.22f, new Vector3(x, 0, z), wood.Darkened(0.1f));
        // the tiles themselves are drawn by Farm (they change color when watered)
        if (Engine.IsEditorHint())
            for (var i = 0; i < Count; i++)
                Toon.Add(g, new BoxMesh { Size = new Vector3(Tile * 0.9f, 0.08f, Tile * 0.9f) }, Soil, TileCenter(i) + Vector3.Up * 0.04f, false);
    }
}
