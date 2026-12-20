using AlphaTab.Model;

namespace GuitarTeacher.Core.Songs;

/// <summary>Playing techniques on an expected event (several can combine).</summary>
[Flags]
public enum Technique
{
    None = 0,
    Bend = 1,
    Slide = 2,
    /// <summary>Hammer-on or pull-off: the note is not picked again.</summary>
    HammerPull = 4,
    PalmMute = 8,
    /// <summary>Lot 28: a muted strum (dead notes only, written x): an attack with no pitch, no notes expected.</summary>
    MutedStrum = 16,
    /// <summary>Lot 28: a downstroke written on the beat (brush down or pick stroke down): low strings first.</summary>
    StrumDown = 32,
    /// <summary>Lot 28: an upstroke written on the beat: high strings first.</summary>
    StrumUp = 64,
}

/// <summary>One note to play: guitar string (1 = high E, 6 = low E), fret and MIDI pitch.</summary>
public sealed record ExpectedNote(int String, int Fret, int Midi);

/// <summary>
/// What the player must play at one moment of the song, in playing order (repeats unfolded).
/// <see cref="BeatId"/> links it to the alphaTab beat drawn on the tablature (cursor, colours).
/// </summary>
public sealed record ExpectedEvent(
    int Id,
    double TimeSeconds,
    double DurationSeconds,
    IReadOnlyList<ExpectedNote> Notes,
    Technique Techniques,
    int BarIndex,
    double BeatId)
{
    /// <summary>No new attack: every note continues from the previous one (legato).</summary>
    public bool IsLegato => Techniques.HasFlag(Technique.HammerPull) || Techniques.HasFlag(Technique.Slide);

    /// <summary>Lot 28: a stroke of a strum pattern: a muted strum, or a chord with a written direction.</summary>
    public bool IsStrum => Techniques.HasFlag(Technique.MutedStrum)
        || (Notes.Count >= 2 && (Techniques.HasFlag(Technique.StrumDown) || Techniques.HasFlag(Technique.StrumUp)));
}

/// <summary>A bar as played (repeats unfolded): its number in the score (0-based) and its time span.</summary>
public sealed record BarTime(int BarIndex, double StartSeconds, double EndSeconds);

/// <summary>A metronome beat in song seconds (negative for the count-in bar); Accent = first beat of a bar.</summary>
public sealed record SongBeat(double Time, bool Accent);

/// <summary>A loaded song: the alphaTab score (for display) and the expected events (for playing).</summary>
public sealed class Song
{
    public required string Title { get; init; }
    public required string Artist { get; init; }
    public required string SourcePath { get; init; }
    public required Score Score { get; init; }
    public required int TrackIndex { get; init; }
    public required double InitialTempo { get; init; }
    public required IReadOnlyList<ExpectedEvent> Events { get; init; }

    /// <summary>Bars in playing order (repeats unfolded).</summary>
    public required IReadOnlyList<BarTime> Bars { get; init; }

    /// <summary>Metronome grid in playing order, starting with one count-in bar before 0.</summary>
    public required IReadOnlyList<SongBeat> Beats { get; init; }

    /// <summary>Length of the bar playing at <paramref name="position"/> (count-in length from there).</summary>
    public double BarDurationAt(double position)
    {
        var bar = Bars.FirstOrDefault(b => position >= b.StartSeconds - 1e-9 && position < b.EndSeconds) ?? Bars.FirstOrDefault();
        return bar is null ? 2.0 : bar.EndSeconds - bar.StartSeconds;
    }

    /// <summary>Capo fret written in the file (0: none). The events' pitches include it, unless <see cref="CapoIgnored"/>.</summary>
    public int Capo { get; init; }

    /// <summary>Played without the capo: same strings and frets, every pitch <see cref="Capo"/> semitones lower.</summary>
    public bool CapoIgnored { get; init; }

    /// <summary>The song as played without its capo (itself when it has none or already ignores it).</summary>
    public Song WithoutCapo() => Capo == 0 || CapoIgnored ? this : new Song
    {
        Title = Title,
        Artist = Artist,
        SourcePath = SourcePath,
        Score = Score,
        TrackIndex = TrackIndex,
        InitialTempo = InitialTempo,
        Events = Events.Select(e => e with { Notes = e.Notes.Select(n => n with { Midi = n.Midi - Capo }).ToList() }).ToList(),
        Bars = Bars,
        Beats = Beats,
        Capo = Capo,
        CapoIgnored = true,
    };

    public Track Track => Score.Tracks[TrackIndex];

    public double DurationSeconds => Bars.Count == 0 ? 0 : Bars[^1].EndSeconds;

    /// <summary>Index of the event sounding at <paramref name="position"/> (the last one started), or -1 before the first.</summary>
    public int EventIndexAt(double position)
    {
        int low = 0, high = Events.Count - 1, found = -1;
        while (low <= high)
        {
            int mid = (low + high) / 2;
            if (Events[mid].TimeSeconds <= position + 1e-9)
            {
                found = mid;
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }
        return found;
    }

    /// <summary>
    /// Time span from the first play of bar <paramref name="fromBar"/> to the end of the first play of
    /// <paramref name="toBar"/> after it (bar numbers as printed, from 1). Null when not found.
    /// </summary>
    public (double Start, double End)? LoopSpan(int fromBar, int toBar)
    {
        int first = Bars.ToList().FindIndex(b => b.BarIndex == fromBar - 1);
        if (first < 0)
            return null;
        for (int i = first; i < Bars.Count; i++)
            if (Bars[i].BarIndex == toBar - 1)
                return (Bars[first].StartSeconds, Bars[i].EndSeconds);
        return null;
    }
}
