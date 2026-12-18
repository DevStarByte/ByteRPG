using Godot;

namespace Bytebloom;

/// Shows how lovely the town is (TownRating). Stars = 0: a sign with five discs, gold for each star reached.
/// Stars >= 2: a string of bunting between two posts, Length apart, that goes up once the town has that many stars.
[Tool, GlobalClass]
public partial class TownCheer : PopUpProp
{
    [Export]
    public int Stars
    {
        get => _stars;
        set
        {
            _stars = value;
            Rebuild();
        }
    }

    [Export]
    public float Length
    {
        get => _length;
        set
        {
            _length = value;
            Rebuild();
        }
    }

    int _stars;
    float _length = 6;
    int _shownStars = -1; // the sign rebuilds when the rating changes
    static readonly Color[] Flags = { Toon.Pink, Toon.Butter, Toon.Mint, Toon.Sky, Toon.Lilac, Toon.Peach };

    public bool Up => Shown;

    protected override bool ShowNow(Game g)
    {
        var now = TownRating.Stars(g.Story.Vars);
        var changed = Stars == 0 && _shownStars >= 0 && now != _shownStars;
        _shownStars = now;
        if (changed) Rebuild(); // the sign shows the new rating
        return now >= Stars;
    }

    protected override void Build(Node3D g)
    {
        if (!Shown) return;
        if (Stars == 0) Sign(g);
        else Bunting(g);
    }

    void Sign(Node3D g)
    {
        var stars = Engine.IsEditorHint() ? 3 : Mathf.Max(1, _shownStars);
        Post(g, 0.07f, 1.1f, new Vector3(-0.75f, 0, 0));
        Post(g, 0.07f, 1.1f, new Vector3(0.75f, 0, 0));
        Board(g, new Vector2(1.5f, 0.55f), new Vector3(0, 1.05f, 0), Toon.Cream);
        for (var i = 0; i < 5; i++)
            Toon.Add(g, new CylinderMesh { TopRadius = 0.11f, BottomRadius = 0.11f, Height = 0.04f, RadialSegments = 10 },
                i < stars ? new Color("#ffd23f") : Toon.Ink.Lightened(0.6f),
                new Vector3(-0.5f + i * 0.25f, 0.98f, 0.1f)).RotationDegrees = new Vector3(90, 0, 0);
        g.AddChild(PopUpProp.Sign(L.T("Town_Rating_Sign"), 1.55f, Toon.Butter));
        Solid(g, new BoxShape3D { Size = new Vector3(1.7f, 1.4f, 0.3f) }, Vector3.Up * 0.7f);
    }

    /// Posts at both ends, a sagging line between them and little triangle flags hanging off it.
    void Bunting(Node3D g)
    {
        var half = Length / 2;
        Post(g, 0.07f, 2.4f, new Vector3(-half, 0, 0));
        Post(g, 0.07f, 2.4f, new Vector3(half, 0, 0));
        const int n = 12;
        Vector3 At(float t) => new(-half + t * Length, 2.3f - 0.5f * Mathf.Sin(t * Mathf.Pi), 0);
        for (var i = 0; i < n; i++)
        {
            var (a, b) = (At(i / (float)n), At((i + 1) / (float)n));
            var line = Toon.Add(g, new CylinderMesh { TopRadius = 0.012f, BottomRadius = 0.012f, Height = a.DistanceTo(b), RadialSegments = 4 },
                Toon.Cream, (a + b) / 2, false);
            line.Rotation = new Vector3(0, 0, Mathf.Atan2(b.Y - a.Y, b.X - a.X) - Mathf.Pi / 2);
            Toon.Add(g, new PrismMesh { Size = new Vector3(0.28f, 0.32f, 0.02f) }, Flags[i % Flags.Length],
                (a + b) / 2 + Vector3.Down * 0.17f).RotationDegrees = new Vector3(0, 0, 180);
        }
    }
}
