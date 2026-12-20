using GuitarTeacher.App.Services;
using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Audio;
using GuitarTeacher.Interop;

namespace GuitarTeacher.Tests;

/// <summary>
/// Lot 26: « Écouter le morceau », Space, « Revenir au début » and keeping the computer awake.
/// exemple.tex: 80 bpm in 4/4 (a bar lasts 3 s), its first note at 0.
/// </summary>
public class Lot26Tests
{
    private sealed class FakeEngine : ITransport, IMetronome, IEvaluator
    {
        public List<string> Calls { get; } = [];
        public void Play() => Calls.Add("Play");
        public void Pause() => Calls.Add("Pause");
        public void Seek(double positionSeconds) => Calls.Add(FormattableString.Invariant($"Seek {positionSeconds:0.###}"));
        public void SetTempo(double ratio) => Calls.Add(FormattableString.Invariant($"Tempo {ratio:0.###}"));
        public void SetLoop(double startSeconds, double endSeconds) => Calls.Add(FormattableString.Invariant($"Loop {startSeconds:0.###}-{endSeconds:0.###}"));
        public void SetBeats(IReadOnlyList<BeatTime> beats) { }
        public void SetEnabled(bool on, float gain = 0.5f) => Calls.Add($"Metronome {on}");
        public void SetGuide(bool on, float gain = 0.6f) => Calls.Add(FormattableString.Invariant($"Guide {on} {gain:0.##}"));
        public void LoadExpected(IReadOnlyList<ExpectedForEngine> events) { }
        public void SetTolerances(float timingMs, float pitchCents) { }
        public void SetWaitMode(bool on) => Calls.Add($"Wait {on}");
    }

    private sealed class FakeKeepAwake : IKeepAwake
    {
        public List<bool> Requests { get; } = [];
        public bool Awake => Requests.Count > 0 && Requests[^1];
        public void Set(bool awake)
        {
            if (Requests.Count == 0 || Requests[^1] != awake)
                Requests.Add(awake);
        }
    }

    private readonly FakeEngine engine = new();
    private readonly FakeKeepAwake keepAwake = new();

    private SongViewModel Open()
    {
        var vm = new SongViewModel(engine, () => true, engine, engine) { KeepAwake = keepAwake };
        Assert.True(vm.Open(Assets.Tab("exemple.tex")), vm.Error);
        engine.Calls.Clear();
        return vm;
    }

    /// <summary>What the engine says ten times a second.</summary>
    private static void Engine(SongViewModel vm, double position, bool playing) =>
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Position, Midi = playing ? 1 : 0, PositionSeconds = position, TempoRatio = 1 });

    private static GtEvent Correct(SongViewModel vm, int index) => new()
    {
        Type = GtEventType.Evaluation, ExpectedId = vm.Song!.Events[index].Id, Result = GtResult.Correct, Midi = -1,
        PositionSeconds = vm.Song.Events[index].TimeSeconds,
    };

    // --- Accompaniment volume ------------------------------------------------------------------

    [Theory]
    [InlineData(100, 1.0)]
    [InlineData(75, 0.3162)] // -10 dB
    [InlineData(50, 0.1)] // -20 dB
    [InlineData(1, 0.0102)] // about -40 dB
    [InlineData(0, 0.0)] // off
    public void Volume_IsInDecibelsOfTheGuitarLevel(int percent, double gain) =>
        Assert.Equal(gain, AccompanimentVolume.Gain(percent), precision: 3);

    [Fact]
    public void Volume_AtZeroSwitchesTheAccompanimentOff()
    {
        var vm = Open();
        vm.GuideOn = true;
        vm.GuideVolume = 0;
        Assert.Equal("Guide False 0", engine.Calls[^1]);
    }

    // --- Écouter le morceau --------------------------------------------------------------------

    [Fact]
    public void Listen_PlaysTheSongAsItMustBePlayed_FromWhereItStands()
    {
        var vm = Open();
        vm.WaitMode = true;
        vm.LoopEnabled = true;
        vm.LoopFromBar = 2;
        vm.TempoPercent = 70;
        vm.CountIn = true;
        vm.UpdateFrame(4.5);
        engine.Calls.Clear();

        vm.ToggleListenCommand.Execute(null);

        Assert.True(vm.IsListening);
        // No wait mode, no loop, no count-in, the metronome as « avec métronome » says, the song from here.
        Assert.Equal(["Wait False", "Loop 0-0", "Metronome False", "Guide True 0.4", "Tempo 0.7", "Seek 4.5", "Play"], engine.Calls);
        Assert.True(vm.WaitMode); // the setting itself is untouched
    }

    [Fact]
    public void Listen_JudgesNothing_AndEndsWhereItStarted()
    {
        var vm = Open();
        vm.WaitMode = true;
        vm.MetronomeOn = true;
        vm.ListenWithMetronome = true;
        vm.ToggleListenCommand.Execute(null);
        Assert.Contains("Metronome True", engine.Calls);
        Engine(vm, 2, playing: true);
        vm.OnEngineEvent(Correct(vm, 0));
        Assert.Equal(0, vm.Results.Judged);
        engine.Calls.Clear();

        vm.UpdateFrame(vm.Song!.DurationSeconds + 0.5); // the end of the song

        Assert.False(vm.IsListening);
        Assert.Equal(0, vm.Position);
        Assert.Equal(["Pause", "Wait True", "Metronome True", "Guide False 0.4", "Loop 0-0", "Seek 0"], engine.Calls);
        Assert.Null(vm.Report);
    }

    [Fact]
    public void Play_StopsTheListening_AndPlaysFromWhereItStarted()
    {
        var vm = Open();
        vm.ToggleListenCommand.Execute(null);
        Engine(vm, 1.7, playing: true);
        engine.Calls.Clear();

        vm.PlayPauseCommand.Execute(null);

        Assert.False(vm.IsListening);
        Assert.Equal("Seek -3", engine.Calls[^2]); // a session from the start, with its count-in
        Assert.Equal("Play", engine.Calls[^1]);
    }

    [Fact]
    public void LeavingTheScreen_StopsTheListening()
    {
        var vm = Open();
        vm.ToggleListenCommand.Execute(null);
        Engine(vm, 1, playing: true);
        vm.OnSongScreenShown(false);
        Assert.False(vm.IsListening);
        Assert.False(keepAwake.Awake);
    }

    // --- Space ----------------------------------------------------------------------------------

    [Fact]
    public void Space_PausesAndGoesOnWhereItStopped_WithoutACountIn()
    {
        var vm = Open();
        vm.CountIn = true;
        Assert.False(vm.HandleSpace()); // nothing runs: Space belongs to the focused control
        vm.PlayPauseCommand.Execute(null);
        Engine(vm, 4.2, playing: true);
        vm.UpdateFrame(4.2);
        engine.Calls.Clear();

        Assert.True(vm.HandleSpace());
        Assert.Equal(["Pause"], engine.Calls);
        Engine(vm, 4.23, playing: false); // the engine stops a few blocks later
        vm.UpdateFrame(4.23);
        Assert.True(vm.IsResumable);
        engine.Calls.Clear();

        Assert.True(vm.HandleSpace());
        Assert.Equal("Seek 4.23", engine.Calls[^2]); // where it stopped, no bar of count-in
        Assert.Equal("Play", engine.Calls[^1]);
    }

    [Fact]
    public void Space_AfterAClickOnTheTablature_StartsThereWithTheCountIn()
    {
        var vm = Open();
        vm.CountIn = true;
        vm.PlayPauseCommand.Execute(null);
        Engine(vm, 4.2, playing: true);
        vm.HandleSpace();
        Engine(vm, 4.2, playing: false);
        vm.SeekToEvent(2);
        double at = vm.Song!.Events[2].TimeSeconds;
        vm.UpdateFrame(at);
        engine.Calls.Clear();

        vm.HandleSpace();
        Assert.Equal(FormattableString.Invariant($"Seek {at - 3:0.###}"), engine.Calls[^2]);
    }

    [Fact]
    public void Listen_IsNotChangedByTheSettingsBesideIt()
    {
        var vm = Open();
        vm.ToggleListenCommand.Execute(null);
        engine.Calls.Clear();
        vm.WaitMode = true;
        vm.MetronomeOn = !vm.MetronomeOn;
        vm.LoopEnabled = true;
        Assert.Empty(engine.Calls); // kept for after the listening

        vm.ToggleListenCommand.Execute(null);
        Assert.Contains("Wait True", engine.Calls);
        Assert.Contains(engine.Calls, c => c.StartsWith("Loop 0-") && c != "Loop 0-0");
    }

    [Fact]
    public void Space_PausedInTheCountIn_StartsAgainWithTheCountIn()
    {
        var vm = Open();
        vm.CountIn = true;
        vm.PlayPauseCommand.Execute(null);
        Engine(vm, -2, playing: true);
        vm.HandleSpace();
        Engine(vm, -2, playing: false);
        vm.UpdateFrame(-2);
        engine.Calls.Clear();
        vm.HandleSpace();
        Assert.Equal("Seek -3", engine.Calls[^2]);
    }

    [Fact]
    public void Space_PausesAndResumesTheListening()
    {
        var vm = Open();
        vm.ToggleListenCommand.Execute(null);
        Engine(vm, 1, playing: true);
        engine.Calls.Clear();
        Assert.True(vm.HandleSpace());
        Engine(vm, 1, playing: false);
        Assert.True(vm.HandleSpace());
        Assert.Equal(["Pause", "Play"], engine.Calls);
        Assert.True(vm.IsListening);
    }

    [Fact]
    public void Space_InFullScreen_StartsTheSong()
    {
        var vm = Open();
        vm.IsFullScreen = true;
        Assert.True(vm.HandleSpace());
        Assert.Equal("Play", engine.Calls[^1]);
    }

    // --- Revenir au début ----------------------------------------------------------------------

    [Fact]
    public void Restart_WithoutStatistics_GoesBackAtOnce()
    {
        var vm = Open();
        vm.UpdateFrame(5);
        vm.RewindCommand.Execute(null);
        Assert.False(vm.IsAskingRestart);
        Assert.Equal(["Seek 0"], engine.Calls);
    }

    [Fact]
    public void Restart_GoesToTheLoopStart_AndPlaysTheCountInAgain()
    {
        var vm = Open();
        vm.CountIn = true;
        vm.LoopFromBar = 2;
        vm.LoopToBar = 3;
        vm.LoopEnabled = true;
        vm.PlayPauseCommand.Execute(null);
        Engine(vm, 4.5, playing: true);
        vm.UpdateFrame(4.5);
        engine.Calls.Clear();

        vm.RequestRestart();

        // Running, nothing judged: straight back to bar 2, one bar of count-in before it, and on.
        Assert.Equal(["Seek 3", "Seek 0", "Play"], engine.Calls.Where(c => c.StartsWith("Seek") || c == "Play").ToList());
    }

    [Fact]
    public void Restart_WithStatistics_Asks_AndStartsFromZero()
    {
        var vm = Open();
        vm.PlayPauseCommand.Execute(null);
        Engine(vm, 1, playing: true);
        vm.OnEngineEvent(Correct(vm, 0));
        engine.Calls.Clear();

        vm.RequestRestart();
        Assert.True(vm.IsAskingRestart);
        Assert.Equal(["Pause"], engine.Calls); // the song waits for the answer
        Assert.False(vm.HandleSpace() && engine.Calls.Count > 1); // Space does not go past the question

        vm.RestartFromZeroCommand.Execute(null);
        Assert.False(vm.IsAskingRestart);
        Assert.Equal(0, vm.Results.Judged);
        Assert.Equal("Seek -3", engine.Calls[^2]); // it was running: it starts again, count-in first
        Assert.Equal("Play", engine.Calls[^1]);
    }

    [Fact]
    public void Restart_KeepingTheStatistics_GoesOnWithTheSameSession()
    {
        var vm = Open();
        vm.PlayPauseCommand.Execute(null);
        Engine(vm, 1, playing: true);
        vm.OnEngineEvent(Correct(vm, 0));
        vm.OnEngineEvent(Correct(vm, 1));
        Engine(vm, 1, playing: false);
        vm.RequestRestart();
        Assert.True(vm.IsAskingRestart);

        vm.RestartKeepingStatisticsCommand.Execute(null);
        Assert.Equal(2, vm.Results.Judged);
        Assert.Equal("Seek 0", engine.Calls[^1]); // paused before: it stays paused, at the start

        vm.PlayPauseCommand.Execute(null);
        Assert.Equal(2, vm.Results.Judged); // the next run goes on counting
    }

    [Fact]
    public void Restart_Cancelled_MovesNothing()
    {
        var vm = Open();
        vm.PlayPauseCommand.Execute(null);
        Engine(vm, 1, playing: true);
        vm.OnEngineEvent(Correct(vm, 0));
        vm.RequestRestart();
        engine.Calls.Clear();
        vm.CancelRestartCommand.Execute(null);
        Assert.False(vm.IsAskingRestart);
        Assert.Empty(engine.Calls);
        Assert.Equal(1, vm.Results.Judged);
    }

    // --- Keeping the computer awake ---------------------------------------------------------

    [Fact]
    public void KeepAwake_WhileTheSongRunsOnly()
    {
        var vm = Open();
        vm.PlayPauseCommand.Execute(null);
        Engine(vm, -2, playing: true); // the count-in
        Assert.True(keepAwake.Awake);

        vm.PlayPauseCommand.Execute(null);
        Engine(vm, 1, playing: false); // paused: sleep allowed
        Assert.False(keepAwake.Awake);

        vm.PlayPauseCommand.Execute(null);
        Engine(vm, 1, playing: true); // going on
        Assert.True(keepAwake.Awake);

        vm.RequestRestart(); // nothing judged: back to the start without stopping
        Engine(vm, -3, playing: true);
        Assert.True(keepAwake.Awake);
        Assert.Equal([true, false, true], keepAwake.Requests);

        vm.OnSongScreenShown(false); // another screen
        Engine(vm, 1, playing: false);
        Assert.False(keepAwake.Awake);
        vm.OnSongScreenShown(true);

        vm.PlayPauseCommand.Execute(null);
        Engine(vm, 1, playing: true);
        Assert.True(keepAwake.Awake);
        vm.UpdateFrame(vm.Song!.DurationSeconds + 0.5); // the end of the song
        Engine(vm, vm.Song.DurationSeconds + 0.5, playing: false);
        Assert.False(keepAwake.Awake);

        vm.PlayPauseCommand.Execute(null);
        Engine(vm, 0, playing: true);
        vm.OnClosing(); // the app closes
        Assert.False(keepAwake.Awake);
    }

    [Fact]
    public void KeepAwake_WhileListening()
    {
        var vm = Open();
        vm.ToggleListenCommand.Execute(null);
        Engine(vm, 0.5, playing: true);
        Assert.True(keepAwake.Awake);
        vm.ToggleListenCommand.Execute(null);
        Assert.False(keepAwake.Awake);
    }

    [Fact]
    public void TwoScreensAskingToStayAwake_OneGoingIdleNeverLetsTheComputerSleepUnderTheOther()
    {
        var windows = new FakeKeepAwake();
        var shared = new SharedKeepAwake(windows);
        var song = shared.For("song");
        var rhythm = shared.For("rhythm");

        rhythm.Set(true);
        song.Set(false); // the song lends its engine to the rhythm screen
        Assert.True(windows.Awake);

        song.Set(true);
        rhythm.Set(false);
        Assert.True(windows.Awake);

        song.Set(false);
        Assert.False(windows.Awake);
    }
}
