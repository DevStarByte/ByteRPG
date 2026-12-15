using Godot;

namespace ByteRPG;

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
        foreach (var x in new[] { -0.7f, 0.7f })
            Toon.Add(g, new CylinderMesh { TopRadius = 0.32f, BottomRadius = 0.32f, Height = 0.1f, RadialSegments = 10 },
                wood.Darkened(0.3f), new Vector3(x, 0.32f, 0.6f)).Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
        Toon.Add(g, new SphereMesh { Radius = 1.1f, Height = 1.2f, RadialSegments = 10, Rings = 4 }, Toon.Lilac.Lightened(0.2f),
            new Vector3(0, 1.4f, 0)).Scale = new Vector3(1, 0.6f, 0.6f); // canopy
        foreach (var (x, c) in new[] { (-0.5f, Toon.Pink), (0f, Toon.Butter), (0.5f, Toon.Mint) }) // wares
            Toon.Add(g, new BoxMesh { Size = new Vector3(0.3f, 0.25f, 0.3f) }, c, new Vector3(x, 1.27f, 0.2f));
        // the merchant: a round little traveler with a big hat
        Toon.Add(g, new SphereMesh { Radius = 0.35f, Height = 0.75f, RadialSegments = 10, Rings = 5 }, Toon.Peach, new Vector3(1.5f, 0.38f, 0.4f));
        Toon.Add(g, new SphereMesh { Radius = 0.3f, Height = 0.6f, RadialSegments = 10, Rings = 5 }, Toon.Cream, new Vector3(1.5f, 0.95f, 0.4f));
        Toon.Add(g, new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.45f, Height = 0.3f, RadialSegments = 10 }, Toon.Lilac, new Vector3(1.5f, 1.3f, 0.4f));
        g.AddChild(Sign(L.T("Sign_Merchant"), 2.3f, Toon.Lilac.Lightened(0.3f)));
        Solid(g, new BoxShape3D { Size = new Vector3(2f, 1.2f, 1.1f) }, Vector3.Up * 0.6f);
    }
}
