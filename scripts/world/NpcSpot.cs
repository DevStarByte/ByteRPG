using System.Linq;
using Godot;

namespace ByteRPG;

/// Where a story NPC stands. NpcId must match an "id" in data/story/slice.json; the look and name come from there.
/// A newcomer (movesIn) only stands here once they have moved to town.
[Tool, GlobalClass]
public partial class NpcSpot : PopUpProp
{
    [Export]
    public string NpcId
    {
        get => _id;
        set
        {
            _id = value;
            Rebuild();
        }
    }

    string _id = "";

    protected override bool ShowNow(Game g) => Story.Data.Npcs.FirstOrDefault(n => n.Id == NpcId) is not { } n || Story.Here(g.Story.Vars, n);
    static StoryFile? _story;

    protected override void Build(Node3D g)
    {
        AddToGroup("npc_spot");
        _story ??= StoryFile.Load();
        var def = _story.Npcs.FirstOrDefault(n => n.Id == NpcId);
        if (def?.MovesIn != null && !Shown) return;
        if (def == null)
        {
            Toon.Add(g, new SphereMesh { Radius = 0.3f, Height = 0.6f }, Colors.Red, Vector3.Up * 0.5f);
            return;
        } // unknown id: red marker

        g.AddChild(new Chibi(Look.Unpack(def.Look)));
        g.AddChild(new Label3D
        {
            Text = def.Name, Position = Vector3.Up * 1.75f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 28, OutlineSize = 8,
            PixelSize = 0.01f, Modulate = Toon.Butter, OutlineModulate = Toon.Ink, NoDepthTest = true,
        });
        Solid(g, new CylinderShape3D { Radius = 0.4f, Height = 1.6f }, Vector3.Up * 0.8f);
    }
}