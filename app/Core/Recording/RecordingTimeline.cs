namespace GuitarTeacher.Core.Recording;

/// <summary>
/// Places the notes heard in a recording on the beats of the metronome it was played to (lot 11).
/// The engine gives one pair: recorded sample <c>anchorSample</c> was at song position
/// <c>anchorPosition</c>, the transport running at <c>tempoRatio</c>. The player plays in time with
/// what they hear, so the calibrated latency is taken off, as for live notes. Bar 1 starts at song
/// position 0; notes of the count-in (before it) are dropped.
/// </summary>
public static class RecordingTimeline
{
    public sealed record Note(double TimeSeconds, double DurationSeconds, int Midi);

    /// <param name="notes">Times in seconds from the start of the recording.</param>
    /// <param name="sampleRate">Rate of the recording (the device's).</param>
    /// <param name="latencySeconds">Calibrated round-trip latency (as sent to the engine).</param>
    /// <param name="tempo">Quarter notes per minute of the grid at 100 %.</param>
    public static List<HeardNote> ToBeats(IEnumerable<Note> notes, double sampleRate, long anchorSample, double anchorPosition,
                                          double tempoRatio, double latencySeconds, double tempo)
    {
        double beatsPerSecond = tempo / 60.0;
        double anchorTime = anchorSample / sampleRate;
        var heard = new List<HeardNote>();
        foreach (var n in notes)
        {
            double position = anchorPosition + (n.TimeSeconds - anchorTime - latencySeconds) * tempoRatio;
            double beat = position * beatsPerSecond;
            if (beat < -0.25)
                continue; // the count-in bar: warming up, not the music
            heard.Add(new HeardNote(Math.Max(0.0, beat), n.DurationSeconds * tempoRatio * beatsPerSecond, n.Midi));
        }
        return heard;
    }
}
