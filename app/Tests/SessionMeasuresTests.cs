using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Evaluation;
using GuitarTeacher.Interop;

namespace GuitarTeacher.Tests;

/// <summary>Duration of a session: the time played, not the time the app stays open.</summary>
public class PlayTimeMeterTests
{
    private double now;
    private readonly PlayTimeMeter meter;

    public PlayTimeMeterTests()
    {
        meter = new PlayTimeMeter(() => now);
        meter.Reset();
    }

    private void At(double seconds) => now = seconds;

    [Fact]
    public void Pauses_AreNotCounted()
    {
        meter.Update(isPlaying: true, isWaiting: false);
        At(60);
        meter.Update(false, false); // pause
        At(600);
        meter.Update(true, false);
        At(630);
        Assert.Equal(90, meter.Elapsed, precision: 6);
    }

    [Fact]
    public void BeforePlay_NothingIsCounted()
    {
        At(500); // the song open, the player not started yet
        meter.Update(true, false);
        At(520);
        Assert.Equal(20, meter.Elapsed, precision: 6);
    }

    [Fact]
    public void Playing_IsCountedEvenWithoutNotes()
    {
        meter.Update(true, false);
        At(300); // the song runs on its own (out of wait mode there is no idle rule)
        Assert.Equal(300, meter.Elapsed, precision: 6);
    }

    [Fact]
    public void Waiting_WithNotesHeard_IsCounted()
    {
        meter.Update(true, true);
        for (int s = 20; s <= 200; s += 20)
        {
            At(s);
            meter.Heard(); // looking for the note: wrong notes heard
        }
        Assert.Equal(200, meter.Elapsed, precision: 6);
    }

    [Fact]
    public void Waiting_InSilence_StopsAfter30Seconds_AndResumesOnANote()
    {
        meter.Update(true, true);
        At(300); // away for 5 minutes
        Assert.Equal(PlayTimeMeter.IdleSeconds, meter.Elapsed, precision: 6);
        At(310);
        meter.Heard(); // back
        At(325);
        Assert.Equal(PlayTimeMeter.IdleSeconds + 15, meter.Elapsed, precision: 6);
    }

    [Fact]
    public void AWait_LongAfterTheLastNote_GetsItsFull30Seconds()
    {
        meter.Update(true, false);
        meter.Heard();
        At(100); // a long passage without notes, then the song waits
        meter.Update(true, true);
        At(200);
        Assert.Equal(100 + PlayTimeMeter.IdleSeconds, meter.Elapsed, precision: 6);
    }

    [Fact]
    public void Reset_StartsFromZero()
    {
        meter.Update(true, false);
        At(50);
        meter.Reset();
        At(70);
        Assert.Equal(20, meter.Elapsed, precision: 6);
    }
}

/// <summary>Score in wait mode: a note counts as right only when right at the first try of its pass.</summary>
public class WaitModeScoreTests
{
    private static NoteResult Result(int id, FaultKind kind) => new(id, kind, 0, 60, id * 0.5);

    [Fact]
    public void WaitMode_WrongThenRight_StaysAFault()
    {
        var results = new SessionResults();
        results.Record(Result(0, FaultKind.Correct), waitMode: true);
        results.Record(Result(1, FaultKind.WrongNote), waitMode: true);
        results.Record(Result(1, FaultKind.WrongNote), waitMode: true);
        results.Record(Result(1, FaultKind.Correct), waitMode: true); // found at the third try
        results.Record(Result(2, FaultKind.Correct), waitMode: true);

        Assert.Equal(2, results.Count(FaultKind.Correct));
        Assert.Equal(1, results.Count(FaultKind.WrongNote));
        Assert.Equal(2, results.WrongAttempts);
        Assert.Equal(200.0 / 3, results.ScorePercent, precision: 6);
    }

    [Fact]
    public void WaitMode_IncompleteChordThenRight_StaysIncomplete()
    {
        var results = new SessionResults();
        results.Record(Result(0, FaultKind.IncompleteChord), waitMode: true);
        results.Record(Result(0, FaultKind.Correct), waitMode: true);

        Assert.Equal(FaultKind.IncompleteChord, results.ByExpected[0].Kind);
        Assert.Equal(0, results.ScorePercent);
    }

    [Fact]
    public void WaitMode_TheFirstFaultOfThePassIsKept()
    {
        var results = new SessionResults();
        results.Record(Result(0, FaultKind.IncompleteChord), waitMode: true);
        results.Record(Result(0, FaultKind.WrongNote), waitMode: true);
        results.Record(Result(0, FaultKind.Correct), waitMode: true);

        Assert.Equal(FaultKind.IncompleteChord, results.ByExpected[0].Kind);
    }

    [Fact]
    public void WaitMode_EachLoopPassStartsAgain()
    {
        var results = new SessionResults();
        // Pass 1: found after a wrong note. Pass 2: right at once, it counts.
        results.Record(Result(0, FaultKind.WrongNote), waitMode: true);
        results.Record(Result(0, FaultKind.Correct), waitMode: true);
        results.Record(Result(0, FaultKind.Correct), waitMode: true);
        Assert.Equal(FaultKind.Correct, results.ByExpected[0].Kind);

        // Pass 3: wrong again before the right note: the latest pass counts.
        results.Record(Result(0, FaultKind.WrongNote), waitMode: true);
        results.Record(Result(0, FaultKind.Correct), waitMode: true);
        Assert.Equal(FaultKind.WrongNote, results.ByExpected[0].Kind);
    }

    [Fact]
    public void WithoutWaitMode_TheLatestPassCounts()
    {
        var results = new SessionResults();
        results.Record(Result(0, FaultKind.WrongNote)); // pass 1 of a loop
        results.Record(Result(0, FaultKind.Correct));   // pass 2
        Assert.Equal(FaultKind.Correct, results.ByExpected[0].Kind);
        Assert.Equal(100, results.ScorePercent);
    }
}

/// <summary>The two measures as saved at the end of a session on the song screen.</summary>
public class SessionMeasuresViewModelTests
{
    private static readonly string Scenario = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
        "..", "..", "..", "..", "..", "assets", "tabs", "scenario-fautes.tex"));

    private double now;

    private SongViewModel Open()
    {
        var vm = new SongViewModel(new NullTransport(), () => true) { PlayTime = new PlayTimeMeter(() => now) };
        Assert.True(vm.Open(Scenario), vm.Error);
        return vm;
    }

    private static GtEvent Evaluation(int id, GtResult result) => new()
    {
        Type = GtEventType.Evaluation, ExpectedId = id, Result = result, Midi = 60,
    };

    private static GtEvent Position(bool playing, bool waiting = false) => new()
    {
        Type = GtEventType.Position, Midi = waiting ? 2 : playing ? 1 : 0, TempoRatio = 1,
    };

    [Fact]
    public void Duration_IsTheTimePlayed_NotTheTimeTheAppStaysOpen()
    {
        var vm = Open();
        now = 1000;
        vm.PlayPauseCommand.Execute(null);
        vm.OnEngineEvent(Position(true));
        now = 1060;
        vm.OnEngineEvent(Evaluation(0, GtResult.Correct));
        vm.OnEngineEvent(Position(false)); // paused, the app left open for 15 minutes
        now = 1960;
        vm.OnEngineEvent(Position(true));
        now = 1990;
        vm.OnEngineEvent(Evaluation(1, GtResult.Correct));
        vm.EndSessionCommand.Execute(null);

        Assert.Equal(90, vm.Report!.Session.DurationSeconds, precision: 6);
    }

    [Fact]
    public void Duration_InWaitMode_StopsWhenNothingIsHeard()
    {
        var vm = Open();
        vm.WaitMode = true;
        now = 0;
        vm.PlayPauseCommand.Execute(null);
        vm.OnEngineEvent(Position(true, waiting: true));
        now = 10;
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Onset });
        vm.OnEngineEvent(Evaluation(0, GtResult.Correct));
        now = 3610; // the player left for an hour, the song still waiting
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.NoteOn, Midi = 62 });
        vm.OnEngineEvent(Evaluation(1, GtResult.Correct));
        now = 3620;
        vm.EndSessionCommand.Execute(null);

        Assert.Equal(10 + PlayTimeMeter.IdleSeconds + 10, vm.Report!.Session.DurationSeconds, precision: 6);
    }

    [Fact]
    public void Score_InWaitMode_CountsOnlyNotesRightAtTheFirstTry()
    {
        var vm = Open();
        vm.WaitMode = true;
        vm.PlayPauseCommand.Execute(null);
        for (int id = 0; id < 13; id++)
        {
            if (id is 2 or 5)
                vm.OnEngineEvent(Evaluation(id, GtResult.WrongNote));
            vm.OnEngineEvent(Evaluation(id, GtResult.Correct));
        }
        vm.EndSessionCommand.Execute(null);

        var session = vm.Report!.Session;
        Assert.Equal(11, session.Correct);
        Assert.Equal(2, session.Wrong);
        Assert.Equal(84.6, session.Score, precision: 1); // 11 of 13, not 100 %
        Assert.Equal("85 %", vm.ReportScore);
        Assert.Equal(2, session.Faults.Count); // the two notes searched for are in the report's bars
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
