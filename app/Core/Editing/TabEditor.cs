using System.Globalization;
using System.Text;
using AlphaTab.Model;

namespace GuitarTeacher.Core.Editing;

/// <summary>A bar before and after an edit (null: the bar did not exist before, or no longer exists).</summary>
public sealed record BarChange(int Measure, string? Before, string? After);

/// <summary>
/// The result of an edit: the new text (canonical alphaTex), what changed bar by bar, and the problems
/// left elsewhere in the tablature (already there before, not blocking).
/// </summary>
public sealed record TabEditResult(string Text, string Summary, IReadOnlyList<BarChange> Changes,
                                   IReadOnlyList<string> HeaderBefore, IReadOnlyList<string> HeaderAfter,
                                   IReadOnlyList<TabIssue> OtherIssues)
{
    /// <summary>Before and after, in alphaTex, of every bar touched.</summary>
    public string Diff
    {
        get
        {
            var text = new StringBuilder();
            if (!HeaderBefore.SequenceEqual(HeaderAfter))
            {
                text.Append("En-tête :\n");
                foreach (var line in HeaderBefore.Except(HeaderAfter))
                    text.Append("- ").Append(line).Append('\n');
                foreach (var line in HeaderAfter.Except(HeaderBefore))
                    text.Append("+ ").Append(line).Append('\n');
            }
            foreach (var change in Changes)
            {
                string label = change.Before is null ? " (nouvelle)" : change.After is null ? " (supprimée)" : "";
                text.Append($"Mesure {change.Measure}{label} :\n");
                if (change.Before is not null)
                    text.Append("- ").Append(change.Before).Append('\n');
                if (change.After is not null)
                    text.Append("+ ").Append(change.After).Append('\n');
            }
            return text.Length == 0 ? "Aucun changement.\n" : text.ToString();
        }
    }
}

/// <summary>
/// The edits of a tablature, shared by the editor screen and the MCP server. Each one reads the text,
/// changes the score or its bars, writes the canonical text back and checks it: on any problem in the
/// bars it touches, nothing is applied and <see cref="TabEditException"/> says why.
/// </summary>
public static class TabEditor
{
    public const double MinTempo = 20, MaxTempo = 400;

    /// <summary>
    /// Puts a note on a string at a beat: the fret changes if the string already sounds there, else the
    /// note joins the beat (a rest becomes a note). The beat is found by its position in the bar
    /// (1 = first beat, 2.5 = "and" of 2) or by its index (from 1).
    /// </summary>
    public static TabEditResult SetNote(string text, int measure, double? position, int? beatIndex, int guitarString, int fret)
    {
        var before = TabDocument.Load(text);
        before.RequireMeasure(measure);
        if (guitarString < 1 || guitarString > before.StringCount)
            throw new TabEditException($"Corde {guitarString} : la guitare a {before.StringCount} cordes (1 = mi aigu … {before.StringCount} = la plus grave).");
        if (fret < 0 || fret > TabDocument.MaxFret)
            throw new TabEditException($"Case {fret} : les cases vont de 0 à {TabDocument.MaxFret}.");

        var score = TabText.Parse(before.Canonical.Text); // a score of its own, changed below
        var master = score.MasterBars[measure - 1];
        var beats = TabDocument.Beats(score.Tracks[0].Staves[0].Bars[measure - 1]);
        var beat = FindBeat(beats, master, measure, position, beatIndex);
        double at = TabDocument.Position(beat, master);

        int stringCount = before.StringCount;
        double alphaString = stringCount - guitarString + 1; // alphaTab counts strings from the lowest
        string summary;
        if (beat.Notes.FirstOrDefault(n => n.String == alphaString) is { } existing)
        {
            summary = $"Mesure {measure}, temps {Format(at)} : corde {guitarString} case {(int)existing.Fret} → case {fret}.";
            existing.Fret = fret;
            existing.IsDead = false;
            if (existing.IsTieDestination)
            {
                // A tied note continues the previous one: with another fret it is struck again.
                existing.IsTieDestination = false;
                existing.TieOrigin = null;
            }
        }
        else
        {
            summary = beat.IsRest
                ? $"Mesure {measure}, temps {Format(at)} : le silence devient corde {guitarString} case {fret}."
                : $"Mesure {measure}, temps {Format(at)} : corde {guitarString} case {fret} ajoutée.";
            beat.AddNote(new Note { String = alphaString, Fret = fret });
        }

        var after = Rewrite(score);
        // The written text must say what was asked.
        var check = TabDocument.Beats(after.Staff.Bars[measure - 1])
            .FirstOrDefault(b => Math.Abs(TabDocument.Position(b, after.Score.MasterBars[measure - 1]) - at) < 0.001);
        if (check is null || !check.Notes.Any(n => n.String == alphaString && (int)n.Fret == fret))
            throw new TabEditException("La note n'a pas pu être écrite à cet endroit (rien n'a été appliqué).");
        return Finish(before, after, measure, measure, summary);
    }

    /// <summary>
    /// Replaces bars <paramref name="from"/> to <paramref name="to"/> with the bars of <paramref name="alphaTex"/>
    /// (any number: the tablature grows or shrinks). <c>to = from - 1</c> inserts before <paramref name="from"/>;
    /// <c>from = count + 1</c> appends at the end. The time signature and tempo in force around the
    /// replaced bars are kept unless the new bars change them.
    /// </summary>
    public static TabEditResult ReplaceMeasures(string text, int from, int to, string alphaTex)
    {
        var before = TabDocument.Load(text);
        int count = before.MeasureCount;
        if (from < 1 || from > count + 1)
            throw new TabEditException($"Mesure de début {from} : entre 1 et {count + 1} (la tablature a {count} mesures ; {count + 1} ajoute à la fin).");
        if (to < from - 1 || to > count)
            throw new TabEditException($"Mesure de fin {to} : entre {from - 1} (insérer avant la mesure {from}) et {count}.");
        var fragment = SplitBars(alphaTex);

        var bars = before.Canonical.Bars.ToList();
        var oldNext = to < count ? before.Score.MasterBars[to] : null;
        double oldNextTempo = oldNext is null ? 0 : TempoAt(before.Score, to);
        if (from == 1)
        {
            // The first bar carries the opening time signature and tempo: kept unless the new bars set them.
            foreach (var tag in new[] { "ts", "tempo" })
                if (TagItem(bars[0], tag) is { } item && TagItem(fragment[0], tag) is null)
                    fragment[0] = item + " " + fragment[0];
        }
        bars.RemoveRange(from - 1, to - from + 1);
        bars.InsertRange(from - 1, fragment);
        int nextIndex = from - 1 + fragment.Count; // the first old bar after the new ones
        var after = Build(before.Canonical.Header, bars);

        if (oldNext is not null && nextIndex < after.MeasureCount)
        {
            // The bars after keep the signature and tempo they had.
            var next = after.Score.MasterBars[nextIndex];
            var prefix = new List<string>();
            if (TabDocument.Signature(next) != TabDocument.Signature(oldNext) && TagItem(bars[nextIndex], "ts") is null)
                prefix.Add($"\\ts ({(int)oldNext.TimeSignatureNumerator} {(int)oldNext.TimeSignatureDenominator})");
            if (Math.Abs(TempoAt(after.Score, nextIndex) - oldNextTempo) > 0.01 && TagItem(bars[nextIndex], "tempo") is null)
                prefix.Add($"\\tempo {Format(oldNextTempo)}");
            if (prefix.Count > 0)
            {
                bars[nextIndex] = string.Join(' ', prefix) + " " + bars[nextIndex];
                after = Build(before.Canonical.Header, bars);
            }
        }

        string what = to < from
            ? $"{fragment.Count} mesure(s) insérée(s) avant la mesure {from}."
            : $"Mesures {from} à {to} remplacées par {fragment.Count} mesure(s).";
        return Finish(before, after, from, from + fragment.Count - 1, what);
    }

    /// <summary>The canonical text of a new tablature: one bar of rests unless bars are given.</summary>
    public static string NewTab(string title, string? artist, double tempo, string timeSignature, string? tuning, string? measures)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new TabEditException("Il faut un titre.");
        if (tempo < MinTempo || tempo > MaxTempo)
            throw new TabEditException($"Tempo {Format(tempo)} : entre {MinTempo} et {MaxTempo} noires par minute.");
        var (numerator, denominator) = ParseSignature(timeSignature);
        var strings = Tunings.Parse(tuning)
            ?? throw new TabEditException($"Accordage « {tuning} » non compris : {string.Join(", ", Tunings.Names)}, ou les notes de la corde 1 à la plus grave (« E4 B3 G3 D3 A2 D2 »).");

        var header = new List<string> { $"\\title {Quote(title)}" };
        if (!string.IsNullOrWhiteSpace(artist))
            header.Add($"\\artist {Quote(artist)}");
        header.Add($"\\tuning {Tunings.AlphaTex(strings)}");
        var bars = string.IsNullOrWhiteSpace(measures)
            ? [$":{denominator} " + string.Join(' ', Enumerable.Repeat("r", numerator))]
            : SplitBars(measures);
        bars[0] = $"\\ts ({numerator} {denominator}) \\tempo {Format(tempo)} " + bars[0];
        var document = Build(header, bars);
        var issues = TabValidator.Check(document);
        if (issues.Count > 0)
            throw new TabEditException("Tablature refusée, rien n'a été créé :\n" + string.Join('\n', issues));
        return document.Canonical.Text;
    }

    /// <summary>What differs between two texts (an undo, a redo): bar by bar when both can be read.</summary>
    public static TabEditResult Compare(string beforeText, string afterText, string summary)
    {
        try
        {
            var before = TabDocument.Load(beforeText);
            var after = TabDocument.Load(afterText);
            return Result(before, after, summary, []);
        }
        catch (TabEditException)
        {
            return new TabEditResult(afterText, summary, [], [], [], []);
        }
    }

    public static (int Numerator, int Denominator) ParseSignature(string text)
    {
        var parts = (text ?? "").Split(['/', ' '], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 2 && int.TryParse(parts[0], out int n) && int.TryParse(parts[1], out int d)
            && n is >= 1 and <= 32 && d is 1 or 2 or 4 or 8 or 16 or 32)
            return (n, d);
        throw new TabEditException($"Signature « {text} » non comprise : écrire par exemple « 4/4 », « 3/4 » ou « 6/8 ».");
    }

    /// <summary>The bars of an alphaTex fragment, one string each (bar lines removed).</summary>
    public static List<string> SplitBars(string alphaTex)
    {
        var bars = new List<string>();
        var bar = new List<string>();
        foreach (string token in AlphaTexTokens.Split(alphaTex ?? ""))
        {
            if (token == ".")
                continue; // the old header separator
            if (token == "|")
            {
                bars.Add(string.Join(' ', bar));
                bar.Clear();
                continue;
            }
            if (token.StartsWith('\\') && TabText.HeaderTags.Contains(token[1..]))
                throw new TabEditException($"« {token} » règle toute la tablature, pas une mesure : ici, seulement des mesures (notes, silences, \\ts, \\tempo, \\ro, \\rc, \\section…).");
            bar.Add(token);
        }
        if (bar.Count > 0)
            bars.Add(string.Join(' ', bar));
        if (bars.Count == 0)
            throw new TabEditException("Aucune mesure dans le texte fourni.");
        return bars;
    }

    private static Beat FindBeat(List<Beat> beats, MasterBar master, int measure, double? position, int? beatIndex)
    {
        string list = string.Join(", ", beats.Select(b => Format(TabDocument.Position(b, master))));
        if (beatIndex is { } index)
        {
            if (index < 1 || index > beats.Count)
                throw new TabEditException($"La mesure {measure} a {beats.Count} temps notés (positions : {list}) : pas de numéro {index}.");
            return beats[index - 1];
        }
        if (position is not { } p)
            throw new TabEditException("Indiquer la position du temps (1, 2, 2.5…) ou son numéro.");
        return beats.FirstOrDefault(b => Math.Abs(TabDocument.Position(b, master) - p) < 0.01)
            ?? throw new TabEditException(
                $"Aucune note ni silence ne commence au temps {Format(p)} de la mesure {measure} (positions : {list}). "
                + "Pour placer une note là, il faut changer le rythme : réécrire la mesure avec replace_measures.");
    }

    /// <summary>The tempo in force at the start of a bar (0-based).</summary>
    internal static double TempoAt(Score score, int barIndex)
    {
        double tempo = score.Tempo;
        for (int i = 0; i <= barIndex && i < score.MasterBars.Count; i++)
            foreach (var automation in score.MasterBars[i].TempoAutomations)
                tempo = automation.Value;
        return tempo;
    }

    /// <summary>"\ts (4 4)", "\tempo 90" when the bar sets it; null otherwise.</summary>
    private static string? TagItem(string bar, string tag)
    {
        var tokens = AlphaTexTokens.Split(bar);
        int i = tokens.FindIndex(t => t.Equals("\\" + tag, StringComparison.OrdinalIgnoreCase));
        if (i < 0)
            return null;
        // \ts takes "(4 4)" or "4 4"; \tempo one value.
        int values = tag == "ts" && i + 1 < tokens.Count && !tokens[i + 1].StartsWith('(') ? 2 : 1;
        return string.Join(' ', tokens.Skip(i).Take(1 + values));
    }

    internal static TabDocument Build(IReadOnlyList<string> header, IReadOnlyList<string> bars)
    {
        var layout = new CanonicalTab(header, bars, 0);
        try
        {
            return TabDocument.Load(layout.Text);
        }
        catch (TabEditException ex)
        {
            throw new TabEditException("Modification refusée, rien n'a été appliqué. " + TabDocument.LocateError(ex.Message, layout));
        }
    }

    private static TabDocument Rewrite(Score score)
    {
        var written = TabDocument.FromScore(score);
        return TabDocument.Load(written.Canonical.Text); // as alphaTab will read it from now on
    }

    private static TabEditResult Finish(TabDocument before, TabDocument after, int touchedFrom, int touchedTo, string summary)
    {
        var issues = TabValidator.Check(after);
        var blocking = issues.Where(i => i.Measure >= touchedFrom && i.Measure <= touchedTo).ToList();
        if (blocking.Count > 0)
            throw new TabEditException("Modification refusée, rien n'a été appliqué :\n" + string.Join('\n', blocking));
        return Result(before, after, summary, issues.Where(i => i.Measure < touchedFrom || i.Measure > touchedTo).ToList());
    }

    internal static TabEditResult Result(TabDocument before, TabDocument after, string summary, IReadOnlyList<TabIssue> others)
    {
        var a = before.Canonical.Bars;
        var b = after.Canonical.Bars;
        int prefix = 0;
        while (prefix < a.Count && prefix < b.Count && a[prefix] == b[prefix])
            prefix++;
        int suffix = 0;
        while (suffix < a.Count - prefix && suffix < b.Count - prefix && a[a.Count - 1 - suffix] == b[b.Count - 1 - suffix])
            suffix++;
        var changes = new List<BarChange>();
        int changedBefore = a.Count - prefix - suffix, changedAfter = b.Count - prefix - suffix;
        for (int k = 0; k < Math.Max(changedBefore, changedAfter); k++)
            changes.Add(new BarChange(prefix + k + 1,
                k < changedBefore ? a[prefix + k] : null,
                k < changedAfter ? b[prefix + k] : null));
        return new TabEditResult(after.Canonical.Text, summary, changes, before.Canonical.Header, after.Canonical.Header, others);
    }

    internal static string Quote(string text) => "\"" + text.Trim().Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    public static string Format(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
