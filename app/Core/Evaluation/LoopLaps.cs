namespace GuitarTeacher.Core.Evaluation;

/// <summary>
/// Lot 27: one pass through the practice loop, from its start to its end. Complete when it ran from
/// the loop's start to the jump back without being interrupted (a seek, « Revenir au début », a change
/// of loop or tempo, a long pause); an incomplete lap is kept but left out of the curve.
/// </summary>
public sealed record LapRecord
{
    public int Number { get; init; }
    public bool Complete { get; init; }
    /// <summary>Share of the loop's notes played right, as the session's score (first try in wait mode).</summary>
    public double Score { get; init; }
    public int Correct { get; init; }
    public int Judged { get; init; }
    public int Wrong { get; init; }
    public int Timing { get; init; }
    public int Missed { get; init; }
    public int Extra { get; init; }
    public int Incomplete { get; init; }
    public int TempoPercent { get; init; } = 100;
    public bool WaitMode { get; init; }
    /// <summary>The loop, in song seconds.</summary>
    public double LoopStart { get; init; }
    public double LoopEnd { get; init; }
    /// <summary>The loop as printed: bars from 1; beats (from 1) only for a loop between two notes.</summary>
    public int FromBar { get; init; }
    public int ToBar { get; init; }
    public int? FromBeat { get; init; }
    public int? ToBeat { get; init; }

    /// <summary>Faults of any kind in the lap (every wrong attempt counted).</summary>
    public int Faults => Wrong + Timing + Missed + Extra + Incomplete;

    /// <summary>A complete lap without a single fault: the only kind that lets the tempo go up.</summary>
    public bool IsPerfect => Complete && Judged > 0 && Correct == Judged && Wrong == 0 && Extra == 0;

    /// <summary>Same loop as another lap (bars and beats): the laps of different days are compared on it.</summary>
    public string LoopKey => FromBeat is null ? $"{FromBar}-{ToBar}" : $"{FromBar}.{FromBeat}-{ToBar}.{ToBeat}";
}

/// <summary>The practice loop as the lap tracker needs it.</summary>
/// <param name="Start">Loop start, song seconds.</param>
/// <param name="End">Loop end, song seconds.</param>
/// <param name="EventTimes">The expected events inside the loop: id → song time.</param>
public sealed record LoopSpan(double Start, double End, IReadOnlyDictionary<int, double> EventTimes,
                              int FromBar, int ToBar, int? FromBeat = null, int? ToBeat = null)
{
    public double Length => End - Start;
    public double Middle => Start + Length / 2;
}

/// <summary>
/// Lot 27: cuts the playing of a loop into laps and scores each one like the session.
/// <para>
/// A lap starts when the song plays from the loop's start (after a count-in, a jump back of the loop, a
/// rewind), and ends at the next jump back. Verdicts arrive a little after their notes: the last note's
/// can come after the jump back. So a lap that just ended stays open until all its notes are judged
/// or the new lap reaches the loop's middle; meanwhile a verdict for a note of the loop's second half,
/// not judged yet in the ending lap, goes to it, the others to the new lap.
/// </para>
/// <para>
/// A pause the player resumes (Space) keeps the lap, unless it lasted more than <see cref="LongPauseSeconds"/>:
/// the notes are judged once either way, but a lap is meant as one pass played in a row, and a long
/// break is no longer that. Any seek, a change of loop, or a tempo changed in the middle of a lap
/// makes it incomplete.
/// </para>
/// </summary>
public sealed class LoopLapTracker
{
    /// <summary>A pause longer than this (seconds) makes the lap incomplete.</summary>
    public const double LongPauseSeconds = 10;

    private sealed class Lap(int number, int tempo, bool waitMode)
    {
        public readonly int Number = number;
        public int Tempo = tempo;
        public readonly bool WaitMode = waitMode;
        public readonly SessionResults Results = new();
        public readonly HashSet<int> Judged = [];
        public bool Interrupted;
        public bool Settled;
    }

    private readonly List<LapRecord> laps = [];
    private LoopSpan? span;
    private Lap? current, closing;
    private double? previousPosition;
    private double? pausedAt;
    private int nextNumber = 1;
    private int tempo = 100;
    private bool waitMode;

    /// <summary>Laps ended in this session, in order (complete or not).</summary>
    public IReadOnlyList<LapRecord> Laps => laps;

    /// <summary>The lap being played, as it stands (null between laps or without a loop).</summary>
    public LapRecord? Current => current is null || span is null ? null : Record(current, span, complete: !current.Interrupted);

    /// <summary>The last complete lap, for « (tour 6 : 70 %) ».</summary>
    public LapRecord? LastComplete => laps.LastOrDefault(l => l.Complete);

    public LoopSpan? Span => span;

    /// <summary>A lap starts (the song plays from the loop's start).</summary>
    public event Action<int>? LapStarted;

    /// <summary>All the notes of a lap are judged: its result is known (it may not have ended yet).</summary>
    public event Action<LapRecord>? LapSettled;

    /// <summary>A lap ended and was added to <see cref="Laps"/>.</summary>
    public event Action<LapRecord>? LapClosed;

    /// <summary>A new session: no lap so far.</summary>
    public void Reset()
    {
        laps.Clear();
        current = closing = null;
        previousPosition = null;
        pausedAt = null;
        nextNumber = 1;
    }

    /// <summary>The loop changed (null: no loop). The lap under way, if any, ends incomplete.</summary>
    public void SetLoop(LoopSpan? newSpan)
    {
        if (span is not null && newSpan is not null && span.Start == newSpan.Start && span.End == newSpan.End)
        {
            span = newSpan;
            return;
        }
        Interrupt();
        span = newSpan;
    }

    public void SetWaitMode(bool on)
    {
        if (on != waitMode && current is { Judged.Count: > 0, Settled: false })
            current.Interrupted = true;
        waitMode = on;
    }

    /// <summary>The tempo changed: a lap that already has judged notes becomes incomplete (unless all are); one just started takes it.</summary>
    public void SetTempo(int percent)
    {
        if (current is not null && percent != current.Tempo)
        {
            if (current.Settled)
            {
                // All its notes are judged: the change belongs to the next lap.
            }
            else if (current.Judged.Count > 0)
                current.Interrupted = true;
            else
                current.Tempo = percent;
        }
        tempo = percent;
    }

    /// <summary>A seek (rewind, click on the tablature): the laps under way end, incomplete for the one being played.</summary>
    public void Interrupt()
    {
        if (closing is not null)
            Close(ref closing);
        if (current is not null)
        {
            current.Interrupted = true;
            Close(ref current);
        }
        previousPosition = null;
        pausedAt = null;
    }

    /// <summary>How far a seek may land from where the song stood and keep the lap (a resume after Space seeks there).</summary>
    public const double SeekTolerance = 0.3;

    /// <summary>The engine applied a seek: the lap goes on if it lands where the song stood (a resume), else it is cut.</summary>
    public void OnSeek(double position)
    {
        if (previousPosition is { } before && Math.Abs(position - before) <= SeekTolerance)
            return;
        Interrupt();
    }

    /// <summary>The session ends: the lap being played ends incomplete.</summary>
    public void Finish() => Interrupt();

    /// <summary>A Position event of the engine (song seconds), <paramref name="now"/> in seconds of any steady clock.</summary>
    public void OnPosition(double position, bool playing, double now)
    {
        if (span is not { Length: > 0 } loop)
            return;
        if (!playing)
        {
            pausedAt ??= now;
            return;
        }
        if (pausedAt is { } since)
        {
            if (now - since > LongPauseSeconds && current is not null)
                current.Interrupted = true;
            pausedAt = null;
        }

        double window = Math.Min(0.5, loop.Length / 4);
        bool wrapped = previousPosition is { } before && position < before - loop.Length / 2;
        if (wrapped)
        {
            if (closing is not null)
                Close(ref closing); // a lap shorter than half a loop: its notes are all past
            if (current is not null)
            {
                closing = current;
                current = null;
                if (closing.Settled)
                    Close(ref closing);
            }
        }
        if (current is null && position >= loop.Start - 1e-6 && position < loop.Start + window
            && (wrapped || previousPosition is null || previousPosition < loop.Start + window))
        {
            current = new Lap(nextNumber++, tempo, waitMode);
            LapStarted?.Invoke(current.Number);
        }
        if (closing is not null && position >= loop.Middle)
            Close(ref closing);
        previousPosition = position;
    }

    /// <summary>A verdict of the engine, as recorded in the session's results.</summary>
    public void OnVerdict(NoteResult result, bool judgedInWaitMode)
    {
        if (span is not { } loop)
            return;
        Lap? target;
        if (result.ExpectedId >= 0)
        {
            if (!loop.EventTimes.TryGetValue(result.ExpectedId, out double time))
                return;
            target = closing is not null && !closing.Judged.Contains(result.ExpectedId) && time >= loop.Middle ? closing : current;
        }
        else
        {
            if (result.Position < loop.Start || result.Position >= loop.End)
                return;
            target = closing is not null && result.Position >= loop.Middle ? closing : current;
        }
        if (target is null)
            return;
        target.Results.Record(result, judgedInWaitMode);
        if (result.ExpectedId >= 0)
            target.Judged.Add(result.ExpectedId);
        if (!target.Settled && target.Judged.Count >= loop.EventTimes.Count)
        {
            target.Settled = true;
            if (!target.Interrupted)
                LapSettled?.Invoke(Record(target, loop, complete: true));
            if (ReferenceEquals(target, closing))
                Close(ref closing);
        }
    }

    private void Close(ref Lap? lap)
    {
        if (lap is null || span is null)
            return;
        var record = Record(lap, span, complete: !lap.Interrupted);
        bool empty = lap.Results.Judged == 0 && lap.Results.Extras.Count == 0;
        if (empty && lap.Number == nextNumber - 1)
            nextNumber--; // nothing played in it (stopped at once, a seek): not a lap, its number is reused
        lap = null;
        if (empty)
            return;
        laps.Add(record);
        LapClosed?.Invoke(record);
    }

    private static LapRecord Record(Lap lap, LoopSpan loop, bool complete)
    {
        var r = lap.Results;
        return new LapRecord
        {
            Number = lap.Number,
            Complete = complete,
            Score = Math.Round(r.ScorePercent, 1),
            Correct = r.Count(FaultKind.Correct),
            Judged = r.Judged,
            Wrong = r.WrongAttempts,
            Timing = r.Count(FaultKind.Early) + r.Count(FaultKind.Late),
            Missed = r.Count(FaultKind.Missed),
            Extra = r.Extras.Count,
            Incomplete = r.Count(FaultKind.IncompleteChord),
            TempoPercent = lap.Tempo,
            WaitMode = lap.WaitMode,
            LoopStart = loop.Start,
            LoopEnd = loop.End,
            FromBar = loop.FromBar,
            ToBar = loop.ToBar,
            FromBeat = loop.FromBeat,
            ToBeat = loop.ToBeat,
        };
    }
}
