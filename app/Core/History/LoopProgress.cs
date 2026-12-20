using GuitarTeacher.Core.Evaluation;

namespace GuitarTeacher.Core.History;

/// <summary>Lot 27: the complete laps of a loop played on one day.</summary>
/// <param name="Average">Mean score of the day's complete laps.</param>
/// <param name="Last">Score of the day's last complete lap.</param>
/// <param name="TempoPercent">Highest tempo of the day's complete laps.</param>
public sealed record LoopDay(DateTime Day, double Average, double Last, int Laps, int TempoPercent);

/// <summary>Lot 27: one loop of a song (same bars and beats) and its days, oldest first.</summary>
public sealed record LoopTrend(int FromBar, int ToBar, int? FromBeat, int? ToBeat, IReadOnlyList<LoopDay> Days)
{
    /// <summary>Mean of the last day minus mean of the first (0 with one day).</summary>
    public double Change => Days.Count < 2 ? 0 : Days[^1].Average - Days[0].Average;
}

public static class LoopProgress
{
    /// <summary>
    /// The loops of a song's sessions, the most recently played first, each with its days: how a
    /// passage got better from one day to the next (mesures 1 à 4: 50 % lundi, 75 % mercredi).
    /// Only complete laps count.
    /// </summary>
    public static IReadOnlyList<LoopTrend> Trends(IEnumerable<SessionRecord> sessions, int maxLoops = 3, int maxDays = 6) =>
        sessions
            .SelectMany(s => s.Laps.Where(l => l.Complete).Select(l => (s.StartedAt, Lap: l)))
            .GroupBy(x => x.Lap.LoopKey)
            .OrderByDescending(g => g.Max(x => x.StartedAt))
            .Take(maxLoops)
            .Select(g =>
            {
                var first = g.First().Lap;
                var days = g.GroupBy(x => x.StartedAt.Date)
                    .OrderBy(d => d.Key)
                    .Select(d => new LoopDay(d.Key, Math.Round(d.Average(x => x.Lap.Score), 1),
                                             d.OrderBy(x => x.StartedAt).ThenBy(x => x.Lap.Number).Last().Lap.Score,
                                             d.Count(), d.Max(x => x.Lap.TempoPercent)))
                    .TakeLast(maxDays)
                    .ToList();
                return new LoopTrend(first.FromBar, first.ToBar, first.FromBeat, first.ToBeat, days);
            })
            .ToList();
}
