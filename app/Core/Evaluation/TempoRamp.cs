namespace GuitarTeacher.Core.Evaluation;

/// <summary>Lot 27: the settings of the automatic tempo rise in a loop.</summary>
public sealed record TempoRampSettings
{
    /// <summary>Off by default: the player chooses to let the app speed up.</summary>
    public bool Enabled { get; init; }
    /// <summary>Announce the faster lap with a voice in the headphones (a chime when Windows has no voice for the language).</summary>
    public bool Voice { get; init; } = true;
    /// <summary>Faultless laps in a row before the tempo goes up.</summary>
    public int PerfectLaps { get; init; } = 2;
    /// <summary>Smallest and largest rise, in points of tempo percent.</summary>
    public int MinStep { get; init; } = 2;
    public int MaxStep { get; init; } = 5;
    /// <summary>Never above this tempo (percent of the song's): by default the song's own.</summary>
    public int MaxTempoPercent { get; init; } = 100;
    /// <summary>Laps in a row below <see cref="FailedBelow"/> that bring back the tempo before the last rise.</summary>
    public int FailedLaps { get; init; } = 3;
    public double FailedBelow { get; init; } = 60;
}

/// <summary>What the ramp decided after a lap: go faster (To &gt; From) or back to the tempo before (To &lt; From).</summary>
public sealed record TempoChange(int From, int To)
{
    public bool Faster => To > From;
}

/// <summary>
/// Lot 27: speeds the loop up as it is mastered. Decisions of the user (20/12/2026):
/// <list type="bullet">
/// <item>never a rise while there are faults: only after <see cref="TempoRampSettings.PerfectLaps"/>
/// complete laps in a row without a single fault;</item>
/// <item>a rise in proportion to the success: the share of faultless laps among the last
/// <see cref="Window"/> complete laps played at this tempo, times the largest step. Two perfect laps from
/// the first ones: the largest step (5 %); two perfect after one with faults: 5 × 2/3 → 3 %; after two
/// with faults: 5 × 2/4 → 3 %. Never less than the smallest step, never above the ceiling.</item>
/// </list>
/// Each rise is remembered: <see cref="Back"/> returns to the tempo before it, and so do
/// <see cref="TempoRampSettings.FailedLaps"/> laps in a row below <see cref="TempoRampSettings.FailedBelow"/> %
/// (it never goes below the tempo the player chose).
/// </summary>
public sealed class TempoRamp(TempoRampSettings settings)
{
    /// <summary>Laps at the current tempo the step is measured on.</summary>
    public const int Window = 4;

    private readonly Stack<int> before = new();
    private readonly List<LapRecord> window = [];
    private int perfectRun, failedRun;

    public TempoRampSettings Settings { get; set; } = settings;

    /// <summary>The tempo before the last rise, if the ramp raised it.</summary>
    public int? Previous => before.Count > 0 ? before.Peek() : null;

    /// <summary>A new loop, a tempo set by hand, a new session: the counts start again (the rises are forgotten).</summary>
    public void Reset()
    {
        before.Clear();
        Restart();
    }

    private void Restart()
    {
        window.Clear();
        perfectRun = failedRun = 0;
    }

    /// <summary>A lap whose result is known. Returns the change to make, if any.</summary>
    public TempoChange? OnLap(LapRecord lap, int tempoPercent)
    {
        if (!Settings.Enabled || !lap.Complete)
            return null;
        window.Add(lap);
        if (window.Count > Window)
            window.RemoveAt(0);
        perfectRun = lap.IsPerfect ? perfectRun + 1 : 0;
        failedRun = lap.Score < Settings.FailedBelow ? failedRun + 1 : 0;

        if (failedRun >= Math.Max(1, Settings.FailedLaps) && before.Count > 0)
        {
            int back = before.Pop();
            Restart();
            return back < tempoPercent ? new TempoChange(tempoPercent, back) : null;
        }
        if (perfectRun >= Math.Max(1, Settings.PerfectLaps) && tempoPercent < Settings.MaxTempoPercent)
        {
            int step = Step(window.Count(l => l.IsPerfect), window.Count);
            int to = Math.Min(Settings.MaxTempoPercent, tempoPercent + step);
            before.Push(tempoPercent);
            Restart();
            return new TempoChange(tempoPercent, to);
        }
        return null;
    }

    /// <summary>The rise for <paramref name="perfect"/> faultless laps among <paramref name="laps"/>.</summary>
    public int Step(int perfect, int laps)
    {
        double share = laps == 0 ? 0 : (double)perfect / laps;
        int step = (int)Math.Round(Settings.MaxStep * share, MidpointRounding.AwayFromZero);
        return Math.Clamp(step, Math.Min(Settings.MinStep, Settings.MaxStep), Settings.MaxStep);
    }

    /// <summary>« Revenir au tempo précédent »: the tempo before the last rise (null: none).</summary>
    public int? Back()
    {
        if (before.Count == 0)
            return null;
        Restart();
        return before.Pop();
    }

    /// <summary>The steps a rise from <paramref name="tempoPercent"/> can take: the tempos to announce.</summary>
    public IReadOnlyList<int> PossibleRises(int tempoPercent) =>
        Enumerable.Range(Math.Min(Settings.MinStep, Settings.MaxStep), Math.Max(1, Settings.MaxStep - Math.Min(Settings.MinStep, Settings.MaxStep) + 1))
            .Select(step => Math.Min(Settings.MaxTempoPercent, tempoPercent + step))
            .Where(t => t > tempoPercent)
            .Distinct()
            .ToList();
}
