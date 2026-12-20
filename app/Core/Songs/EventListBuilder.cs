using AlphaTab;
using AlphaTab.Midi;
using AlphaTab.Model;

namespace GuitarTeacher.Core.Songs;

/// <summary>
/// Turns an alphaTab score into the list of events to play, in playing order: alphaTab's own
/// MIDI generator unfolds repeats and alternate endings, and its tempo events give the seconds.
/// </summary>
public static class EventListBuilder
{
    private const double TicksPerQuarter = 960.0; // alphaTab's MIDI resolution

    public static IReadOnlyList<ExpectedEvent> Build(Score score, int trackIndex) => BuildAll(score, trackIndex).Events;

    public static (IReadOnlyList<ExpectedEvent> Events, IReadOnlyList<BarTime> Bars, IReadOnlyList<SongBeat> Beats) BuildAll(Score score, int trackIndex)
    {
        var tempo = new TempoRecorder();
        var generator = new MidiFileGenerator(score, new AlphaTab.Settings(), tempo);
        generator.Generate();
        var clock = new TempoMap(tempo.Changes, score.Tempo);
        var track = score.Tracks[trackIndex];

        var events = new List<ExpectedEvent>();
        var bars = new List<BarTime>();
        var beats = new List<SongBeat>();
        foreach (var masterBar in generator.TickLookup.MasterBars)
        {
            bars.Add(new BarTime((int)masterBar.MasterBar.Index, clock.Seconds(masterBar.Start), clock.Seconds(masterBar.End)));

            // Metronome beats: the time signature's beat unit (a quarter in 4/4, an eighth in 6/8).
            int numerator = Math.Max(1, (int)masterBar.MasterBar.TimeSignatureNumerator);
            double beatTicks = TicksPerQuarter * 4.0 / Math.Max(1, masterBar.MasterBar.TimeSignatureDenominator);
            if (beats.Count == 0)
            {
                // Count-in: one bar before the start, at the opening tempo and signature.
                double beatSeconds = clock.Seconds(beatTicks);
                for (int k = 0; k < numerator; k++)
                    beats.Add(new SongBeat(-(numerator - k) * beatSeconds, k == 0));
            }
            for (int k = 0; k < numerator && masterBar.Start + k * beatTicks < masterBar.End - 1; k++)
                beats.Add(new SongBeat(clock.Seconds(masterBar.Start + k * beatTicks), k == 0));
            for (var lookup = masterBar.FirstBeat; lookup != null; lookup = lookup.NextBeat)
            {
                foreach (var item in lookup.HighlightedBeats)
                {
                    var beat = item.Beat;
                    if (beat.Voice.Bar.Staff.Track != track || beat.Voice.Index != 0)
                        continue;
                    var notes = PlayedNotes(beat, track);
                    var techniques = Techniques(beat);
                    // Lot 28: dead notes only (x x x) is a muted strum, an attack without pitch.
                    if (notes.Count == 0 && beat.Notes.Count > 0 && beat.Notes.All(n => n.IsDead))
                        techniques |= Technique.MutedStrum;
                    else if (notes.Count == 0)
                        continue; // rest or tied notes only: nothing new to play

                    double start = masterBar.Start + lookup.Start;
                    double end = start + lookup.Duration;
                    double time = clock.Seconds(start);
                    events.Add(new ExpectedEvent(
                        events.Count, time, clock.Seconds(end) - time, notes,
                        techniques, (int)masterBar.MasterBar.Index, beat.Id));
                }
            }
        }
        return (events, bars, beats);
    }

    private static List<ExpectedNote> PlayedNotes(Beat beat, Track track)
    {
        int stringCount = track.Staves[0].Tuning.Count;
        var notes = new List<ExpectedNote>();
        foreach (var note in beat.Notes)
        {
            if (note.IsTieDestination || note.IsDead)
                continue;
            // alphaTab numbers strings from the lowest (1); guitarists from the highest (1 = high E).
            notes.Add(new ExpectedNote(stringCount - (int)note.String + 1, (int)note.Fret, (int)note.RealValue));
        }
        notes.Sort((a, b) => a.Midi.CompareTo(b.Midi));
        return notes;
    }

    private static Technique Techniques(Beat beat)
    {
        var result = Technique.None;
        foreach (var note in beat.Notes)
        {
            if (note.HasBend)
                result |= Technique.Bend;
            if (note.IsHammerPullDestination)
                result |= Technique.HammerPull;
            if (note.SlideInType != SlideInType.None || IsSlideDestination(note))
                result |= Technique.Slide;
            if (note.IsPalmMute)
                result |= Technique.PalmMute;
        }
        // Lot 28: the stroke written on the beat: a brush (strum arrow) or a pick stroke (⊓ / V).
        if (beat.BrushType == BrushType.BrushDown || beat.PickStroke == PickStroke.Down)
            result |= Technique.StrumDown;
        else if (beat.BrushType == BrushType.BrushUp || beat.PickStroke == PickStroke.Up)
            result |= Technique.StrumUp;
        return result;
    }

    private static bool IsSlideDestination(Note note) =>
        note.SlideOrigin is { } origin
        && origin.SlideOutType is SlideOutType.Legato or SlideOutType.Shift;

    /// <summary>Records the tempo changes, in absolute playback ticks (repeats unfolded).</summary>
    private sealed class TempoRecorder : IMidiFileHandler
    {
        public List<(double Tick, double Bpm)> Changes { get; } = [];
        public void AddTempo(double tick, double tempo) => Changes.Add((tick, tempo));
        public void AddTimeSignature(double tick, double numerator, double denominator) { }
        public void AddRest(double track, double tick, double channel) { }
        public void AddNote(double track, double start, double length, double key, double velocity, double channel) { }
        public void AddControlChange(double track, double tick, double channel, ControllerType controller, double value) { }
        public void AddProgramChange(double track, double tick, double channel, double program) { }
        public void AddNoteBend(double track, double tick, double channel, double key, double value) { }
        public void AddBend(double track, double tick, double channel, double value) { }
        public void FinishTrack(double track, double tick) { }
        public void AddTickShift(double tickShift) { }
        public void AddMetronome(double numerator, double durationInTicks, double tick) { }
    }

    /// <summary>Ticks to seconds through the tempo changes.</summary>
    private sealed class TempoMap
    {
        private readonly List<(double Tick, double Bpm, double Seconds)> segments = [];

        public TempoMap(IEnumerable<(double Tick, double Bpm)> changes, double initialBpm)
        {
            double tick = 0, bpm = initialBpm > 0 ? initialBpm : 120, seconds = 0;
            segments.Add((0, bpm, 0));
            foreach (var (changeTick, changeBpm) in changes.OrderBy(c => c.Tick))
            {
                seconds += (changeTick - tick) / TicksPerQuarter * 60.0 / bpm;
                tick = changeTick;
                bpm = changeBpm;
                if (segments[^1].Tick == tick)
                    segments[^1] = (tick, bpm, seconds);
                else
                    segments.Add((tick, bpm, seconds));
            }
        }

        public double Seconds(double tick)
        {
            var segment = segments.Last(s => s.Tick <= tick);
            return segment.Seconds + (tick - segment.Tick) / TicksPerQuarter * 60.0 / segment.Bpm;
        }
    }
}
