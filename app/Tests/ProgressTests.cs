using GuitarTeacher.Core.History;

namespace GuitarTeacher.Tests;

/// <summary>Lot 19: the figures of the progress screens, from the recorded sessions only.</summary>
public class ProgressTests
{
    private static PlayedSession At(DateTime at, double minutes, double score, long song = 1, int tempo = 80) =>
        new(song, $"Morceau {song}", $@"C:\m{song}.tex",
            new SessionRecord { StartedAt = at, DurationSeconds = minutes * 60, Score = score, TempoPercent = tempo });

    [Fact]
    public void Stats_AddUpThePeriodOnly()
    {
        var sessions = new[]
        {
            At(new DateTime(2026, 12, 1, 18, 0, 0), 30, 50),
            At(new DateTime(2026, 12, 10, 18, 0, 0), 20, 70),
            At(new DateTime(2026, 12, 10, 21, 0, 0), 10, 80, song: 2),
            At(new DateTime(2026, 12, 11, 9, 0, 0), 15, 90),
            At(new DateTime(2026, 12, 12, 9, 0, 0), 5, 60),
        };
        var stats = Progress.Stats(sessions, new DateTime(2026, 12, 5), new DateTime(2026, 12, 12));

        Assert.Equal(TimeSpan.FromMinutes(45), stats.PlayTime);
        Assert.Equal(2, stats.DaysPlayed);
        Assert.Equal(2, stats.LongestStreak); // 10 and 11 December
        Assert.Equal(80, stats.AverageScore!.Value, precision: 6);
        Assert.Equal(2, stats.SongsPlayed);
        Assert.Equal(3, stats.Sessions);

        var empty = Progress.Stats(sessions, new DateTime(2026, 1, 1), new DateTime(2026, 2, 1));
        Assert.Null(empty.AverageScore);
        Assert.Equal(0, empty.DaysPlayed);
    }

    [Fact]
    public void LongestStreak_CountsDaysInARow()
    {
        Assert.Equal(0, Progress.LongestStreak([]));
        Assert.Equal(3, Progress.LongestStreak([
            new DateTime(2026, 12, 1, 8, 0, 0), new DateTime(2026, 12, 1, 20, 0, 0), new DateTime(2026, 12, 3),
            new DateTime(2026, 12, 4), new DateTime(2026, 12, 5), new DateTime(2026, 12, 7)]));
    }

    [Fact]
    public void MinutesByDay_AddsTheSessionsOfADay()
    {
        var days = Progress.MinutesByDay([At(new DateTime(2026, 12, 10, 18, 0, 0), 20, 70), At(new DateTime(2026, 12, 10, 21, 0, 0), 10, 80)]);
        Assert.Equal(30, days[new DateTime(2026, 12, 10)], precision: 6);
    }

    [Theory]
    [InlineData(25, "25 min")]
    [InlineData(60, "1 h 00")]
    [InlineData(400, "6 h 40")]
    public void Duration_IsSaidInHoursAndMinutes(double minutes, string text) =>
        Assert.Equal(text, Progress.Duration(TimeSpan.FromMinutes(minutes)));

    [Theory]
    [InlineData(74, 80, "Dernière séance à 74 % au tempo 80 %. Reste à ce tempo jusqu'à dépasser 90 %, puis accélère de 10 %.")]
    [InlineData(92, 80, "Dernière séance à 92 % au tempo 80 % : tu peux monter à 90 %.")]
    [InlineData(90, 95, "Dernière séance à 90 % au tempo 95 % : tu peux monter à 100 %.")]
    [InlineData(95, 100, "Dernière séance à 95 % au tempo du morceau : il est en place.")]
    public void TempoAdvice_FollowsTheNinetyPercentRule(double score, int tempo, string advice) =>
        Assert.Equal(advice, Progress.TempoAdvice(new SessionRecord { Score = score, TempoPercent = tempo }));

    [Fact]
    public void BarFaults_FallIntoThreeGroups_AndAreDescribedByTheMostFrequent()
    {
        var bar = new BarFaults(Bar: 9, Total: 12, Wrong: 2, Timing: 7, Missed: 1, Extra: 1, Incomplete: 1);
        Assert.Equal((3, 7, 2), Progress.Split(bar));
        Assert.Equal("12 fautes, surtout hors du temps", Progress.Describe(bar));
        Assert.Equal("1 faute, surtout des accords incomplets", Progress.Describe(new BarFaults(2, 1, 0, 0, 0, 0, 1)));
    }

    [Fact]
    public void TrendCaption_SaysTheFirstAndLastScores_AndTheTempoWhenItDidNotChange()
    {
        Assert.Equal("Pas encore de séance.", Progress.TrendCaption([]));
        var same = new[] { new SessionRecord { Score = 52, TempoPercent = 80 }, new SessionRecord { Score = 74, TempoPercent = 80 } };
        Assert.Equal("De 52 % à 74 % en 2 séances, au tempo 80 %.", Progress.TrendCaption(same));
        var changed = new[] { new SessionRecord { Score = 52, TempoPercent = 70 }, new SessionRecord { Score = 74, TempoPercent = 80 } };
        Assert.Equal("De 52 % à 74 % en 2 séances.", Progress.TrendCaption(changed));
    }
}
