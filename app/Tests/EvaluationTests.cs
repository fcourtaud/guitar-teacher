using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Evaluation;
using GuitarTeacher.Interop;

namespace GuitarTeacher.Tests;

public class SessionResultsTests
{
    [Fact]
    public void Counts_Score_AndLatestResultPerNote()
    {
        var results = new SessionResults();
        results.Record(new NoteResult(0, FaultKind.Correct, 5, 60, 0));
        results.Record(new NoteResult(1, FaultKind.WrongNote, 0, 63, 0.5));
        results.Record(new NoteResult(2, FaultKind.Late, 150, 64, 1.15));
        results.Record(new NoteResult(-1, FaultKind.Extra, 0, 70, 2.0));
        results.Record(new NoteResult(1, FaultKind.Correct, 0, 62, 0.5)); // played again by a loop (wait mode: see WaitModeScoreTests)

        Assert.Equal(3, results.Judged);
        Assert.Equal(2, results.Count(FaultKind.Correct));
        Assert.Equal(1, results.Count(FaultKind.Extra));
        Assert.Equal(1, results.WrongAttempts);
        Assert.Equal(50.0, results.ScorePercent, precision: 6); // 2 right out of 3 notes + 1 extra
    }

    [Theory]
    [InlineData(ToleranceProfile.Beginner, 120f, 45f)]
    [InlineData(ToleranceProfile.Normal, 80f, 30f)]
    [InlineData(ToleranceProfile.Demanding, 50f, 20f)]
    public void Profiles_HaveTheirTolerances(ToleranceProfile profile, float timing, float pitch) =>
        Assert.Equal((timing, pitch), ToleranceProfiles.Values(profile));
}

public class EvaluationViewModelTests
{
    private static readonly string Scenario = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
        "..", "..", "..", "..", "..", "assets", "tabs", "scenario-fautes.tex"));

    private readonly FakeEvaluator evaluator = new();

    private SongViewModel Open()
    {
        var vm = new SongViewModel(new NullTransport(), () => true, null, evaluator);
        Assert.True(vm.Open(Scenario), vm.Error);
        return vm;
    }

    private static GtEvent Evaluation(int id, GtResult result, float offsetMs = 0, int played = -1, double position = 0) => new()
    {
        Type = GtEventType.Evaluation, ExpectedId = id, Result = result, OffsetMs = offsetMs, Midi = played, PositionSeconds = position,
    };

    [Fact]
    public void Open_SendsTheExpectedEventsAndTheTolerances()
    {
        Open();
        Assert.Equal(13, evaluator.Loaded.Count);
        Assert.Equal([60], evaluator.Loaded[0].Midi);
        Assert.Equal(1.0, evaluator.Loaded[2].TimeSeconds, precision: 6);
        Assert.Equal((80f, 30f), evaluator.Tolerances);
    }

    [Fact]
    public void Results_UpdateTheScoreAndTheFretboardFeedback()
    {
        var vm = Open();
        vm.OnEngineEvent(Evaluation(0, GtResult.Correct, 4, 60));
        vm.OnEngineEvent(Evaluation(2, GtResult.WrongNote, 0, 65));
        vm.OnEngineEvent(Evaluation(3, GtResult.Timing, 150, 65));

        Assert.Equal(FaultKind.Late, vm.LastFeedback!.Kind);
        Assert.Contains("justes 1", vm.ScoreText);
        Assert.Contains("fausses 1", vm.ScoreText);
        Assert.Contains("décalées 1", vm.ScoreText);

        vm.OnEngineEvent(Evaluation(2, GtResult.WrongNote, 0, 65));
        Assert.Equal(FaultKind.WrongNote, vm.LastFeedback!.Kind);
        // E4 expected on string 1 fret 0; F4 played: shown one fret higher on the same string.
        Assert.Equal(new Core.Songs.ExpectedNote(1, 1, 65), vm.LastFeedback.Played);
    }

    [Fact]
    public void Extra_IsCountedWithoutAnExpectedNote()
    {
        var vm = Open();
        vm.OnEngineEvent(Evaluation(-1, GtResult.Extra, 0, 62, 5.0));
        Assert.Equal(FaultKind.Extra, vm.LastFeedback!.Kind);
        Assert.Single(vm.Results.Extras);
        Assert.Contains("en trop 1", vm.ScoreText);
    }

    [Fact]
    public void ProfileAndWaitMode_AreSentToTheEngine()
    {
        var vm = Open();
        vm.Tolerance = ToleranceProfile.Demanding;
        Assert.Equal((50f, 20f), evaluator.Tolerances);
        vm.WaitMode = true;
        Assert.True(evaluator.Waiting);
    }

    [Fact]
    public void Waiting_IsShownWithTheNoteToPlay()
    {
        var vm = Open();
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Position, Midi = 2, PositionSeconds = 1.0, TempoRatio = 1 });
        vm.UpdateFrame(1.0);

        Assert.True(vm.IsWaiting);
        Assert.Equal("En attente : jouer E4", vm.PositionText);
    }

    [Fact]
    public void Rewind_StartsANewSession()
    {
        var vm = Open();
        vm.OnEngineEvent(Evaluation(0, GtResult.Correct));
        vm.RewindCommand.Execute(null);
        Assert.True(vm.IsAskingRestart); // lot 26: statistics in the session, the player chooses
        vm.RestartFromZeroCommand.Execute(null);
        Assert.Equal(0, vm.Results.Judged);
        Assert.Equal("", vm.ScoreText);
    }

    private sealed class FakeEvaluator : IEvaluator
    {
        public IReadOnlyList<ExpectedForEngine> Loaded { get; private set; } = [];
        public (float, float) Tolerances;
        public bool Waiting;
        public void LoadExpected(IReadOnlyList<ExpectedForEngine> events) => Loaded = events;
        public void SetTolerances(float timingMs, float pitchCents) => Tolerances = (timingMs, pitchCents);
        public void SetWaitMode(bool on) => Waiting = on;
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
