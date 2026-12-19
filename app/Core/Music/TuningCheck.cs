namespace GuitarTeacher.Core.Music;

/// <summary>
/// Checks the guitar against a song's tuning: the open strings are played one by one from the
/// lowest, each must sound its note within <see cref="ToleranceCents"/>. Fed with the pitch readings
/// of the detector (about one every 36 ms).
/// </summary>
public sealed class TuningCheck(IReadOnlyList<int> lowToHigh, double toleranceCents = TuningCheck.DefaultToleranceCents)
{
    public const double DefaultToleranceCents = 15;

    /// <summary>Readings of one string before judging it; the first ones (the attack) are left out.</summary>
    public const int ReadingsNeeded = 10;
    private const int AttackReadings = 3;

    /// <summary>A reading this far from the string's note (semitones) is another string: a string tuned
    /// for the wrong tuning is up to 3 semitones away (E2 for a drop C# low string).</summary>
    private const double SameStringSemitones = 3.5;

    private readonly List<double> run = [];

    public IReadOnlyList<int> LowToHigh { get; } = lowToHigh;
    public double ToleranceCents { get; } = toleranceCents;

    /// <summary>Index (from the lowest string) of the string to play; equals the count when all are in tune.</summary>
    public int Current { get; private set; }

    public bool Done => Current >= LowToHigh.Count;

    /// <summary>The string found out of tune (the check stops there), and by how much (cents, + is sharp).</summary>
    public int? Faulty { get; private set; }
    public double FaultyCents { get; private set; }

    /// <summary>Takes a pitch reading; true when the check moved on (a string judged).</summary>
    public bool OnPitch(int midi, double cents)
    {
        if (Done || Faulty is not null)
            return false;
        int target = LowToHigh[Current];
        double pitch = midi + cents / 100.0;
        // The detector may read the octave of a low string.
        if (Math.Abs(pitch - 12 - target) < Math.Abs(pitch - target))
            pitch -= 12;
        if (Math.Abs(pitch - target) > SameStringSemitones)
        {
            run.Clear(); // silence, another string still ringing, a harmonic
            return false;
        }
        run.Add(pitch);
        if (run.Count < ReadingsNeeded)
            return false;

        var settled = run.Skip(AttackReadings).Order().ToList();
        double offset = (settled[settled.Count / 2] - target) * 100.0;
        run.Clear();
        if (Math.Abs(offset) > ToleranceCents)
        {
            Faulty = Current;
            FaultyCents = offset;
        }
        else
            Current++;
        return true;
    }

    /// <summary>Starts again from the lowest string (after tuning).</summary>
    public void Restart()
    {
        run.Clear();
        Current = 0;
        Faulty = null;
        FaultyCents = 0;
    }
}
