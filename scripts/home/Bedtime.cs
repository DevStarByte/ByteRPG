using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Bytebloom;

/// The bedtime moment: one line on the dark while the night passes, picked on each sleeper's own screen. Married
/// players get a note from their partner, others a memory from their scrapbook or a hint from the story tracker.
public static class Bedtime
{
    /// roll in [0,1) picks which kind and which line.
    public static string Line(Game g, float roll)
    {
        var name = g.Roster.GetValueOrDefault(g.Multiplayer.GetUniqueId()).Name ?? "";
        var lines = L.T("Bed_Note").Split('|');
        if (g.Marriage.SpouseOf(name) is { } partner && roll < 0.5f)
            return L.T("Bed_From", Marriage.NameOf(partner), lines[(int)(roll * 2 * lines.Length) % lines.Length]);
        var hint = g.Story.Tracker().Split('\n').FirstOrDefault(t => t != "");
        if (g.Scrapbook.Memory(roll) is { } memory && (hint == null || roll < 0.75f))
            return L.T("Bed_Memory", memory);
        if (hint != null) return L.T("Bed_Hint", hint);
        var dreams = L.T("Bed_Dream").Split('|');
        return dreams[(int)(roll * dreams.Length) % dreams.Length];
    }
}
