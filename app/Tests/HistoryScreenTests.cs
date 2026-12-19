using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Evaluation;
using GuitarTeacher.Core.History;
using Microsoft.Data.Sqlite;

namespace GuitarTeacher.Tests;

/// <summary>Lot 19: the history redrawn from the mockup (« Ta progression »).</summary>
public sealed class HistoryScreenTests : IDisposable
{
    private static readonly DateTime Today = new(2026, 12, 19, 20, 0, 0); // a Saturday
    private readonly string dir = Path.Combine(Path.GetTempPath(), "gt-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }

    private static SessionRecord Session(DateTime at, double minutes, double score, int tempo = 80, bool wait = false,
                                         params FaultRecord[] faults) => new()
    {
        StartedAt = at, DurationSeconds = minutes * 60, Score = score, TempoPercent = tempo, WaitMode = wait, Correct = 10, Faults = faults,
    };

    private (HistoryViewModel Vm, HistoryStore Store, long A, long B) TwoSongs()
    {
        var store = new HistoryStore(Path.Combine(dir, "h.db"));
        long a = store.EnsureSong(@"C:\tabs\a.gp", "Morceau A", "gp");
        long b = store.EnsureSong(@"C:\tabs\b.gp", "Morceau B", "gp");
        // Before the last 30 days: 20 min at 50 %.
        store.SaveSession(a, Session(Today.AddDays(-40), 20, 50, tempo: 60));
        // The last 30 days: A on the 10th and 11th (30 + 45 min), B today (10 min, waiting).
        store.SaveSession(a, Session(new DateTime(2026, 12, 10, 18, 0, 0), 30, 70, tempo: 70,
                                     faults: [new FaultRecord(1, 2, FaultKind.WrongNote, 0, 60, 1), new FaultRecord(2, 2, FaultKind.Late, 90, 62, 1.5),
                                              new FaultRecord(3, 2, FaultKind.Late, 80, 62, 1.6), new FaultRecord(4, 2, FaultKind.IncompleteChord, 0, -1, 1.7)]));
        store.SaveSession(a, Session(new DateTime(2026, 12, 11, 18, 0, 0), 45, 92, tempo: 80));
        store.SaveSession(b, Session(Today.AddHours(-1), 10, 40, wait: true));
        var vm = new HistoryViewModel(store, () => Today);
        vm.Refresh();
        return (vm, store, a, b);
    }

    [Fact]
    public void Figures_AddUpThePeriod_AndCompareWithThePeriodBefore()
    {
        var (vm, _, _, _) = TwoSongs();
        Assert.Equal(HistoryPeriod.Month, vm.Period);
        Assert.Equal(["Temps de jeu", "Jours joués", "Score moyen", "Morceaux travaillés"], vm.Figures.Select(f => f.Label));
        Assert.Equal(("1 h 25", "contre 20 min les 30 jours d'avant", true), (vm.Figures[0].Value, vm.Figures[0].Note, vm.Figures[0].IsGood));
        Assert.Equal(("3", "sur 30 · 2 jours de suite au mieux"), (vm.Figures[1].Value, vm.Figures[1].Note));
        Assert.Equal(("67 %", "contre 50 % les 30 jours d'avant"), (vm.Figures[2].Value, vm.Figures[2].Note));
        Assert.Equal(("2", "en 3 séances"), (vm.Figures[3].Value, vm.Figures[3].Note));

        vm.SetPeriodCommand.Execute(HistoryPeriod.Week);
        Assert.Equal("10 min", vm.Figures[0].Value);
        Assert.Equal("contre 1 h 15 les 7 jours d'avant", vm.Figures[0].Note);
        Assert.False(vm.Figures[0].IsGood);

        // Since the beginning: nothing to compare with.
        vm.SetPeriodCommand.Execute(HistoryPeriod.All);
        Assert.True(vm.IsAll);
        Assert.Equal(("1 h 45", "en 4 séances"), (vm.Figures[0].Value, vm.Figures[0].Note));
        Assert.Equal("toutes séances confondues", vm.Figures[2].Note);
    }

    [Fact]
    public void Figures_SayWhenThereIsNoSession()
    {
        var store = new HistoryStore(Path.Combine(dir, "h.db"));
        var vm = new HistoryViewModel(store, () => Today);
        vm.Refresh();
        Assert.True(vm.IsEmpty);
        Assert.Equal("—", vm.Figures[2].Value);
        Assert.Equal("pas encore de séance", vm.Figures[2].Note);
        Assert.Equal("pas encore de séance", vm.Figures[1].Note);
    }

    [Fact]
    public void Calendar_ShowsFourWeeksFromMonday_TodayMarked_AndTheTimePlayedEachDay()
    {
        var (vm, _, _, _) = TwoSongs();
        Assert.Equal(HistoryViewModel.CalendarWeeks, vm.Calendar.Count);
        Assert.Equal("23", vm.Calendar[0].Label); // Monday 23 November
        Assert.Equal("23 nov. → 19 déc.", vm.CalendarSpan);
        var days = vm.Calendar.SelectMany(w => w.Days).ToList();
        Assert.Equal(new DateTime(2026, 11, 23), days[0].Day);
        Assert.Equal(DayOfWeek.Monday, days[0].Day.DayOfWeek);

        var today = Assert.Single(days, d => d.IsToday);
        Assert.Equal((1, Today.Date), (today.Level, today.Day)); // 10 min
        Assert.Equal(2, days.Single(d => d.Day == new DateTime(2026, 12, 10)).Level); // 30 min
        Assert.Equal(3, days.Single(d => d.Day == new DateTime(2026, 12, 11)).Level); // 45 min
        Assert.False(days[^1].InSpan); // Sunday 20 December is still to come
        Assert.Equal(0, days[^1].Level);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(14.9, 1)]
    [InlineData(15, 2)]
    [InlineData(40, 3)]
    public void Calendar_Levels(double minutes, int level) => Assert.Equal(level, HistoryViewModel.LevelFor(minutes));

    [Fact]
    public void SelectedSong_DrawsItsScoresAndTempos_WithTheAdvice_AndThePassagesThatResist()
    {
        var (vm, _, _, _) = TwoSongs();
        Assert.Equal("Morceau B", vm.SelectedSong!.Title); // the song played last
        vm.SelectSongCommand.Execute(vm.Songs.Single(s => s.Title == "Morceau A"));
        Assert.True(vm.SelectedSong.IsSelected);
        Assert.False(vm.Songs.Single(s => s.Title == "Morceau B").IsSelected);

        Assert.Equal(3, vm.Chart.Count);
        Assert.Equal(["60%", "70%", "80%"], vm.Chart.Select(c => c.Label));
        Assert.Equal(HistoryViewModel.ChartHeight * 0.92, vm.Chart[2].ScoreHeight, precision: 6);
        Assert.True(vm.Chart[2].IsReady);
        Assert.False(vm.Chart[1].IsReady);
        Assert.Equal("Dernière séance à 92 % au tempo 80 % : tu peux monter à 90 %.", vm.Advice);

        var worst = Assert.Single(vm.Worst);
        Assert.Equal(("Mesure 3", "4 fautes, surtout hors du temps"), (worst.Title, worst.Detail));
        Assert.Equal((25.0, 50.0, 25.0), (worst.Wrong, worst.Timing, worst.NotHeard));

        string? path = null;
        int? from = null, to = null;
        vm.PlayRequested += (p, f, t) => (path, from, to) = (p, f, t);
        vm.LoopBarCommand.Execute(worst);
        Assert.Equal((@"C:\tabs\a.gp", 3, 3), (path, from, to));
    }

    [Fact]
    public void LastSessions_AreOfAllSongsOrOfTheSelectedOne_PageByPage()
    {
        var (vm, _, _, _) = TwoSongs();
        vm.RecentPages.PageSize = 2;
        Assert.Equal("1 / 2", vm.RecentPages.PageText);
        var first = vm.RecentPages.Items[0];
        Assert.Equal(("Sam. 19 déc., 19:00", "Morceau B", "attente", "40 %"), (first.Date, first.Song, first.Mode, first.Score));
        Assert.Equal("en rythme", vm.RecentPages.Items[1].Mode);

        vm.ShowRecentOfSongCommand.Execute(null);
        Assert.True(vm.RecentOfSong);
        Assert.Single(vm.RecentPages.Items);
        Assert.Equal("1 / 1", vm.RecentPages.PageText);

        string? opened = null;
        vm.PlayRequested += (p, _, _) => opened = p;
        vm.OpenSessionCommand.Execute(vm.RecentPages.Items[0]);
        Assert.Equal(@"C:\tabs\b.gp", opened);
    }

    [Fact]
    public void Refresh_KeepsTheSelectedSong()
    {
        var (vm, store, a, _) = TwoSongs();
        vm.SelectSongCommand.Execute(vm.Songs.Single(s => s.Song.Id == a));
        store.SaveSession(a, Session(Today, 5, 95, tempo: 100));
        vm.Refresh();
        Assert.Equal(a, vm.SelectedSong!.Song.Id);
        Assert.Equal("Dernière séance à 95 % au tempo du morceau : il est en place.", vm.Advice);
    }
}
