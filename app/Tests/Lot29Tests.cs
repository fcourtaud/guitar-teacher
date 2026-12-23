using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Evaluation;
using GuitarTeacher.Core.Settings;
using GuitarTeacher.Interop;

namespace GuitarTeacher.Tests;

/// <summary>Lot 29: a player in time is not told late because of a latency nobody measured.</summary>
public sealed class Lot29Tests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "gt-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }

    private static TimingDrift Drift(IEnumerable<double> offsets)
    {
        var drift = new TimingDrift();
        foreach (double o in offsets)
            drift.Add(o > 80 ? FaultKind.Late : o < -80 ? FaultKind.Early : FaultKind.Correct, o);
        return drift;
    }

    [Fact]
    public void Drift_FindsAConstantDelay_NotAnIrregularPlayer()
    {
        Assert.Equal(90, Drift(Enumerable.Range(0, 20).Select(i => 90.0 + (i % 3 - 1) * 15)).ConstantDelayMs!.Value, precision: 6);
        Assert.Null(Drift(Enumerable.Range(0, 20).Select(i => i % 2 == 0 ? 120.0 : -60.0)).ConstantDelayMs);
        Assert.Null(Drift(Enumerable.Repeat(20.0, 20)).ConstantDelayMs);  // a small delay: not worth saying
        Assert.Null(Drift(Enumerable.Repeat(90.0, 15)).ConstantDelayMs);  // too few notes
        Assert.Null(Drift(Enumerable.Repeat(-90.0, 20)).ConstantDelayMs); // early
    }

    [Fact]
    public void Drift_IgnoresMissedWrongAndExtraNotes()
    {
        var drift = new TimingDrift();
        foreach (var kind in new[] { FaultKind.Missed, FaultKind.WrongNote, FaultKind.Extra, FaultKind.IncompleteChord })
            for (int i = 0; i < 20; i++)
                drift.Add(kind, 100);
        Assert.Null(drift.ConstantDelayMs);
    }

    private (SongViewModel Song, AudioSetupViewModel Audio) Create()
    {
        var audio = new AudioSetupViewModel(new AudioSetupViewModelTests.FakeAudioEngine(), new SettingsStore(Path.Combine(dir, "settings.json")));
        audio.Start();
        audio.ApplyCommand.Execute(null);
        var song = new SongViewModel { Audio = audio };
        Assert.True(song.Open(Assets.Tab("exemple.tex")), song.Error);
        return (song, audio);
    }

    private static void PlayLate(SongViewModel song)
    {
        for (int i = 0; i < 20; i++)
            song.OnEngineEvent(new GtEvent { Type = GtEventType.Evaluation, Result = GtResult.Timing, ExpectedId = i, OffsetMs = 95, Midi = 60 });
    }

    [Fact]
    public void SongScreen_AsksForTheCalibration_UntilDone()
    {
        var (song, audio) = Create();
        Assert.True(song.ShowTimingNotice);
        bool asked = false;
        song.CalibrationRequested += () => asked = true;
        song.OpenCalibrationCommand.Execute(null);
        Assert.True(asked);

        audio.SaveLatency(0.030);
        Assert.False(song.ShowTimingNotice);
    }

    [Fact]
    public void SongScreen_TellsAConstantDelay_UntilCalibratedAgain()
    {
        var (song, audio) = Create();
        audio.SaveLatency(0.030);
        PlayLate(song);
        Assert.True(song.ShowTimingNotice);
        Assert.Contains("95 ms", song.TimingNotice);

        audio.SaveLatency(0.125);
        Assert.False(song.ShowTimingNotice);
    }

    [Fact]
    public void WaitMode_SaysNothingAboutTheDelay_AndTheNoticeCanBeDismissed()
    {
        var (song, audio) = Create();
        song.DismissTimingNoticeCommand.Execute(null);
        Assert.False(song.ShowTimingNotice);

        audio.SaveLatency(0.030);
        song.WaitMode = true;
        PlayLate(song);
        Assert.Null(song.ConstantDelayMs);
    }
}
