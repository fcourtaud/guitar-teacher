namespace GuitarTeacher.Core.Strumming;

/// <summary>Lot 28: the colour of a stroke on the rhythm screen.</summary>
public enum StrokeColor
{
    /// <summary>Not played yet in this round.</summary>
    None,
    /// <summary>Within the timing tolerance of the chosen profile (the engine's « correct »).</summary>
    Green,
    /// <summary>
    /// A little early or late: beyond the tolerance, up to twice it (80 to 160 ms in the normal
    /// profile). Still the same stroke to the ear of a listener, but heard as dragging or rushing;
    /// beyond, it starts to fall on the next sixteenth at usual tempos.
    /// </summary>
    Orange,
    /// <summary>Far off, missed, or an extra stroke.</summary>
    Red,
}

/// <summary>What the engine said about a stroke (or an extra one).</summary>
public enum StrokeVerdict
{
    OnTime,
    OffTime,
    Missed,
}

/// <summary>A finished round of the pattern: strokes on time out of all, off a little, extra strokes.</summary>
public sealed record RhythmRound(int OnTime, int Total, int Orange, int Extras)
{
    public bool AllGreen => OnTime == Total && Extras == 0;
}

/// <summary>
/// Lot 28: the rounds of a strum pattern played again and again. Each verdict colours its stroke in
/// its round; the first verdict of a later round ends the one in progress. A verdict that comes for a
/// round already ended (a missed last stroke is known only after the next round has begun) changes
/// nothing: that stroke was already counted as not on time.
/// </summary>
public sealed class RhythmRounds(int strokeCount, double toleranceMs)
{
    /// <summary>Rounds in a row all green that prove the rhythm learnt.</summary>
    public const int RoundsToMaster = 3;

    private readonly StrokeColor[] colors = new StrokeColor[strokeCount];
    private readonly List<RhythmRound> done = [];
    private int round = -1, extras;

    public IReadOnlyList<StrokeColor> Colors => colors;

    public IReadOnlyList<RhythmRound> Done => done;

    /// <summary>The latest rounds all green, back to back.</summary>
    public int GreenStreak => done.AsEnumerable().Reverse().TakeWhile(r => r.AllGreen).Count();

    public bool Mastered => GreenStreak >= RoundsToMaster;

    /// <summary>Raised when a round ends, with its summary.</summary>
    public event Action<RhythmRound>? RoundFinished;

    public static StrokeColor ColorOf(StrokeVerdict verdict, double offsetMs, double toleranceMs) => verdict switch
    {
        StrokeVerdict.Missed => StrokeColor.Red,
        _ when Math.Abs(offsetMs) <= toleranceMs => StrokeColor.Green,
        _ when Math.Abs(offsetMs) <= 2 * toleranceMs => StrokeColor.Orange,
        _ => StrokeColor.Red,
    };

    /// <summary>The round in progress (-1 before the first verdict).</summary>
    public int Round => round;

    /// <summary>
    /// A verdict on stroke <paramref name="index"/> of round <paramref name="roundNumber"/> (offset in
    /// real milliseconds, + late). None when it comes too late for its round.
    /// </summary>
    public StrokeColor Record(int roundNumber, int index, StrokeVerdict verdict, double offsetMs)
    {
        if (index < 0 || index >= colors.Length || roundNumber < round)
            return StrokeColor.None;
        if (roundNumber > round)
        {
            FinishRound();
            round = roundNumber;
        }
        var color = ColorOf(verdict, offsetMs, toleranceMs);
        colors[index] = color;
        return color;
    }

    /// <summary>A stroke where the pattern has none.</summary>
    public void RecordExtra() => extras++;

    /// <summary>Ends the round in progress, if anything was played in it (the next round began, or stop).</summary>
    public void FinishRound()
    {
        if (colors.All(c => c == StrokeColor.None) && extras == 0)
            return;
        var finished = new RhythmRound(colors.Count(c => c == StrokeColor.Green), colors.Length, colors.Count(c => c == StrokeColor.Orange), extras);
        done.Add(finished);
        Array.Clear(colors);
        extras = 0;
        RoundFinished?.Invoke(finished);
    }

    /// <summary>Forgets everything (new pattern, new tempo).</summary>
    public void Reset()
    {
        Array.Clear(colors);
        done.Clear();
        round = -1;
        extras = 0;
    }
}
