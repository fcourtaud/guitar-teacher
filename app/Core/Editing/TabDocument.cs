using System.Globalization;
using System.Text.RegularExpressions;
using AlphaTab.Model;
using GuitarTeacher.Core.Import;
using GuitarTeacher.Core.Music;

namespace GuitarTeacher.Core.Editing;

/// <summary>An edit or a reading that cannot be done; the message says why, in words the user (or Claude) can act on.</summary>
public sealed class TabEditException(string message) : Exception(message);

/// <summary>A note as written: string (1 = high E … 6 = low E), fret, and its effects in alphaTex words (h, sl, b, pm, t…).</summary>
public sealed record NoteView(int String, int Fret, IReadOnlyList<string> Effects);

/// <summary>
/// A beat of a bar. <see cref="Position"/> counts in the time signature's beat unit from 1
/// (1 = first beat, 2.5 = "and" of 2); <see cref="Index"/> counts the beats from 1.
/// </summary>
public sealed record BeatView(int Index, double Position, string Duration, int Value, int Dots, string? Tuplet,
                              bool Rest, IReadOnlyList<NoteView> Notes, IReadOnlyList<string> Effects);

/// <summary>A bar, numbered from 1 as printed (repeats not unfolded).</summary>
public sealed record MeasureView(int Number, string TimeSignature, double? TempoChange, string? Section,
                                 bool RepeatStart, int RepeatEndCount, int? AlternateEnding,
                                 string AlphaTex, IReadOnlyList<BeatView> Beats, IReadOnlyList<string> Problems);

public sealed record SectionView(int Measure, string Name);

public sealed record TabInfo(string Title, string Artist, double Tempo, string TimeSignature, string Tuning,
                             int Capo, int MeasureCount, int StringCount, IReadOnlyList<SectionView> Sections,
                             IReadOnlyList<string> TimeSignatureChanges, IReadOnlyList<string> TempoChanges,
                             IReadOnlyList<ChordView> Chords);

/// <summary>
/// A tablature read from alphaTex, ready to be read or edited bar by bar: the alphaTab score and
/// its canonical text (<see cref="TabText"/>). Only single-track, single-staff tablatures are edited.
/// </summary>
public sealed class TabDocument
{
    public const int TicksPerQuarter = 960;
    public const int MaxFret = 24;

    private TabDocument(Score score, CanonicalTab canonical)
    {
        Score = score;
        Canonical = canonical;
    }

    public Score Score { get; }
    public CanonicalTab Canonical { get; }
    public Staff Staff => Score.Tracks[0].Staves[0];
    public int StringCount => Staff.Tuning.Count;
    public int MeasureCount => Score.MasterBars.Count;

    /// <summary>Reads a tablature; throws <see cref="TabEditException"/> with alphaTab's diagnostics when it cannot.</summary>
    public static TabDocument Load(string alphaTex)
    {
        if (string.IsNullOrWhiteSpace(alphaTex))
            throw new TabEditException("La tablature est vide.");
        Score score;
        try
        {
            score = TabText.Parse(alphaTex);
        }
        catch (Exception ex)
        {
            throw new TabEditException("alphaTab ne peut pas lire le texte : " + AlphaTexCheck.Describe(ex));
        }
        return FromScore(score);
    }

    public static TabDocument FromScore(Score score)
    {
        if (score.Tracks.Count != 1 || score.Tracks[0].Staves.Count != 1)
            throw new TabEditException($"Cette tablature a {score.Tracks.Count} pistes : l'édition mesure par mesure ne gère qu'une seule piste de guitare.");
        if (score.Tracks[0].Staves[0].Tuning.Count == 0)
            throw new TabEditException("La piste n'est pas une tablature (pas d'accordage).");
        var canonical = TabText.Write(score)
            ?? throw new TabEditException("Le texte de cette tablature ne peut pas être découpé en mesures (format non géré).");
        return new TabDocument(score, canonical);
    }

    public TabInfo Info()
    {
        var first = Score.MasterBars[0];
        var sections = new List<SectionView>();
        var signatures = new List<string>();
        var tempos = new List<string>();
        string? lastSignature = null;
        foreach (var bar in Score.MasterBars)
        {
            int number = (int)bar.Index + 1;
            if (bar.Section is { } s)
                sections.Add(new SectionView(number, string.IsNullOrEmpty(s.Text) ? s.Marker : $"{s.Marker} {s.Text}".Trim()));
            string signature = Signature(bar);
            if (lastSignature is not null && signature != lastSignature)
                signatures.Add($"mesure {number} : {signature}");
            lastSignature = signature;
            if (number > 1)
                foreach (var tempo in bar.TempoAutomations)
                    tempos.Add($"mesure {number} : {tempo.Value.ToString("0.##", CultureInfo.InvariantCulture)}");
        }
        return new TabInfo(
            Score.Title ?? "", Score.Artist ?? "", Score.Tempo, Signature(first), TuningText(),
            (int)Staff.Capo, MeasureCount, StringCount, sections, signatures, tempos, TabHeader.Chords(Canonical));
    }

    /// <summary>"E4 B3 G3 D3 A2 E2 (standard)", from string 1 (high) to the lowest.</summary>
    public string TuningText()
    {
        var names = Staff.Tuning.Select(m => NoteNames.Name((int)m)).ToList();
        string text = string.Join(' ', names);
        return Tunings.NameOf(Staff.Tuning.Select(m => (int)m).ToList()) is { } name ? $"{text} ({name})" : text;
    }

    public static string Signature(MasterBar bar) => $"{(int)bar.TimeSignatureNumerator}/{(int)bar.TimeSignatureDenominator}";

    /// <summary>Ticks of one beat of the time signature (a quarter in 4/4, an eighth in 6/8).</summary>
    public static double BeatUnitTicks(MasterBar bar) => TicksPerQuarter * 4.0 / Math.Max(1, bar.TimeSignatureDenominator);

    public static double BarTicks(MasterBar bar) => bar.TimeSignatureNumerator * BeatUnitTicks(bar);

    /// <summary>Checks a measure number given by the caller (from 1).</summary>
    public void RequireMeasure(int measure, string what = "mesure")
    {
        if (measure < 1 || measure > MeasureCount)
            throw new TabEditException($"La {what} {measure} n'existe pas : la tablature a {MeasureCount} mesure(s), numérotées de 1 à {MeasureCount}.");
    }

    public IReadOnlyList<MeasureView> Measures(int from, int to)
    {
        RequireMeasure(from);
        RequireMeasure(to);
        if (to < from)
            throw new TabEditException($"Intervalle vide : de la mesure {from} à la mesure {to}.");
        var problems = TabValidator.Check(this, from, to);
        var result = new List<MeasureView>();
        for (int number = from; number <= to; number++)
        {
            var master = Score.MasterBars[number - 1];
            var bar = Staff.Bars[number - 1];
            var beats = Beats(bar).Select((b, i) => View(b, i + 1, master)).ToList();
            result.Add(new MeasureView(
                number, Signature(master),
                number > 1 && master.TempoAutomations.Count > 0 ? master.TempoAutomations[0].Value : null,
                master.Section is { } s ? $"{s.Marker} {s.Text}".Trim() : null,
                master.IsRepeatStart, master.IsRepeatEnd ? (int)master.RepeatCount : 0,
                master.AlternateEndings != 0 ? (int)master.AlternateEndings : null,
                Canonical.Bars[number - 1], beats,
                problems.Where(p => p.Measure == number).Select(p => p.Message).ToList()));
        }
        return result;
    }

    /// <summary>The beats of a bar's first voice (grace notes left aside).</summary>
    public static List<Beat> Beats(Bar bar) =>
        bar.Voices.Count == 0 ? [] : bar.Voices[0].Beats.Where(b => b.GraceType == GraceType.None).ToList();

    public static double Position(Beat beat, MasterBar master) =>
        Math.Round(1 + beat.PlaybackStart / BeatUnitTicks(master), 3);

    private BeatView View(Beat beat, int index, MasterBar master)
    {
        var notes = beat.Notes
            .Select(n => new NoteView(StringCount - (int)n.String + 1, (int)n.Fret, NoteEffects(n)))
            .OrderBy(n => n.String)
            .ToList();
        var effects = new List<string>();
        if (beat.HasChord && beat.Chord is { } chord)
            effects.Add($"accord « {chord.Name} »");
        if (beat.IsPalmMute && notes.All(n => !n.Effects.Contains("pm")))
            effects.Add("pm");
        if (beat.IsLetRing)
            effects.Add("lr");
        if (beat.PickStroke != PickStroke.None)
            effects.Add(beat.PickStroke == PickStroke.Up ? "su" : "sd");
        int value = (int)beat.Duration;
        int dots = (int)beat.Dots;
        string? tuplet = beat.HasTuplet ? $"{(int)beat.TupletNumerator}:{(int)beat.TupletDenominator}" : null;
        return new BeatView(index, Position(beat, master), DurationName(value, dots, tuplet), value, dots, tuplet,
                            beat.IsRest, notes, effects);
    }

    private static List<string> NoteEffects(Note n)
    {
        var effects = new List<string>();
        if (n.IsTieDestination) effects.Add("t");
        if (n.IsHammerPullOrigin) effects.Add("h");
        if (n.SlideOutType != SlideOutType.None) effects.Add("sl");
        if (n.HasBend) effects.Add("b");
        if (n.IsPalmMute) effects.Add("pm");
        if (n.IsDead) effects.Add("x");
        if (n.IsLetRing) effects.Add("lr");
        if (n.Vibrato != VibratoType.None) effects.Add("v");
        if (n.IsGhost) effects.Add("g");
        if (n.IsStaccato) effects.Add("st");
        if (n.IsHarmonic) effects.Add("harmonique");
        return effects;
    }

    /// <summary>"noire", "croche pointée", "croche (triolet)"…</summary>
    public static string DurationName(int value, int dots = 0, string? tuplet = null)
    {
        string name = value switch
        {
            1 => "ronde",
            2 => "blanche",
            4 => "noire",
            8 => "croche",
            16 => "double croche",
            32 => "triple croche",
            64 => "quadruple croche",
            _ => $"1/{value}",
        };
        if (dots == 1)
            name += " pointée";
        else if (dots >= 2)
            name += " doublement pointée";
        if (tuplet is not null)
            name += tuplet == "3:2" ? " (triolet)" : $" ({tuplet})";
        return name;
    }

    // "AT218(20,5)": alphaTab's position (line, column) in the text.
    private static readonly Regex DiagnosticPosition = new(@"\((\d+),(\d+)\)");

    /// <summary>The measure (from 1) a line of the canonical text belongs to, or null for the header.</summary>
    public static int? MeasureOfLine(CanonicalTab canonical, int line) =>
        line > canonical.Header.Count ? line - canonical.Header.Count : null;

    /// <summary>alphaTab's error with the measure it points at, when the text is in canonical form.</summary>
    public static string LocateError(string message, CanonicalTab layout)
    {
        var match = DiagnosticPosition.Match(message);
        if (match.Success && MeasureOfLine(layout, int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)) is { } measure
            && measure <= layout.Bars.Count)
            return $"Erreur dans la mesure {measure} : {message}";
        return message;
    }
}
