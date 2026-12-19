namespace GuitarTeacher.Core.Audio;

/// <summary>
/// Result of a calibration or verification run (times in seconds). <see cref="MeanDelay"/> is the
/// signed mean (the offset left after compensation); <see cref="MeanAbsoluteDeviation"/> is the
/// player's regularity around the median when calibrating, around the clicks when verifying.
/// </summary>
public sealed record CalibrationResult(
    int Clicks,
    IReadOnlyList<double?> Delays,
    double? Median,
    double? MeanAbsoluteDeviation,
    double? MeanDelay = null)
{
    public int Matched => Delays.Count(d => d is not null);
}

/// <summary>
/// Latency calibration: the player plays along with clicks; each click is paired with the attack
/// heard just after it. The median delay is the round trip (output, input, detection), robust to
/// a missed or doubled stroke.
/// </summary>
public static class LatencyCalibration
{
    /// <summary>An attack counts for a click from 150 ms before it to 400 ms after it.</summary>
    public const double WindowBefore = 0.15, WindowAfter = 0.40;

    /// <summary>
    /// Pairs each click with the first attack in its window, after subtracting <paramref name="compensation"/>
    /// (0 to calibrate; the stored latency to verify).
    /// </summary>
    public static CalibrationResult Analyse(IReadOnlyList<double> clicks, IReadOnlyList<double> onsets, double compensation = 0)
    {
        var delays = new List<double?>();
        int next = 0;
        foreach (double click in clicks)
        {
            while (next < onsets.Count && onsets[next] - compensation < click - WindowBefore)
                next++;
            if (next < onsets.Count && onsets[next] - compensation <= click + WindowAfter)
                delays.Add(onsets[next++] - compensation - click);
            else
                delays.Add(null);
        }

        var found = delays.Where(d => d is not null).Select(d => d!.Value).OrderBy(d => d).ToList();
        if (found.Count == 0)
            return new CalibrationResult(clicks.Count, delays, null, null);
        double median = found.Count % 2 == 1 ? found[found.Count / 2] : (found[found.Count / 2 - 1] + found[found.Count / 2]) / 2;
        double mad = found.Average(d => Math.Abs(compensation == 0 ? d - median : d));
        return new CalibrationResult(clicks.Count, delays, median, mad, found.Average());
    }
}
