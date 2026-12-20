using System.Text;
using System.Text.RegularExpressions;
using GuitarTeacher.Core.Editing;
using GuitarTeacher.Core.Localization;
using GuitarTeacher.Core.Resources;

namespace GuitarTeacher.Core.Import;

/// <summary>A « notes » text that cannot become a tablature, with the reason in plain words.</summary>
public sealed class NotesTextException(string message) : Exception(message);

/// <summary>
/// Lot 24: the « notes » format, what a model writes when it reads standard notation (no tablature).
/// It is alphaTex, with each note written by its pitch as printed on the treble clef instead of
/// <c>fret.string</c>: <c>C4</c>, <c>F#4</c>, <c>Bb3</c> (key signature and accidentals applied).
/// The guitar sounds an octave lower than written; the app places each note on the neck
/// (<see cref="Fingering"/>) and writes the alphaTex the rest of the app reads.
/// <para>Hints in the note's braces, kept out of the alphaTex: <c>s5</c> string 5 imposed (a circled
/// number), <c>f3</c> left-hand finger 3 (<c>f0</c>: open string), <c>p5</c> hand position 5 (a « Case 5 »
/// box: finger 1 on fret 5), <c>tie</c> the note continues the
/// same pitch before it, without being played again. Any other effect (<c>lr</c>, <c>d</c>…) is kept.</para>
/// <para>Everything else is copied as is: header, durations, rests, chords in parentheses, bar lines,
/// repeats, comments. A note already written <c>fret.string</c> stays as it is.</para>
/// </summary>
public static class NotesText
{
    /// <summary>Fence label of an answer in this format.</summary>
    public const string Label = "notes";

    private static readonly Regex Pitch = new(@"\G([A-Ga-g])(#|b)?([0-8])(?![\w.#])", RegexOptions.CultureInvariant);
    private static readonly Regex TuningTag = new(@"\\tuning\s*\(?\s*((?:[A-Ga-g][#b]?\d\s*){4,8})\)?", RegexOptions.CultureInvariant);
    private static readonly Regex CapoTag = new(@"\\capo\s*\(?\s*(\d+)", RegexOptions.CultureInvariant);

    /// <summary>True when the text has at least one note written by its pitch.</summary>
    public static bool HasPitches(string text) => Scan(text).Notes.Count > 0;

    /// <summary>
    /// The alphaTex of a « notes » text. The tuning and capo come from the arguments, else from the
    /// text's own <c>\tuning</c> and <c>\capo</c>, else standard tuning without capo.
    /// </summary>
    /// <exception cref="NotesTextException">A hint not understood, or notes that cannot be played.</exception>
    public static string ToAlphaTex(string text, IReadOnlyList<int>? tuning = null, int? capo = null)
    {
        tuning ??= TuningTag.Match(text) is { Success: true } t
            ? Tunings.Parse(t.Groups[1].Value) ?? throw new NotesTextException(Lang.F(CoreText.NotesText_AccordageIllisible, t.Groups[1].Value.Trim()))
            : Tunings.Parse("standard")!;
        capo ??= CapoTag.Match(text) is { Success: true } c ? int.Parse(c.Groups[1].Value) : 0;
        var openStrings = tuning.Select(m => m + capo.Value).ToList();

        var scan = Scan(text);
        foreach (var note in scan.Notes)
            ReadHints(note, tuning.Count);

        // The notes played (not tied), beat by beat, through the fingering.
        var played = scan.Groups.Select(g => g.Where(n => !n.Tie).ToList()).ToList();
        var nonEmpty = played.Where(g => g.Count > 0).ToList();
        IReadOnlyList<IReadOnlyList<Placement>> placements;
        try
        {
            placements = Fingering.Place(
                nonEmpty.Select(g => (IReadOnlyList<FingeringNote>)g.Select(n => new FingeringNote(n.Midi - 12, n.String, n.Finger, n.Position)).ToList()).ToList(),
                openStrings);
        }
        catch (FingeringException ex)
        {
            var group = nonEmpty[ex.Group];
            var note = ex.Note is { } i ? group[i] : null;
            throw new NotesTextException(ex.Reason switch
            {
                Fingering.Reason.OutOfRange => Lang.F(CoreText.NotesText_NoteHorsManche, note!.Bar, note.Name),
                Fingering.Reason.WrongString => Lang.F(CoreText.NotesText_CordeImpossible, note!.Bar, note.Name, note.String ?? 0),
                _ => Lang.F(CoreText.NotesText_AccordInjouable, group[0].Bar, string.Join(' ', group.Select(n => n.Name))),
            });
        }
        for (int g = 0; g < nonEmpty.Count; g++)
            for (int n = 0; n < nonEmpty[g].Count; n++)
                nonEmpty[g][n].Placement = placements[g][n];

        // A tied note keeps the string of the same pitch just before it.
        for (int g = 0; g < scan.Groups.Count; g++)
            foreach (var note in scan.Groups[g].Where(n => n.Tie))
            {
                var previous = scan.Groups.Take(g).Reverse().SelectMany(x => x).FirstOrDefault(n => n.Midi == note.Midi && n.Placement is not null);
                if (previous?.Placement is not { } place
                    || scan.Groups[g].Any(n => n != note && n.Placement is { } other && other.String == place.String))
                    throw new NotesTextException(Lang.F(CoreText.NotesText_LiaisonSansNote, note.Bar, note.Name));
                note.Placement = place;
            }

        var output = new StringBuilder(text);
        foreach (var note in scan.Notes.OrderByDescending(n => n.Start))
        {
            var place = note.Placement!.Value;
            string written = (note.Tie ? "-" : place.Fret.ToString(System.Globalization.CultureInfo.InvariantCulture)) + "." + place.String;
            if (note.Effects.Count > 0)
                written += "{" + string.Join(' ', note.Effects) + "}";
            output.Remove(note.Start, note.End - note.Start).Insert(note.Start, written);
        }
        return output.ToString();
    }

    private sealed class Note
    {
        public required int Start { get; init; }
        public required int End { get; init; }
        public required string Name { get; init; }
        public required int Midi { get; init; }
        public required int Bar { get; init; }
        public required string Braces { get; init; }
        public int? String { get; set; }
        public int? Finger { get; set; }
        public int? Position { get; set; }
        public bool Tie { get; set; }
        public List<string> Effects { get; } = [];
        public Placement? Placement { get; set; }
    }

    private sealed record ScanResult(List<Note> Notes, List<List<Note>> Groups);

    // Walks the text as alphaTex: strings, comments and the arguments of a tag are skipped; a pitch
    // starts a beat of its own, unless it is inside a chord's parentheses.
    private static ScanResult Scan(string text)
    {
        var notes = new List<Note>();
        var groups = new List<List<Note>>();
        List<Note>? chord = null;
        int bar = 1;
        int i = 0;
        while (i < text.Length)
        {
            char c = text[i];
            if (c == '"')
                i = SkipQuoted(text, i);
            else if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
                i = text.IndexOf('\n', i) is var end and >= 0 ? end : text.Length;
            else if (c == '/' && i + 1 < text.Length && text[i + 1] == '*')
                i = text.IndexOf("*/", i + 2, StringComparison.Ordinal) is var end and >= 0 ? end + 2 : text.Length;
            else if (c == '\\')
            {
                int nameStart = ++i;
                while (i < text.Length && char.IsLetter(text[i]))
                    i++;
                if (text.AsSpan(nameStart, i - nameStart).Equals("tuning", StringComparison.OrdinalIgnoreCase))
                {
                    // Its notes (« E4 B3 G3… ») are strings, not notes to place: up to the end of the line or the next tag.
                    while (i < text.Length && text[i] is not ('\n' or '\\' or '|'))
                        i++;
                    continue;
                }
                int j = i;
                while (j < text.Length && text[j] is ' ' or '\t')
                    j++;
                if (j < text.Length && text[j] == '(')
                    i = SkipBalanced(text, j, '(', ')');
            }
            else if (c == '|')
            {
                bar++;
                i++;
            }
            else if (c == '(')
            {
                chord = [];
                i++;
            }
            else if (c == ')')
            {
                if (chord is { Count: > 0 })
                    groups.Add(chord);
                chord = null;
                i++;
            }
            else if (c == '{')
                i = SkipBalanced(text, i, '{', '}');
            else if (StartsToken(text, i) && Pitch.Match(text, i) is { Success: true } m)
            {
                int end = i + m.Length;
                string braces = "";
                if (end < text.Length && text[end] == '{')
                {
                    int close = SkipBalanced(text, end, '{', '}');
                    braces = text[(end + 1)..(close - 1)];
                    end = close;
                }
                string name = char.ToUpperInvariant(m.Groups[1].Value[0]) + m.Groups[2].Value + m.Groups[3].Value;
                var note = new Note
                {
                    Start = i, End = end, Name = name, Bar = bar, Braces = braces,
                    Midi = Music.NoteNames.Parse(name)!.Value,
                };
                notes.Add(note);
                if (chord is not null)
                    chord.Add(note);
                else
                    groups.Add([note]);
                i = end;
            }
            else
                i++;
        }
        return new ScanResult(notes, groups);
    }

    private static bool StartsToken(string text, int i) =>
        i == 0 || char.IsWhiteSpace(text[i - 1]) || text[i - 1] is '(' or '|' or ')' or '}';

    private static int SkipQuoted(string text, int i)
    {
        int end = text.IndexOf('"', i + 1);
        return end < 0 ? text.Length : end + 1;
    }

    // Index just after the bracket that closes the one at i (quotes inside are skipped).
    private static int SkipBalanced(string text, int i, char open, char close)
    {
        int depth = 0;
        while (i < text.Length)
        {
            char c = text[i];
            if (c == '"')
            {
                i = SkipQuoted(text, i);
                continue;
            }
            if (c == open)
                depth++;
            else if (c == close && --depth == 0)
                return i + 1;
            i++;
        }
        return text.Length;
    }

    private static readonly Regex StringHint = new(@"^s(\d+)$", RegexOptions.CultureInvariant);
    private static readonly Regex FingerHint = new(@"^f(\d+)$", RegexOptions.CultureInvariant);
    private static readonly Regex PositionHint = new(@"^p(\d+)$", RegexOptions.CultureInvariant);

    private static void ReadHints(Note note, int stringCount)
    {
        foreach (string item in note.Braces.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (StringHint.Match(item) is { Success: true } s)
            {
                int value = int.Parse(s.Groups[1].Value);
                if (value < 1 || value > stringCount)
                    throw Unknown(note, item, stringCount);
                note.String = value;
            }
            else if (FingerHint.Match(item) is { Success: true } f)
            {
                int value = int.Parse(f.Groups[1].Value);
                if (value > 4)
                    throw Unknown(note, item, stringCount);
                note.Finger = value;
            }
            else if (PositionHint.Match(item) is { Success: true } box)
            {
                int value = int.Parse(box.Groups[1].Value);
                if (value < 1 || value > Fingering.MaxFret - 3)
                    throw Unknown(note, item, stringCount);
                note.Position = value;
            }
            else if (item == "tie")
                note.Tie = true;
            else
                note.Effects.Add(item);
        }
    }

    private static NotesTextException Unknown(Note note, string item, int stringCount) =>
        new(Lang.F(CoreText.NotesText_IndicationInconnue, note.Bar, item, note.Name, stringCount));
}
