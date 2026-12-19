using System.Globalization;
using GuitarTeacher.Core.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.Core.History;

/// <summary>A session with the song it belongs to.</summary>
public sealed record PlayedSession(long SongId, string SongTitle, string SongPath, SessionRecord Session);

/// <summary>What a period of practice adds up to (only what the sessions recorded).</summary>
public sealed record PeriodStats(TimeSpan PlayTime, int DaysPlayed, int LongestStreak, double? AverageScore, int SongsPlayed,
                                 int Sessions);

/// <summary>
/// Lot 19: the figures of the progress screens (library, history), computed from the recorded
/// sessions only. Nothing is estimated: what the history does not hold is not shown.
/// </summary>
public static class Progress
{
    private static CultureInfo French => CultureInfo.CurrentCulture;

    /// <summary>A session at or above this score is ready for a faster tempo.</summary>
    public const double ReadyScore = 90;

    /// <summary>Every session of every song, newest first.</summary>
    public static IReadOnlyList<PlayedSession> AllSessions(IHistory history) =>
        history.Songs()
            .SelectMany(song => history.Sessions(song.Id).Select(s => new PlayedSession(song.Id, song.Title, song.Path, s)))
            .OrderByDescending(p => p.Session.StartedAt)
            .ToList();

    /// <summary>The sessions started in [<paramref name="from"/>, <paramref name="to"/>).</summary>
    public static PeriodStats Stats(IEnumerable<PlayedSession> sessions, DateTime from, DateTime to)
    {
        var inPeriod = sessions.Where(p => p.Session.StartedAt >= from && p.Session.StartedAt < to).ToList();
        var days = inPeriod.Select(p => p.Session.StartedAt.Date).Distinct().ToList();
        return new PeriodStats(
            TimeSpan.FromSeconds(inPeriod.Sum(p => p.Session.DurationSeconds)),
            days.Count,
            LongestStreak(days),
            inPeriod.Count == 0 ? null : inPeriod.Average(p => p.Session.Score),
            inPeriod.Select(p => p.SongId).Distinct().Count(),
            inPeriod.Count);
    }

    /// <summary>The most days played in a row.</summary>
    public static int LongestStreak(IEnumerable<DateTime> days)
    {
        var sorted = days.Select(d => d.Date).Distinct().Order().ToList();
        int best = 0, run = 0;
        for (int i = 0; i < sorted.Count; i++)
        {
            run = i > 0 && sorted[i] - sorted[i - 1] == TimeSpan.FromDays(1) ? run + 1 : 1;
            best = Math.Max(best, run);
        }
        return best;
    }

    /// <summary>Minutes played on each day.</summary>
    public static IReadOnlyDictionary<DateTime, double> MinutesByDay(IEnumerable<PlayedSession> sessions) =>
        sessions.GroupBy(p => p.Session.StartedAt.Date)
                .ToDictionary(g => g.Key, g => g.Sum(p => p.Session.DurationSeconds) / 60.0);

    /// <summary>« 6 h 40 », « 25 min », « 0 min ».</summary>
    public static string Duration(TimeSpan time)
    {
        int minutes = (int)Math.Round(time.TotalMinutes);
        return minutes < 60 ? Lang.F(CoreText.Progress_DureeMin, minutes) : Lang.F(CoreText.Progress_DureeHeures, minutes / 60, minutes % 60);
    }

    /// <summary>
    /// The tempo advice of the history: stay at a tempo until a session passes 90 %, then go faster.
    /// </summary>
    public static string TempoAdvice(SessionRecord last)
    {
        string score = string.Create(French, $"{last.Score:0} %");
        if (last.Score < ReadyScore)
            return Lang.F(CoreText.Progress_DerniereSeanceTempoResteTempo, score, last.TempoPercent);
        if (last.TempoPercent >= 100)
            return Lang.F(CoreText.Progress_DerniereSeanceTempoMorceauIl, score);
        return Lang.F(CoreText.Progress_DerniereSeanceTempoTuPeux, score, last.TempoPercent, Math.Min(100, last.TempoPercent + 10));
    }

    /// <summary>
    /// A bar's faults in three groups: wrong notes (and notes played in excess), out of time, and
    /// notes not heard (forgotten notes and strings missing from a chord).
    /// </summary>
    public static (int Wrong, int Timing, int NotHeard) Split(BarFaults bar) =>
        (bar.Wrong + bar.Extra, bar.Timing, bar.Missed + bar.Incomplete);

    /// <summary>« 10 fautes, surtout hors du temps »: the bar's most frequent kind of fault.</summary>
    public static string Describe(BarFaults bar)
    {
        var kinds = new (int Count, string Name)[]
        {
            (bar.Wrong, CoreText.Progress_DesFaussesNotes), (bar.Timing, CoreText.Progress_HorsDuTemps), (bar.Missed, CoreText.Progress_DesNotesOubliees),
            (bar.Incomplete, CoreText.Progress_DesAccordsIncomplets), (bar.Extra, CoreText.Progress_DesNotesEnTrop),
        };
        var main = kinds.OrderByDescending(k => k.Count).First();
        string total = Lang.F(bar.Total > 1 ? CoreText.Progress_NFautes : CoreText.Progress_NFaute, bar.Total);
        return main.Count == 0 ? total : Lang.F(CoreText.Progress_TotalSurtout, total, main.Name);
    }

    /// <summary>
    /// The scores of a song's last sessions in a sentence: « De 52 % à 74 % en 8 séances, au tempo 80 % ».
    /// </summary>
    public static string TrendCaption(IReadOnlyList<SessionRecord> sessions)
    {
        if (sessions.Count == 0)
            return CoreText.Progress_PasEncoreSeance;
        var last = sessions[^1];
        string tempo = sessions.All(s => s.TempoPercent == last.TempoPercent) ? Lang.F(CoreText.Progress_Tempo, last.TempoPercent) : "";
        if (sessions.Count == 1)
            return Lang.F(CoreText.Progress_SeuleSeanceInstant, last.Score, tempo);
        return Lang.F(CoreText.Progress_Seances, sessions[0].Score, last.Score, sessions.Count, tempo);
    }
}
