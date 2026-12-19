using GuitarTeacher.Core.History;
using GuitarTeacher.Core.Songs;

namespace GuitarTeacher.Core.Evaluation;

/// <summary>End-of-session report (lot 9): the counts, the bars with the most faults, the comparison with before.</summary>
public sealed record SessionReport(
    string SongTitle,
    SessionRecord Session,
    IReadOnlyList<BarFaults> WorstBars,
    double? PreviousBest,
    int PreviousSessions);

public static class SessionReports
{
    /// <summary>Builds the session record (counts and faults with their bars) from the results of a run.</summary>
    public static SessionRecord Record(SessionResults results, Song song, DateTime startedAt, double durationSeconds,
                                       int tempoPercent, string tolerance, bool waitMode, (int From, int To)? loop)
    {
        var byId = song.Events.ToDictionary(e => e.Id);
        var faults = results.ByExpected.Values.Where(r => r.IsFault)
            .Select(r => new FaultRecord(r.ExpectedId, byId.TryGetValue(r.ExpectedId, out var e) ? e.BarIndex : -1,
                                         r.Kind, r.OffsetMs, r.PlayedMidi, r.Position))
            .Concat(results.Extras.Select(r => new FaultRecord(-1, BarAt(song, r.Position), r.Kind, r.OffsetMs, r.PlayedMidi, r.Position)))
            .OrderBy(f => f.Position)
            .ToList();
        // Where the session stopped: the bar of the last note judged.
        int? lastBar = results.ByExpected.Values
            .Where(r => byId.ContainsKey(r.ExpectedId))
            .OrderBy(r => byId[r.ExpectedId].TimeSeconds)
            .Select(r => (int?)byId[r.ExpectedId].BarIndex + 1)
            .LastOrDefault();

        return new SessionRecord
        {
            StartedAt = startedAt,
            DurationSeconds = durationSeconds,
            TempoPercent = tempoPercent,
            Tolerance = tolerance,
            WaitMode = waitMode,
            LoopFromBar = loop?.From,
            LoopToBar = loop?.To,
            Score = Math.Round(results.ScorePercent, 1),
            Correct = results.Count(FaultKind.Correct),
            Wrong = results.WrongAttempts,
            Timing = results.Count(FaultKind.Early) + results.Count(FaultKind.Late),
            Missed = results.Count(FaultKind.Missed),
            Extra = results.Extras.Count,
            Incomplete = results.Count(FaultKind.IncompleteChord),
            LastBar = lastBar,
            Faults = faults,
        };
    }

    /// <summary>Bars of this session with the most faults (numbers as printed), worst first.</summary>
    public static IReadOnlyList<BarFaults> WorstBars(SessionRecord session, int count) =>
        session.Faults.Where(f => f.BarIndex >= 0)
            .GroupBy(f => f.BarIndex)
            .Select(g => new BarFaults(g.Key + 1, g.Count(),
                g.Count(f => f.Kind == FaultKind.WrongNote), g.Count(f => f.Kind is FaultKind.Early or FaultKind.Late),
                g.Count(f => f.Kind == FaultKind.Missed), g.Count(f => f.Kind == FaultKind.Extra),
                g.Count(f => f.Kind == FaultKind.IncompleteChord)))
            .OrderByDescending(b => b.Total).ThenBy(b => b.Bar)
            .Take(count)
            .ToList();

    private static int BarAt(Song song, double position) =>
        song.Bars.FirstOrDefault(b => position >= b.StartSeconds && position < b.EndSeconds)?.BarIndex ?? -1;
}
