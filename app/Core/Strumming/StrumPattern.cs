using GuitarTeacher.Core.Songs;

namespace GuitarTeacher.Core.Strumming;

/// <summary>Lot 28: which way a stroke goes. Written on the score; the app does not hear it (LOT-28).</summary>
public enum StrokeDirection
{
    None,
    Down,
    Up,
}

/// <summary>
/// One stroke of a strum pattern: where it falls (seconds and beats from the start of the pattern,
/// at the song's tempo), its written direction, whether the strings are muted (x), the notes of the
/// chord, and how it is counted (« 1 », « & », « e », « a »).
/// </summary>
public sealed record Stroke(int Index, double Seconds, double Beat, StrokeDirection Direction, bool Muted, IReadOnlyList<int> Midi, string Count)
{
    /// <summary>Techniques bits for the engine (gt_engine.h): muted strum, downstroke, upstroke.</summary>
    public int EngineTechniques => (Muted ? (int)Technique.MutedStrum : 0)
        | Direction switch { StrokeDirection.Down => (int)Technique.StrumDown, StrokeDirection.Up => (int)Technique.StrumUp, _ => 0 };
}

/// <summary>
/// Lot 28: the strum pattern of a passage: the bars of the song whose strokes repeat, taken once.
/// It is played in a loop on the rhythm screen, strings muted, to learn the rhythm alone.
/// </summary>
public sealed class StrumPattern
{
    /// <summary>Longest pattern looked for, in bars.</summary>
    public const int MaxBars = 4;

    public required IReadOnlyList<Stroke> Strokes { get; init; }

    /// <summary>The score's bar number (0-based) of the pattern's first bar.</summary>
    public required int FirstBar { get; init; }

    public required int BarCount { get; init; }

    /// <summary>Beats per bar and the beat's note value (4/4: 4 and 4; 6/8: 6 and 8).</summary>
    public required int BeatsPerBar { get; init; }
    public required int BeatUnit { get; init; }

    /// <summary>The song's tempo on the pattern, in beats (of <see cref="BeatUnit"/>) per minute.</summary>
    public required double Bpm { get; init; }

    public required double LengthSeconds { get; init; }

    public double BeatSeconds => 60.0 / Bpm;

    public double BarSeconds => BeatsPerBar * BeatSeconds;

    public int BeatCount => BeatsPerBar * BarCount;

    /// <summary>
    /// The pattern of a passage: the strummed bars from <paramref name="fromBar"/> to
    /// <paramref name="toBar"/> (score bars, 0-based; null: from the first strummed bar of the song),
    /// reduced to the shortest group of 1, 2 or 4 bars that repeats. Null without strums.
    /// </summary>
    public static StrumPattern? FromSong(Song song, int? fromBar = null, int? toBar = null)
    {
        // Bars in playing order (repeats unfolded), with their strokes, as long as they follow each other.
        var playing = new List<(BarTime Bar, List<ExpectedEvent> Strokes)>();
        foreach (var bar in song.Bars)
        {
            if (fromBar is { } from && bar.BarIndex < from)
                continue;
            if (toBar is { } to && bar.BarIndex > to)
                break;
            var strokes = song.Events.Where(e => e.TimeSeconds >= bar.StartSeconds - 1e-6 && e.TimeSeconds < bar.EndSeconds - 1e-6 && e.IsStrum).ToList();
            if (strokes.Count == 0)
            {
                if (playing.Count > 0)
                    break; // the strummed passage ends
                continue;
            }
            playing.Add((bar, strokes));
            if (playing.Count >= MaxBars * 2)
                break;
        }
        if (playing.Count == 0)
            return null;

        var signatures = playing.Select(p => Signature(p.Bar, p.Strokes)).ToList();
        int period = new[] { 1, 2, 4 }.FirstOrDefault(k => k <= signatures.Count
            && Enumerable.Range(0, signatures.Count).All(i => signatures[i] == signatures[i % k]));
        if (period == 0)
            period = Math.Min(2, playing.Count);

        var first = playing[0].Bar;
        var master = song.Score.MasterBars[Math.Clamp(first.BarIndex, 0, song.Score.MasterBars.Count - 1)];
        int beatsPerBar = Math.Max(1, (int)master.TimeSignatureNumerator);
        int beatUnit = Math.Max(1, (int)master.TimeSignatureDenominator);
        double barSeconds = first.EndSeconds - first.StartSeconds;
        double beatSeconds = barSeconds / beatsPerBar;

        var strokesOut = new List<Stroke>();
        double origin = first.StartSeconds;
        for (int b = 0; b < period; b++)
        {
            var (bar, events) = playing[b];
            foreach (var e in events)
            {
                // In the pattern's own time: each bar laid at its place, whatever the song's tempo changes.
                double inBar = (e.TimeSeconds - bar.StartSeconds) / Math.Max(1e-6, bar.EndSeconds - bar.StartSeconds) * barSeconds;
                double seconds = b * barSeconds + inBar;
                double beat = seconds / beatSeconds;
                strokesOut.Add(new Stroke(strokesOut.Count, seconds, beat, DirectionOf(e), e.Techniques.HasFlag(Technique.MutedStrum),
                                          e.Notes.Select(n => n.Midi).ToList(), CountOf(beat - b * beatsPerBar, beatUnit)));
            }
        }
        return new StrumPattern
        {
            Strokes = strokesOut,
            FirstBar = first.BarIndex,
            BarCount = period,
            BeatsPerBar = beatsPerBar,
            BeatUnit = beatUnit,
            Bpm = 60.0 / beatSeconds,
            LengthSeconds = period * barSeconds,
        };
    }

    public static StrokeDirection DirectionOf(ExpectedEvent e) =>
        e.Techniques.HasFlag(Technique.StrumDown) ? StrokeDirection.Down
        : e.Techniques.HasFlag(Technique.StrumUp) ? StrokeDirection.Up
        : StrokeDirection.None;

    /// <summary>
    /// How a stroke is counted: the beat number on the beat (« 1 »), « & » halfway, « e » and « a » on
    /// the quarters of a beat; « · » elsewhere. In 6/8 (eighth beats) every eighth is numbered.
    /// </summary>
    public static string CountOf(double beatInBar, int beatUnit)
    {
        double rounded = Math.Round(beatInBar * 4) / 4;
        if (Math.Abs(rounded - beatInBar) > 0.04)
            return "·";
        double fraction = rounded - Math.Floor(rounded);
        if (fraction < 1e-9)
            return ((int)Math.Floor(rounded) + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (beatUnit >= 8)
            return "·";
        return fraction switch { 0.5 => "&", 0.25 => "e", _ => "a" };
    }

    /// <summary>A bar's strokes, to compare bars: their place in the bar, direction and mute.</summary>
    private static string Signature(BarTime bar, List<ExpectedEvent> strokes)
    {
        double length = Math.Max(1e-6, bar.EndSeconds - bar.StartSeconds);
        return string.Join(";", strokes.Select(e =>
            $"{Math.Round((e.TimeSeconds - bar.StartSeconds) / length * 96)}{DirectionOf(e)}{(e.Techniques.HasFlag(Technique.MutedStrum) ? "x" : "")}"));
    }
}
