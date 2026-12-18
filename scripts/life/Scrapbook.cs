using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// The scrapbook: photos from photo mode plus the big moments (sweethearts, the wedding, festival prizes, heart
/// events), newest first, opened from the quest log (J) or with the inventory key in photo mode. Each peer keeps
/// its own (Save.LoadScrapbook); the hooks add a page only on the computer of the player it happened to.
public partial class Scrapbook : CanvasLayer
{
    public Game G = null!;
    List<Memory> _pages = new();
    readonly TextureRect _view = new()
    {
        Visible = false, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
    };

    public int Photos => _pages.Count(p => p.Photo != null);
    public int Count => _pages.Count;

    public override void _Ready()
    {
        Layer = 2; // over the list window it is opened from
        _pages = Save.LoadScrapbook();
        var back = new ColorRect { Color = Toon.Ink with { A = 0.85f }, MouseFilter = Control.MouseFilterEnum.Ignore };
        back.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _view.AddChild(back);
        back.ShowBehindParent = true;
        AddChild(_view);
        _view.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    /// A page for me. text is an L.Msg, so it reads in whatever language I play in later.
    public void Add(string text, string? photo = null)
    {
        _pages.Add(new Memory(G.Sky.DayCount, text, photo));
        Save.SaveScrapbook(_pages);
        GD.Print($"scrapbook: {L.Show(text)}");
    }

    /// A page picked by roll in [0,1): "day: what happened", or null with none yet (bedtime remembers it).
    public string? Memory(float roll) => _pages.Count == 0 ? null
        : _pages[Mathf.Min((int)(roll * _pages.Count), _pages.Count - 1)] is var p ? $"{Calendar.Date(p.Day)}: {L.Show(p.Text)}" : null;

    public void Once(string text)
    {
        if (!_pages.Any(p => p.Text == text)) Add(text);
    }

    /// Saves a photo (only when saving is on) and pastes it in.
    public void AddPhoto(Image img, string place)
    {
        string? path = null;
        if (Save.Enabled)
        {
            DirAccess.MakeDirRecursiveAbsolute(Save.PhotoDir(Save.Slot));
            path = $"{Save.PhotoDir(Save.Slot)}/{Time.GetDatetimeStringFromSystem().Replace(':', '-')}.png";
            if (img.SavePng(path) != Error.Ok) path = null;
        }
        Add(L.Msg("Scrap_Photo", place), path);
    }

    public void Open() => G.List.Open("scrapbook", L.T("Scrap_Title"), Toon.Pink, () =>
    {
        var rows = new List<ListUi.Row>
        {
            new(L.T("Scrap_Count", Photos, Count - Photos), Photos > 0 ? L.T("Scrap_Folder") : null,
                () => OS.ShellOpen(ProjectSettings.GlobalizePath(Save.PhotoDir(Save.Slot))))
        };
        if (_pages.Count == 0) rows.Add(new(L.T("Scrap_Empty", Inputs.Name(Inputs.KeyOf("photo"))), Color: Toon.Ink.Lightened(0.35f)));
        foreach (var p in Enumerable.Reverse(_pages))
            rows.Add(new($"{Calendar.Date(p.Day)}: {L.Show(p.Text)}",
                p.Photo != null && FileAccess.FileExists(p.Photo) ? L.T("Scrap_View") : null, () => View(p.Photo!),
                p.Photo != null ? null : Toon.Pink.Darkened(0.45f)));
        return rows;
    });

    void View(string path)
    {
        var img = Image.LoadFromFile(ProjectSettings.GlobalizePath(path));
        if (img == null || img.IsEmpty()) return;
        _view.Texture = ImageTexture.CreateFromImage(img);
        _view.Visible = true;
    }

    /// Any key, button or click puts the photo away again.
    public override void _Input(InputEvent e)
    {
        if (!_view.Visible || !e.IsPressed() || e is InputEventMouseMotion) return;
        _view.Visible = false;
        GetViewport().SetInputAsHandled();
    }
}
