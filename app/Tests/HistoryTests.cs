using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Evaluation;
using GuitarTeacher.Core.History;
using GuitarTeacher.Core.Songs;
using GuitarTeacher.Interop;
using Microsoft.Data.Sqlite;

namespace GuitarTeacher.Tests;

public sealed class HistoryStoreTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "gt-tests-" + Guid.NewGuid().ToString("N"));
    private string DbPath => Path.Combine(dir, "history.db");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }

    private static SessionRecord Session(DateTime at, double score, params FaultRecord[] faults) => new()
    {
        StartedAt = at, DurationSeconds = 60, TempoPercent = 80, Score = score, Correct = 10, Wrong = 2, Faults = faults,
    };

    [Fact]
    public void Sessions_AreKeptPerSongInOrder()
    {
        var store = new HistoryStore(DbPath);
        long song = store.EnsureSong(@"C:\tabs\a.gp", "Morceau A", "gp");
        Assert.Equal(song, store.EnsureSong(@"C:\tabs\a.gp", "Morceau A", "gp")); // same path, same song

        store.SaveSession(song, Session(new DateTime(2026, 11, 20, 18, 0, 0), 60));
        store.SaveSession(song, Session(new DateTime(2026, 11, 28, 18, 0, 0), 85));

        var reopened = new HistoryStore(DbPath);
        var sessions = reopened.Sessions(song);
        Assert.Equal([60.0, 85.0], sessions.Select(s => s.Score));
        Assert.Equal(80, sessions[0].TempoPercent);
        var summary = Assert.Single(reopened.Songs());
        Assert.Equal(("Morceau A", 2, 85.0), (summary.Title, summary.Sessions, summary.BestScore));
    }

    [Fact]
    public void MostMissedBars_GatherFaultsOfAllSessions()
    {
        var store = new HistoryStore(DbPath);
        long song = store.EnsureSong("a.gp", "A", "gp");
        store.SaveSession(song, Session(DateTime.Now, 50,
            new FaultRecord(3, 1, FaultKind.WrongNote, 0, 61, 3.0), new FaultRecord(4, 1, FaultKind.Late, 150, 62, 3.6)));
        store.SaveSession(song, Session(DateTime.Now, 70,
            new FaultRecord(4, 1, FaultKind.Missed, 0, -1, 3.5), new FaultRecord(9, 3, FaultKind.Early, -120, 64, 9.0)));

        var bars = store.MostMissedBars(song, 5);

        Assert.Equal(new BarFaults(2, 3, 1, 1, 1, 0, 0), bars[0]); // bar index 1 = bar 2 as printed
        Assert.Equal(4, bars[1].Bar);
    }

    [Fact]
    public void GuitarRigPreset_IsStoredWithTheSong()
    {
        var store = new HistoryStore(DbPath);
        Assert.Null(store.GetPreset("a.gp"));
        store.SetPreset("a.gp", "A", [1, 2, 3]);
        Assert.Equal([1, 2, 3], new HistoryStore(DbPath).GetPreset("a.gp"));
    }
}

public sealed class SessionReportTests : IDisposable
{
    private static readonly string Scenario = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
        "..", "..", "..", "..", "..", "assets", "tabs", "scenario-fautes.tex"));

    private readonly string dir = Path.Combine(Path.GetTempPath(), "gt-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }

    private static GtEvent Evaluation(int id, GtResult result, float offset = 0, int played = -1, double position = 0) => new()
    {
        Type = GtEventType.Evaluation, ExpectedId = id, Result = result, OffsetMs = offset, Midi = played, PositionSeconds = position,
    };

    // The fault scenario of lot 6, as the engine reports it.
    private static void PlayScenario(SongViewModel vm)
    {
        foreach (var (id, result, offset, played) in new[]
        {
            (0, GtResult.Correct, 0f, 60), (1, GtResult.Correct, 0f, 62), (2, GtResult.WrongNote, 0f, 65), (3, GtResult.Timing, 150f, 65),
            (4, GtResult.Correct, 0f, 67), (5, GtResult.Timing, -130f, 69), (6, GtResult.Missed, 0f, -1), (7, GtResult.Correct, 0f, 72),
            (8, GtResult.Correct, 0f, 72), (9, GtResult.Correct, 0f, 69), (10, GtResult.Correct, 0f, 55), (11, GtResult.Correct, 0f, 57),
            (12, GtResult.Correct, 0f, 64),
        })
            vm.OnEngineEvent(Evaluation(id, result, offset, played));
        vm.OnEngineEvent(Evaluation(-1, GtResult.Extra, 0, 62, 5.0));
    }

    [Fact]
    public void EndOfSession_SavesItAndShowsTheReport()
    {
        var history = new HistoryStore(Path.Combine(dir, "h.db"));
        var vm = new SongViewModel(new NullTransport(), () => true) { History = history };
        Assert.True(vm.Open(Scenario), vm.Error);
        vm.PlayPauseCommand.Execute(null); // starts the session
        PlayScenario(vm);

        int saved = 0;
        vm.SessionSaved += () => saved++;
        vm.EndSessionCommand.Execute(null);

        Assert.Equal(1, saved);
        Assert.True(vm.IsReportVisible);
        Assert.Equal("64 %", vm.ReportScore);
        Assert.Contains("Justes 9 · fausses 1 · décalées 2 · oubliées 1 · en trop 1", vm.ReportCounts);
        Assert.Equal("Première séance enregistrée sur ce morceau.", vm.ReportComparison);
        // Bar 1: the wrong E4 and the late F4; bar 2: the early A4 and the missed B4.
        Assert.Equal([1, 2, 3], vm.ReportWorstBars.Select(b => b.Bar));
        Assert.Contains("Mesure 1 : 2 fautes (1 fausse, 1 décalée)", vm.ReportWorstBars[0].Label);

        var record = Assert.Single(history.Sessions(history.Songs()[0].Id));
        Assert.Equal(64.3, record.Score, precision: 1);
        // Lot 19: where the session stopped, the bar of the last note judged.
        var last = vm.Song!.Events.Where(e => e.Id <= 12).MaxBy(e => e.TimeSeconds)!;
        Assert.Equal(last.BarIndex + 1, record.LastBar);
    }

    [Fact]
    public void SecondSession_IsComparedWithTheBestBefore()
    {
        var history = new HistoryStore(Path.Combine(dir, "h.db"));
        var vm = new SongViewModel(new NullTransport(), () => true) { History = history };
        Assert.True(vm.Open(Scenario), vm.Error);
        vm.PlayPauseCommand.Execute(null);
        PlayScenario(vm);
        vm.EndSessionCommand.Execute(null);

        vm.CloseReportCommand.Execute(null);
        vm.PlayPauseCommand.Execute(null);
        for (int id = 0; id < 13; id++)
            vm.OnEngineEvent(Evaluation(id, GtResult.Correct));
        vm.EndSessionCommand.Execute(null);

        Assert.Equal("100 %", vm.ReportScore);
        Assert.Contains("64 % (+36 points) sur 1 séance", vm.ReportComparison);
    }

    [Fact]
    public void SameScoreAgain_IsShownAsEqualled()
    {
        var history = new HistoryStore(Path.Combine(dir, "h.db"));
        var vm = new SongViewModel(new NullTransport(), () => true) { History = history };
        Assert.True(vm.Open(Scenario), vm.Error);
        for (int run = 0; run < 2; run++)
        {
            vm.CloseReportCommand.Execute(null);
            vm.PlayPauseCommand.Execute(null);
            PlayScenario(vm);
            vm.EndSessionCommand.Execute(null);
        }

        Assert.Contains("64 % (score égalé) sur 1 séance", vm.ReportComparison);
    }

    [Fact]
    public void NoJudgedNote_NoSession()
    {
        var history = new HistoryStore(Path.Combine(dir, "h.db"));
        var vm = new SongViewModel(new NullTransport(), () => true) { History = history };
        Assert.True(vm.Open(Scenario), vm.Error);
        vm.PlayPauseCommand.Execute(null);
        vm.EndSessionCommand.Execute(null);

        Assert.False(vm.IsReportVisible);
        Assert.Empty(history.Songs());
    }

    [Fact]
    public void PracticeBar_LoopsOnIt()
    {
        var vm = new SongViewModel(new NullTransport(), () => true);
        Assert.True(vm.Open(Scenario), vm.Error);
        vm.PracticeBarCommand.Execute(2);

        Assert.True(vm.LoopEnabled);
        Assert.Equal((2, 2), (vm.LoopFromBar, vm.LoopToBar));
        Assert.False(vm.IsReportVisible);
    }

    private sealed class NullTransport : ITransport
    {
        public void Play() { }
        public void Pause() { }
        public void Seek(double positionSeconds) { }
        public void SetTempo(double ratio) { }
        public void SetLoop(double startSeconds, double endSeconds) { }
    }
}
