using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Songs;
using GuitarTeacher.Interop;

namespace GuitarTeacher.Tests;

public class SongClockTests
{
    [Fact]
    public void Clock_ExtrapolatesAtTheTempoWhilePlaying()
    {
        var clock = new SongClock();
        clock.Update(position: 10, tempoRatio: 0.5, playing: true, hostNow: 100);

        Assert.Equal(10.5, clock.Position(101), precision: 9);
    }

    [Fact]
    public void Clock_StandsStillWhenPaused()
    {
        var clock = new SongClock();
        clock.Update(10, 1, playing: false, hostNow: 100);
        Assert.Equal(10, clock.Position(105));
    }

    [Fact]
    public void Clock_CorrectsSmallDriftGentlyAndSnapsOnJumps()
    {
        var clock = new SongClock();
        clock.Update(10, 1, true, 100);
        clock.Update(10.02, 1, true, 100); // 20 ms ahead of the prediction: corrected by a fifth
        Assert.Equal(10.004, clock.Position(100), precision: 9);

        clock.Update(3, 1, true, 100); // loop wrap: snap
        Assert.Equal(3, clock.Position(100), precision: 9);
    }
}

public class PlaybackViewModelTests
{
    private static readonly string Example = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
        "..", "..", "..", "..", "..", "assets", "tabs", "exemple.tex"));

    private readonly FakeTransport transport = new();
    private bool audioOpen = true;

    private SongViewModel NewViewModel()
    {
        var vm = new SongViewModel(transport, () => audioOpen);
        Assert.True(vm.Open(Example), vm.Error);
        transport.Calls.Clear();
        return vm;
    }

    [Fact]
    public void Open_PreparesBarsFretboardAndFirstEvent()
    {
        var vm = NewViewModel();

        Assert.Equal(6, vm.BarCount);
        Assert.Equal(1, vm.LoopFromBar);
        Assert.Equal(6, vm.LoopToBar);
        Assert.Equal(12, vm.FretCount);
        Assert.Equal(0, vm.CurrentEventIndex);
        Assert.Equal(40, vm.CurrentNotes![0].Midi);
        Assert.Equal(42, vm.NextNotes![0].Midi);
    }

    [Fact]
    public void Play_NeedsAnOpenAudioDevice()
    {
        audioOpen = false;
        var vm = NewViewModel();
        vm.PlayPauseCommand.Execute(null);

        Assert.Empty(transport.Calls);
        Assert.Contains("Audio", vm.Error);
    }

    [Fact]
    public void PlayPause_FollowsTheEngineState()
    {
        var vm = NewViewModel();
        vm.PlayPauseCommand.Execute(null);
        Assert.Equal(["Seek -3", "Play"], transport.Calls); // one bar of count-in at 80 bpm

        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Position, Midi = 1, PositionSeconds = 1, TempoRatio = 1 });
        Assert.True(vm.IsPlaying);
        Assert.Equal("⏸ Pause", vm.PlayLabel);

        vm.PlayPauseCommand.Execute(null);
        Assert.Equal(["Seek -3", "Play", "Pause"], transport.Calls);
    }

    [Fact]
    public void WithoutCountIn_PlayStartsWhereTheSongIs()
    {
        var vm = NewViewModel();
        vm.CountIn = false;
        vm.PlayPauseCommand.Execute(null);
        Assert.Equal(["Seek 0", "Play"], transport.Calls);
    }

    [Fact]
    public void Tempo_IsSentAsARatio()
    {
        var vm = NewViewModel();
        vm.TempoPercent = 50;
        Assert.Equal(["Tempo 0.5"], transport.Calls);
    }

    [Fact]
    public void Loop_UsesTheFirstPlayOfTheBars_AndBringsTheSongInside()
    {
        var vm = NewViewModel();
        vm.LoopFromBar = 2;
        vm.LoopToBar = 3;
        transport.Calls.Clear();
        vm.LoopEnabled = true;

        Assert.Equal(["Loop 3-9", "Seek 3"], transport.Calls);

        vm.LoopEnabled = false;
        Assert.Equal("Loop 0-0", transport.Calls[^1]);
    }

    [Fact]
    public void Frame_ShowsCurrentAndNextNotesAndTheProgressBetween()
    {
        var vm = NewViewModel();
        vm.UpdateFrame(3.375); // halfway between event 5 (3.0 s) and event 6 (3.75 s)

        Assert.Equal(4, vm.CurrentEventIndex);
        Assert.Equal(47, vm.CurrentNotes![0].Midi);
        Assert.Equal(48, vm.NextNotes![0].Midi);
        Assert.Equal(0.5, vm.NextProgress, precision: 6);
        Assert.Contains("mesure 2", vm.PositionText);
    }

    [Fact]
    public void Song_FindsEventsAndLoopSpans()
    {
        var song = SongLoader.Load(Example);

        Assert.Equal(-1, song.EventIndexAt(-0.1));
        Assert.Equal(0, song.EventIndexAt(0));
        Assert.Equal(10, song.EventIndexAt(8.9)); // inside the rest after event 11
        Assert.Equal(28, song.EventIndexAt(100));
        Assert.Equal((15.0, 19.8), song.LoopSpan(4, 5));
        Assert.Null(song.LoopSpan(5, 4));
    }

    [Fact]
    public void LoopBetweenTwoPoints_RunsFromTheFirstNoteToTheEndOfTheLast_InEitherOrder()
    {
        var vm = NewViewModel();
        var events = vm.Song!.Events;
        int first = 6, last = 9;
        double start = events[first].TimeSeconds;
        double end = events.First(e => e.TimeSeconds > events[last].TimeSeconds + 1e-6).TimeSeconds;

        vm.PickLoopPoint(last); // the end first: the order does not matter
        Assert.Null(vm.PointLoop);
        Assert.Contains("Maj + clic", vm.LoopHint);
        vm.PickLoopPoint(first);

        Assert.Equal((first, last), vm.PointLoop);
        Assert.True(vm.LoopEnabled);
        Assert.Equal("", vm.LoopHint);
        Assert.Equal(FormattableString.Invariant($"Loop {start:0.###}-{end:0.###}"), transport.Calls.Last(c => c.StartsWith("Loop")));
        Assert.Equal(events[first].BarIndex + 1, vm.LoopFromBar);
        Assert.Equal(events[last].BarIndex + 1, vm.LoopToBar);
        Assert.Matches(@"^\d+\.\d → \d+\.\d$", vm.LoopPointsShort);
        Assert.StartsWith($"mesure {events[first].BarIndex + 1}, temps ", vm.LoopPointsText);

        // Rewind goes to the first point, not to the start of its bar.
        transport.Calls.Clear();
        vm.RewindCommand.Execute(null);
        Assert.Equal(FormattableString.Invariant($"Seek {start:0.###}"), transport.Calls[0]);
    }

    [Fact]
    public void ChoosingBars_ReplacesTheLoopBetweenTwoPoints()
    {
        var vm = NewViewModel();
        vm.PickLoopPoint(6);
        vm.PickLoopPoint(9);
        Assert.True(vm.HasPointLoop);

        transport.Calls.Clear();
        vm.LoopFromBar = 1;
        Assert.False(vm.HasPointLoop);
        Assert.Equal(vm.Song!.LoopSpan(1, vm.LoopToBar), vm.ActiveLoop);

        vm.PickLoopPoint(3);
        vm.ClearPointLoopCommand.Execute(null);
        Assert.Equal("", vm.LoopHint);
        Assert.Null(vm.PendingLoopIndex);
    }

    private sealed class FakeTransport : ITransport // invariant culture: "0.5", not "0,5"
    {
        public List<string> Calls { get; } = [];
        public void Play() => Calls.Add("Play");
        public void Pause() => Calls.Add("Pause");
        public void Seek(double positionSeconds) => Calls.Add(FormattableString.Invariant($"Seek {positionSeconds:0.###}"));
        public void SetTempo(double ratio) => Calls.Add(FormattableString.Invariant($"Tempo {ratio:0.###}"));
        public void SetLoop(double startSeconds, double endSeconds) => Calls.Add(FormattableString.Invariant($"Loop {startSeconds:0.###}-{endSeconds:0.###}"));
    }
}
