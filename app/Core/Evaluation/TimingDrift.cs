namespace GuitarTeacher.Core.Evaluation;

/// <summary>
/// Lot 29: tells a constant delay from a player who is not regular. Fed with the offsets of the notes
/// recognized while playing (right, early or late): when the median of the last ones is clearly late and
/// nearly all of them are, the delay comes from the latency not taken off rather than from each note.
/// </summary>
public sealed class TimingDrift
{
    public const int Window = 24, MinNotes = 16;

    /// <summary>Median delay from which it is worth saying (ms): the latency of a driver badly set, not a feel.</summary>
    public const double MinDelayMs = 40;

    /// <summary>Share of the notes that must be late.</summary>
    public const double MinLateShare = 0.85;

    private readonly Queue<double> offsets = new();

    /// <summary>Adds a verdict. Missed, extra and wrong notes say nothing about the delay.</summary>
    public void Add(FaultKind kind, double offsetMs)
    {
        if (kind is not (FaultKind.Correct or FaultKind.Early or FaultKind.Late))
            return;
        offsets.Enqueue(offsetMs);
        if (offsets.Count > Window)
            offsets.Dequeue();
    }

    public void Clear() => offsets.Clear();

    /// <summary>The constant delay (ms), or null when there is none, or too few notes to tell.</summary>
    public double? ConstantDelayMs
    {
        get
        {
            if (offsets.Count < MinNotes || offsets.Count(o => o > 0) < MinLateShare * offsets.Count)
                return null;
            var sorted = offsets.Order().ToList();
            double median = (sorted[(sorted.Count - 1) / 2] + sorted[sorted.Count / 2]) / 2;
            return median >= MinDelayMs ? median : null;
        }
    }
}
