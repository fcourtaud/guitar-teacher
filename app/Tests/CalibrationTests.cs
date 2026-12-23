using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Audio;
using GuitarTeacher.Core.Settings;
using GuitarTeacher.Core.Songs;
using GuitarTeacher.Interop;

namespace GuitarTeacher.Tests;

public class LatencyCalibrationTests
{
    private static readonly double[] Clicks = Enumerable.Range(0, 16).Select(i => 1.0 + 0.6 * i).ToArray();

    [Fact]
    public void Median_IsTheRoundTrip_EvenWithAMissedAndAnExtraStroke()
    {
        var onsets = Clicks.Select((c, i) => c + 0.040 + (i % 3 - 1) * 0.002).ToList();
        onsets.RemoveAt(5);                // a missed click
        onsets.Insert(8, onsets[7] + 0.2); // a stray strum between two clicks
        onsets.Sort();

        var run = LatencyCalibration.Analyse(Clicks, onsets);

        Assert.Equal(15, run.Matched);
        Assert.Equal(0.040, run.Median!.Value, precision: 3);
        Assert.True(run.MeanAbsoluteDeviation < 0.004);
    }

    [Fact]
    public void Verification_MeasuresTheResidualAfterCompensation()
    {
        var onsets = Clicks.Select(c => c + 0.045).ToList();

        var run = LatencyCalibration.Analyse(Clicks, onsets, compensation: 0.040);

        Assert.Equal(16, run.Matched);
        Assert.Equal(0.005, run.MeanAbsoluteDeviation!.Value, precision: 6);
        Assert.Equal(0.005, run.MeanDelay!.Value, precision: 6);
    }

    [Fact]
    public void Verification_SeparatesTheOffsetFromThePlayersSpread()
    {
        // A human plays ±30 ms around the click, centred on it once compensated.
        var onsets = Clicks.Select((c, i) => c + 0.040 + (i % 2 == 0 ? 0.030 : -0.030)).ToList();

        var run = LatencyCalibration.Analyse(Clicks, onsets, compensation: 0.040);

        Assert.Equal(0.0, run.MeanDelay!.Value, precision: 6);
        Assert.Equal(0.030, run.MeanAbsoluteDeviation!.Value, precision: 6);
    }

    [Fact]
    public void NoStroke_GivesNoMedian()
    {
        var run = LatencyCalibration.Analyse(Clicks, []);
        Assert.Equal(0, run.Matched);
        Assert.Null(run.Median);
    }
}

public sealed class CalibrationViewModelTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "gt-tests-" + Guid.NewGuid().ToString("N"));
    private readonly AudioSetupViewModelTests.FakeAudioEngine engine = new();
    private readonly FakeTransportAndMetronome rig = new();

    public void Dispose()
    {
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }

    private (CalibrationViewModel Calibration, AudioSetupViewModel Audio) Create()
    {
        var audio = new AudioSetupViewModel(engine, new SettingsStore(Path.Combine(dir, "settings.json")));
        audio.Start();
        audio.ApplyCommand.Execute(null);
        return (new CalibrationViewModel(rig, rig, audio) { RunLogDirectory = Path.Combine(dir, "calibration") }, audio);
    }

    // Feeds the clicks of a run and a stroke `delay` after each, then the end of the run.
    private static void PlayRun(CalibrationViewModel vm, double delay)
    {
        var clickTimes = CalibrationViewModel.RunBeats().Select(b => b.Time + 0.3).ToList();
        foreach (var t in clickTimes)
        {
            vm.OnEngineEvent(new GtEvent { Type = GtEventType.Click, TimeSeconds = t });
            vm.OnEngineEvent(new GtEvent { Type = GtEventType.Onset, TimeSeconds = t + delay });
        }
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Position, TimeSeconds = clickTimes[^1] + 1 });
    }

    [Fact]
    public void Calibrate_PlaysTheRunMeasuresAndStoresTheLatency()
    {
        var (vm, audio) = Create();
        vm.CalibrateCommand.Execute(null);

        Assert.True(vm.IsRunning);
        Assert.Equal(20, rig.Beats.Count);
        Assert.Contains("Play", rig.Calls);
        Assert.Contains("Tempo 1", rig.Calls);

        PlayRun(vm, delay: 0.037);

        Assert.False(vm.IsRunning);
        Assert.Equal(0.037, audio.CalibratedLatency!.Value, precision: 4);
        Assert.Equal(0.037, engine.Latency, precision: 4);
        Assert.Contains("37 ms", vm.Result);
        Assert.Equal("Pause", rig.Calls[^1]);
        Assert.False(rig.MetronomeOn);
    }

    [Fact]
    public void Calibrate_BorrowsTheTransport_SoASongInWaitModeDoesNotHoldIt()
    {
        var audio = new AudioSetupViewModel(engine, new SettingsStore(Path.Combine(dir, "settings.json")));
        audio.Start();
        audio.ApplyCommand.Execute(null);
        var evaluator = new RecordingEvaluator();
        var vm = new CalibrationViewModel(rig, rig, audio, evaluator) { RunLogDirectory = Path.Combine(dir, "calibration") };
        var lent = new List<bool>();
        vm.EngineLent += lent.Add;

        vm.CalibrateCommand.Execute(null);
        Assert.Equal([true], lent);
        Assert.Equal(0, evaluator.LastCount); // no song note to wait on
        Assert.False(evaluator.WaitMode);

        PlayRun(vm, delay: 0.037);
        Assert.Equal([true, false], lent); // given back to the song
    }

    private sealed class RecordingEvaluator : IEvaluator
    {
        public int LastCount = -1;
        public bool WaitMode = true;
        public void LoadExpected(IReadOnlyList<ExpectedForEngine> events) => LastCount = events.Count;
        public void SetTolerances(float timingMs, float pitchCents) { }
        public void SetWaitMode(bool on) => WaitMode = on;
    }

    [Fact]
    public void Verify_PassesUnder20msOfMeanDeviation()
    {
        var (vm, _) = Create();
        vm.CalibrateCommand.Execute(null);
        PlayRun(vm, delay: 0.040);

        vm.VerifyCommand.Execute(null);
        PlayRun(vm, delay: 0.046);
        Assert.True(vm.Passed);
        Assert.Contains("+6,0 ms", vm.Result);

        vm.VerifyCommand.Execute(null);
        PlayRun(vm, delay: 0.065);
        Assert.False(vm.Passed);
    }

    [Fact]
    public void PlayingAheadOfTheClicks_NeverGoesBelowTheDriverLatency()
    {
        var (vm, audio) = Create();
        vm.CalibrateCommand.Execute(null);
        PlayRun(vm, delay: -0.072);

        Assert.True(audio.IsCalibrationLimited);
        Assert.False(audio.NeedsCalibration);
        Assert.Equal(0.017, engine.Latency, precision: 6); // 8 + 9 ms announced
        Assert.Contains("avant les clics", vm.Status);

        // Checking does not ask to calibrate again and again.
        vm.VerifyCommand.Execute(null);
        PlayRun(vm, delay: -0.072);
        Assert.Null(vm.Passed);
        Assert.Contains("avant les clics", vm.Status);

        // A calibration kept from before the limit is limited too, its measure left in the settings.
        var store = new SettingsStore(Path.Combine(dir, "settings.json"));
        Assert.Equal(-72, store.Load().Audio.LatencyMs.Values.Single(), precision: 1);
        var again = new AudioSetupViewModel(engine, store);
        again.Start();
        Assert.Equal(0.017, again.CalibratedLatency!.Value, precision: 6);
    }

    [Fact]
    public void TooFewStrokes_AreReported()
    {
        var (vm, audio) = Create();
        vm.CalibrateCommand.Execute(null);
        foreach (var b in CalibrationViewModel.RunBeats())
            vm.OnEngineEvent(new GtEvent { Type = GtEventType.Click, TimeSeconds = b.Time });
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Position, TimeSeconds = 100 });

        Assert.False(vm.Passed);
        Assert.Contains("Trop peu", vm.Status);
        Assert.Null(audio.CalibratedLatency);
    }

    private sealed class FakeTransportAndMetronome : ITransport, IMetronome
    {
        public List<string> Calls { get; } = [];
        public IReadOnlyList<BeatTime> Beats { get; private set; } = [];
        public bool MetronomeOn;
        public void Play() => Calls.Add("Play");
        public void Pause() => Calls.Add("Pause");
        public void Seek(double positionSeconds) => Calls.Add(FormattableString.Invariant($"Seek {positionSeconds:0.###}"));
        public void SetTempo(double ratio) => Calls.Add(FormattableString.Invariant($"Tempo {ratio:0.###}"));
        public void SetLoop(double startSeconds, double endSeconds) => Calls.Add("Loop");
        public void SetBeats(IReadOnlyList<BeatTime> beats) => Beats = beats;
        public void SetEnabled(bool on, float gain = 0.5f) => MetronomeOn = on;
    }
}

public class CountInTests
{
    private static readonly string Example = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
        "..", "..", "..", "..", "..", "assets", "tabs", "exemple.tex"));

    [Fact]
    public void Beats_StartWithACountInBarAndFollowTheTempo()
    {
        var song = SongLoader.Load(Example);

        // 4/4 at 80 bpm: count-in beats at -3, -2.25, -1.5, -0.75 s, then the song's beats.
        Assert.Equal([-3.0, -2.25, -1.5, -0.75, 0.0, 0.75], song.Beats.Take(6).Select(b => Math.Round(b.Time, 6)));
        Assert.Equal([true, false, false, false, true, false], song.Beats.Take(6).Select(b => b.Accent));
        // After the change to 100 bpm (bar 4 at 15 s) the beats are 0.6 s apart.
        var bar4 = song.Beats.Where(b => b.Time >= 15.0).Take(3).Select(b => Math.Round(b.Time, 6));
        Assert.Equal([15.0, 15.6, 16.2], bar4);
        Assert.Equal(3.0, song.BarDurationAt(0), precision: 6);
    }
}
