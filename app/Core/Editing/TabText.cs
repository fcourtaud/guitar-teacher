using System.Text;
using System.Text.RegularExpressions;
using AlphaTab.Exporter;
using AlphaTab.Importer;
using AlphaTab.Model;
using GuitarTeacher.Core.Songs;

namespace GuitarTeacher.Core.Editing;

/// <summary>
/// A tablature written in a canonical alphaTex: header lines (title, tuning, chords…), then one line
/// per bar. Edits work on this form, so that each bar can be read, replaced and compared on its own.
/// </summary>
/// <param name="Header">One header item (\title, \tuning…) per line.</param>
/// <param name="Bars">Each bar's alphaTex (bar settings then beats), without the bar line.</param>
/// <param name="Compaction">2: defaults left out and durations grouped; 1: durations grouped; 0: as exported.</param>
public sealed record CanonicalTab(IReadOnlyList<string> Header, IReadOnlyList<string> Bars, int Compaction)
{
    public string Text
    {
        get
        {
            var text = new StringBuilder();
            foreach (var line in Header)
                text.Append(line).Append('\n');
            for (int i = 0; i < Bars.Count; i++)
                text.Append(Bars[i]).Append(i < Bars.Count - 1 ? " |\n" : "\n");
            return text.ToString();
        }
    }
}

/// <summary>
/// alphaTab's own exporter writes the score back to alphaTex without loss, but one beat per line with
/// every default spelt out. That text is compacted (one line per bar, durations grouped as a guitarist
/// writes them, defaults left out), and the compact text is only kept if alphaTab reads it back to the
/// very same score; otherwise a less compact form is used.
/// </summary>
public static class TabText
{
    // Items that belong to the score or the staff, written before the first bar.
    internal static readonly HashSet<string> HeaderTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "title", "subtitle", "artist", "album", "words", "music", "wordsandmusic", "copyright", "copyright2",
        "tab", "instructions", "notices", "track", "staff", "tuning", "capo", "chord", "lyrics", "instrument",
        "transpose", "displaytranspose", "articulation", "defaultsystemslayout", "systemslayout",
        "hidedynamics", "showdynamics", "bracketextendmode", "usesystemsignseparator", "singletracktracknamepolicy",
        "multitracktracknamepolicy", "firstsystemtracknamemode", "othersystemstracknamemode",
        "firstsystemtracknameorientation", "othersystemstracknameorientation",
    };

    // Bar settings alphaTab writes on the first bar while they only repeat its defaults.
    private static readonly HashSet<string> FirstBarDefaults = new(StringComparer.OrdinalIgnoreCase)
    {
        @"\accidentals auto", @"\clef g2", @"\ottava regular", @"\simile none", @"\ks c",
    };

    private static readonly string[][] TrackDefaults = [["volume", "15"], ["balance", "8"], ["instrument", "acousticguitarsteel"]];
    private static readonly string[][] ChordDefaults = [["firstfret", "1"], ["showdiagram", "true"], ["showfingering", "true"], ["showname", "true"]];
    private static readonly string[][] FirstBeatDefaults = [["dy", "f"], ["instrument", "acousticguitarsteel"]];

    // notes.duration: "0.6.4", "(0.1 2.2).8", "0.5{h}.16", "r.4" (beat effects, if any, are split off first).
    private static readonly Regex NotesAndDuration = new(@"^(?<notes>[(\-0-9xr].*)\.(?<duration>\d+)$", RegexOptions.Singleline);

    /// <summary>Reads alphaTex with alphaTab (under the alphaTab lock).</summary>
    public static Score Parse(string alphaTex)
    {
        lock (AlphaTabGate.Lock)
            return ScoreLoader.LoadAlphaTex(alphaTex, new AlphaTab.Settings());
    }

    /// <summary>alphaTab's exporter, unchanged.</summary>
    public static string Export(Score score)
    {
        lock (AlphaTabGate.Lock)
            return new AlphaTexExporter().ExportToString(score, new AlphaTab.Settings());
    }

    /// <summary>
    /// The canonical text of a score. Null when it cannot be split in bars (several tracks or staves:
    /// not edited bar by bar).
    /// </summary>
    public static CanonicalTab? Write(Score score)
    {
        if (score.Tracks.Count != 1 || score.Tracks[0].Staves.Count != 1)
            return null;
        string exported = Export(score);
        string reference;
        try
        {
            reference = Export(Parse(exported));
        }
        catch (Exception)
        {
            return null;
        }
        var tokens = AlphaTexTokens.Split(exported);
        for (int compaction = 2; compaction >= 0; compaction--)
        {
            var candidate = Build(tokens, compaction);
            if (candidate is null)
                return null;
            try
            {
                if (Export(Parse(candidate.Text)) == reference)
                    return candidate;
            }
            catch (Exception)
            {
                // This compaction is not read back: try a plainer one.
            }
        }
        return null;
    }

    private static CanonicalTab? Build(List<string> tokens, int compaction)
    {
        var header = new List<string>();
        var bars = new List<string>();
        var bar = new List<string>();
        bool inHeader = true, firstBeat = true;
        string? duration = null;

        for (int i = 0; i < tokens.Count;)
        {
            string token = tokens[i];
            if (token == "|")
            {
                bars.Add(string.Join(' ', bar));
                bar.Clear();
                duration = null; // each bar states its first duration: bars stand on their own
                i++;
                continue;
            }
            if (token.StartsWith('\\'))
            {
                var item = new List<string> { token };
                for (i++; i < tokens.Count && !tokens[i].StartsWith('\\') && tokens[i] != "|" && !IsBeat(tokens[i]); i++)
                    item.Add(tokens[i]);
                string name = token[1..];
                if (HeaderTags.Contains(name))
                {
                    if (!inHeader)
                        return null; // a second track or staff: not a single-track tablature
                    if (compaction >= 2 && Simplify(name, item) is not { } kept)
                        continue;
                    header.Add(string.Join(' ', item));
                    continue;
                }
                inHeader = false;
                string joined = string.Join(' ', item);
                if (compaction >= 2 && bars.Count == 0 && FirstBarDefaults.Contains(joined))
                    continue;
                bar.Add(joined);
                continue;
            }

            inHeader = false;
            i++;
            if (compaction == 0 || !TrySplitBeat(token, out string notes, out string value, out string effects))
            {
                bar.Add(token);
                duration = null;
                firstBeat = false;
                continue;
            }
            if (compaction >= 2 && firstBeat && effects.Length > 0)
                effects = WithoutItems(effects, FirstBeatDefaults);
            firstBeat = false;
            // A chord's beat effects may follow it directly; a single note's braces would be read as
            // note effects, so a single note with beat effects keeps its explicit duration.
            if (effects.Length == 0 || notes.StartsWith('('))
            {
                if (value != duration)
                    bar.Add(":" + value);
                bar.Add(notes + effects);
                duration = value;
            }
            else
            {
                bar.Add($"{notes}.{value}{effects}");
                duration = null;
            }
        }
        if (bar.Count > 0)
            bars.Add(string.Join(' ', bar));
        return new CanonicalTab(header, bars, compaction);
    }

    private static bool IsBeat(string token) => TrySplitBeat(token, out _, out _, out _);

    /// <summary>"notes.duration{effects}": the effects are the last balanced brace group.</summary>
    private static bool TrySplitBeat(string token, out string notes, out string duration, out string effects)
    {
        notes = duration = effects = "";
        string rest = token;
        if (rest.EndsWith('}'))
        {
            int depth = 0, start = -1;
            for (int i = rest.Length - 1; i >= 0; i--)
            {
                if (rest[i] == '}')
                    depth++;
                else if (rest[i] == '{' && --depth == 0)
                {
                    start = i;
                    break;
                }
            }
            if (start <= 0)
                return false;
            effects = rest[start..];
            rest = rest[..start];
        }
        var match = NotesAndDuration.Match(rest);
        if (!match.Success || !Balanced(match.Groups["notes"].Value))
            return false;
        notes = match.Groups["notes"].Value;
        duration = match.Groups["duration"].Value;
        return true;
    }

    private static bool Balanced(string text)
    {
        int depth = 0;
        foreach (char c in text)
        {
            depth += c is '(' or '{' ? 1 : c is ')' or '}' ? -1 : 0;
            if (depth < 0)
                return false;
        }
        return depth == 0;
    }

    /// <summary>A header item without the values alphaTab would use anyway; null to leave it out.</summary>
    private static List<string>? Simplify(string name, List<string> item)
    {
        string? block = item.Count > 1 && item[^1].StartsWith('{') ? item[^1] : null;
        switch (name.ToLowerInvariant())
        {
            case "track" when block is not null:
                item[^1] = WithoutItems(block, TrackDefaults);
                break;
            case "staff" when block is not null && AlphaTexTokens.Inner(block) is ["score", "tabs"] or ["tabs", "score"]:
                return null;
            case "tuning" when block is not null && string.Join(' ', AlphaTexTokens.Inner(block)) == "label \"Guitar Standard Tuning\"":
                item[^1] = "";
                break;
            case "chord" when block is not null:
                item[^1] = WithoutItems(block, ChordDefaults);
                break;
        }
        item.RemoveAll(t => t.Length == 0);
        if (name.Equals("track", StringComparison.OrdinalIgnoreCase) && item is [_, "\"\""])
            return null; // an unnamed track with default settings
        return item;
    }

    /// <summary>"{a b c d}" without the given item sequences; "" when nothing is left.</summary>
    private static string WithoutItems(string block, string[][] items)
    {
        var inner = AlphaTexTokens.Inner(block);
        foreach (var sequence in items)
            for (int i = 0; i + sequence.Length <= inner.Count; i++)
                if (sequence.Select((t, k) => inner[i + k] == t).All(x => x))
                {
                    inner.RemoveRange(i, sequence.Length);
                    break;
                }
        return inner.Count == 0 ? "" : "{" + string.Join(' ', inner) + "}";
    }
}
