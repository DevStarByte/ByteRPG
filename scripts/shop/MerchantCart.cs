using Godot;

namespace Bytebloom;

/// The traveling merchant's cart; it only stands in town on the days the merchant visits (see Events).
[Tool, GlobalClass]
public partial class MerchantCart : PopUpProp
{
    protected override bool ShowNow(Game g) => Events.MerchantHere(g);

    protected override void Build(Node3D g)
    {
        RemoveFromGroup("merchant");
        if (!Shown) return;
        AddToGroup("merchant");
        var wood = new Color("#b98a68");
        Toon.Add(g, new BoxMesh { Size = new Vector3(2f, 0.8f, 1.1f) }, wood, Vector3.Up * 0.75f);
        for (var i = 0; i < 4; i++)
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.02f, 0.76f, 0.02f) }, wood.Darkened(0.25f),
                new Vector3(-0.6f + i * 0.4f, 0.75f, 0.555f), false);
        foreach (var x in new[] { -0.7f, 0.7f }) // wheels with a hub
        {
            Toon.Add(g, new CylinderMesh { TopRadius = 0.34f, BottomRadius = 0.34f, Height = 0.1f, RadialSegments = 22 },
                wood.Darkened(0.3f), new Vector3(x, 0.34f, 0.6f)).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
            Toon.Add(g, new CylinderMesh { TopRadius = 0.09f, BottomRadius = 0.09f, Height = 0.14f, RadialSegments = 14 },
                Toon.Butter, new Vector3(x, 0.34f, 0.6f)).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
        }

        foreach (var x in new[] { -0.95f, 0.95f })
            Post(g, 0.04f, 0.65f, new Vector3(x, 1.15f, 0.45f), wood.Darkened(0.2f));
        Toon.Add(g, new SphereMesh { Radius = 1.1f, Height = 1.2f, RadialSegments = 20, Rings = 8 },
            Toon.Lilac.Lightened(0.2f), new Vector3(0, 1.8f, 0)).Scale = new Vector3(1, 0.5f, 0.6f); // canopy
        foreach (var (x, c) in new[] { (-0.5f, Toon.Pink), (0f, Toon.Butter), (0.5f, Toon.Mint) }) // wares
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.3f, 0.25f, 0.3f) }, c, new Vector3(x, 1.27f, 0.2f));
        // the merchant: a round little traveler with a big hat
        Toon.Add(g, new SphereMesh { Radius = 0.35f, Height = 0.75f, RadialSegments = 18, Rings = 9 }, Toon.Peach,
            new Vector3(1.5f, 0.38f, 0.4f));
        Toon.Add(g, new SphereMesh { Radius = 0.3f, Height = 0.6f, RadialSegments = 18, Rings = 9 }, Toon.Cream,
            new Vector3(1.5f, 0.95f, 0.4f));
        foreach (var s in new[] { -1, 1 })
            Toon.Add(g, new SphereMesh { Radius = 0.035f, Height = 0.07f, RadialSegments = 8, Rings = 4 }, Toon.Ink,
                new Vector3(1.5f + s * 0.1f, 0.98f, 0.68f), false);
        Toon.Add(g, new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 0.04f, RadialSegments = 20 },
            Toon.Lilac, new Vector3(1.5f, 1.18f, 0.4f));
        Toon.Add(g, new CylinderMesh { TopRadius = 0.18f, BottomRadius = 0.26f, Height = 0.32f, RadialSegments = 16 },
            Toon.Lilac, new Vector3(1.5f, 1.36f, 0.4f));
        g.AddChild(Sign(L.T("Sign_Merchant"), 2.5f, Toon.Lilac.Lightened(0.3f)));
        Solid(g, new BoxShape3D { Size = new Vector3(2f, 1.2f, 1.1f) }, Vector3.Up * 0.6f);
    }
}
