using Godot;

namespace ByteRPG;

/// Dates from the world's day counter (Sky.DayCount, 0 = Spring 1 of year 1). A new day starts at 6:00 in the
/// morning, or when everyone goes to bed. Four seasons of DaysPerSeason days each.
public static class Calendar
{
    public const int DaysPerSeason = 14;
    public const double Morning = 0.25; // Sky.Time when a new day begins (6:00)

    /// English season names, used in data files and resx keys; L.Season(i) is the name to show.
    public static readonly string[] Seasons = { "Spring", "Summer", "Autumn", "Winter" };

    public static readonly Color[] SeasonColors = { Toon.Pink, Toon.Butter, Toon.Peach, Toon.Sky };

    public static int Season(int dayCount) => dayCount / DaysPerSeason % 4;
    public static int Day(int dayCount) => dayCount % DaysPerSeason + 1;
    public static int Year(int dayCount) => dayCount / (DaysPerSeason * 4) + 1;
    public static string Date(int dayCount) => L.T("Date", L.Season(Season(dayCount)), Day(dayCount), Year(dayCount));

    /// Sky.Time (0..1) as a clock in 10-minute steps, e.g. "9:40 am" (English) or "9:40 Uhr" (German).
    public static string Clock(double time)
    {
        var minutes = (int)(time * 24 * 60) / 10 * 10;
        var h = minutes / 60 % 24;
        return L.T("Clock", h, minutes % 60, h % 12 == 0 ? 12 : h % 12, h < 12 ? "am" : "pm");
    }

    /// Which "season": data value means; -1 or "any" = all year.
    public static int ParseSeason(string s) =>
        System.Array.IndexOf(Seasons, s.Length > 0 ? char.ToUpper(s[0]) + s[1..].ToLower() : s);
}
