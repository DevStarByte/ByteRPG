using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Resources;
using Godot;

namespace Bytebloom;

/// Translations. All game text lives in data/lang/Strings.resx (English, the fallback) and
/// data/lang/Strings.de.resx (German). Code asks for text by key: L.T("Shop_Bought", name, price).
/// Story text and the daily lines come from data/story/slice.json in English; a key such as
/// Story_mira_start in a language's .resx replaces them (see README, "Translations").
public static class L
{
    public static readonly (string Code, string Name)[] Languages = { ("en", "English"), ("de", "Deutsch") };
    static readonly Dictionary<string, Dictionary<string, string>?> Sets = new();
    public static CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo("en");
    public static string Code => Culture.TwoLetterISOLanguageName;

    /// "" = the system language (English when it isn't one we have).
    public static void Use(string code)
    {
        if (code == "") code = OS.GetLocaleLanguage();
        if (!Languages.Any(l => l.Code == code)) code = "en";
        Culture = CultureInfo.GetCultureInfo(code);
        CultureInfo.CurrentUICulture = Culture;
    }

    /// A language's strings, read once from the .resx compiled into Bytebloom.dll (see Bytebloom.csproj); null if missing.
    static Dictionary<string, string>? Set(string code)
    {
        lock (Sets)
        {
            if (Sets.TryGetValue(code, out var set)) return set;
            using var stream = typeof(L).Assembly.GetManifestResourceStream(code == "en"
                ? "Bytebloom.Resources.Strings.resources"
                : $"Bytebloom.Resources.Strings.{code}.resources");
            if (stream != null)
            {
                set = new Dictionary<string, string>();
                using var reader = new ResourceReader(stream);
                foreach (DictionaryEntry e in reader) set[(string)e.Key] = (string)e.Value!;
            }

            return Sets[code] = set;
        }
    }

    /// My language first, then English.
    static string? Get(string key) =>
        Set(Code) is { } mine && mine.TryGetValue(key, out var s)
            ? s
            : Set("en") is { } en && en.TryGetValue(key, out s) ? s : null;

    public static string T(string key) => Get(key)?.Replace("[F]", Inputs.InteractHint) ?? key; // prompts follow a rebound interact key
    public static string T(string key, params object?[] args) => string.Format(Culture, T(key), args);

    /// The translation of key, or fallback when no language has one (story text, data-driven names).
    public static string Or(string key, string fallback) => Get(key) is { Length: > 0 } s ? s : fallback;

    public static string Place(string englishName) => Or("Place_" + englishName.Replace(" ", ""), englishName);
    public static string Season(int season) => T("Season_" + Calendar.Seasons[season]);

    /// For tests (--check-lang): every language has every English key, the same {n} placeholders and list lengths,
    /// a name for every item and a translation for every story line.
    public static List<string> Check(StoryFile story)
    {
        var errors = new List<string>();
        var en = Set("en") ?? new();
        if (en.Count == 0)
            errors.Add("en: no strings found (is data/lang/Strings.resx embedded?)");

        static string Holes(string s) => string.Join(
            ",",
            System.Text.RegularExpressions.Regex.Matches(
                    s,
                    @"\{(\d)")
            .Select(m => m.Groups[1].Value)
            .Distinct()
            .OrderBy(x => x)
        );

        var storyKeys = story.Endings
            .SelectMany(e => new[] { $"Ending_{e.Id}_Title", $"Ending_{e.Id}_Text" })
            .Concat(story.Trackers.Select((_, i) => $"Tracker_{i}"))
            .Concat(story.Npcs.SelectMany(n => (n.Daily ?? Array.Empty<string>()).Select((_, i) => $"Daily_{n.Id}_{i}")
                .Concat(n.Nodes.SelectMany(x => new[] { $"Story_{n.Id}_{x.Key}" }
                    .Concat((x.Value.Choices ?? Array.Empty<Choice>()).Select((_, i) => $"Story_{n.Id}_{x.Key}_{i}"))
                ))
            )).ToHashSet();
        foreach (var (code, _) in Languages.Where(l => l.Code != "en"))
        {
            if (Set(code) is not { } tr)
            {
                errors.Add($"{code}: no translations found (is data/lang/Strings.{code}.resx embedded?)");
                continue;
            }

            foreach (var (key, text) in en)
            {
                if (!tr.TryGetValue(key, out var t))
                {
                    errors.Add($"{code}: missing {key}");
                    continue;
                }

                if (key != "Clock" && Holes(text) != Holes(t))
                    errors.Add($"{code}: {key} has {{{Holes(t)}}}, English has {{{Holes(text)}}}");
                if (text.Count(c => c == '|') != t.Count(c => c == '|'))
                    errors.Add($"{code}: {key} needs {text.Count(c => c == '|') + 1} entries split by |");
                // story text holds {name} slots filled by StoryFile.Fill, not string.Format
                if (!storyKeys.Contains(key))
                try
                {
                    string.Format(CultureInfo.GetCultureInfo(code), t, 1, 2, 3, 4, 5, 6);
                }
                catch (FormatException)
                {
                    errors.Add($"{code}: {key} is not a valid format string");
                }
            }

            foreach (var key in tr.Keys.Where(k => !en.ContainsKey(k) && !k.StartsWith("Item_")).Except(storyKeys))
                errors.Add($"{code}: {key} is not used");
            foreach (var item in ItemDef.All.Where(i => !tr.ContainsKey("Item_" + i.Id)))
                errors.Add($"{code}: missing Item_{item.Id} ({item.En})");
            foreach (var key in storyKeys.Where(k => !tr.ContainsKey(k)))
                errors.Add($"{code}: missing story text {key}");
        }

        return errors;
    }

    // ---------- messages the host sends to players ----------
    // Text the host sends over the network is a key plus arguments, so every player reads it in their own
    // language: Msg("Farm_OnlyIn", ItemRef("melon"), Ref("Season_Summer")). Chat.Add shows it with Show.

    const char MsgMark = '\u0001', ArgSep = '\u001f', RefMark = '\u0002';

    public static string Msg(string key, params object?[] args) =>
        MsgMark + key + string.Concat(args.Select(a => ArgSep + Convert.ToString(a, CultureInfo.InvariantCulture)));

    /// A Msg argument shown as this key's text in the reader's language.
    public static string Ref(string key) => RefMark + key;

    /// A Msg argument shown as the item's name in the reader's language.
    public static string ItemRef(string id) => RefMark + "item:" + id;

    /// Turns a Msg into text; anything else is returned unchanged (player chat, old saves).
    public static string Show(string text)
    {
        if (text.Length == 0 || text[0] != MsgMark) return text;
        var parts = text[1..].Split(ArgSep);
        var args = parts.Skip(1).Select(a => (object)(a.Length > 0 && a[0] == RefMark
            ? a.StartsWith(RefMark + "item:")
                ? ItemDef.Get(a[6..])?.Name ?? a[6..]
                : T(a[1..])
            : a)).ToArray();
        return args.Length == 0 ? T(parts[0]) : T(parts[0], args);
    }
}
