using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Interop;

namespace GuitarTeacher.Tests;

/// <summary>« Jouer accompagné » (formerly « Entendre la partition »): the engine plays the song itself, at the chosen tempo.</summary>
public class GuideTests
{
    private sealed class FakeEngine : ITransport, IMetronome
    {
        public List<string> Guide { get; } = [];
        public void Play() { }
        public void Pause() { }
        public void Seek(double positionSeconds) { }
        public void SetTempo(double ratio) { }
        public void SetLoop(double startSeconds, double endSeconds) { }
        public void SetBeats(IReadOnlyList<BeatTime> beats) { }
        public void SetEnabled(bool on, float gain = 0.5f) { }
        public void SetGuide(bool on, float gain = 0.6f) => Guide.Add(FormattableString.Invariant($"{on} {gain:0.##}"));
    }

    [Fact]
    public void Guide_IsOffByDefault_AndFollowsItsSwitchAndVolume()
    {
        var engine = new FakeEngine();
        var vm = new SongViewModel(engine, () => true, engine);
        Assert.False(vm.GuideOn);
        Assert.Equal(80, vm.GuideVolume); // lot 26: 8 dB under the guitar

        vm.GuideOn = true;
        vm.GuideVolume = 100; // the guitar's level
        vm.GuideVolume = 75; // 10 dB under
        vm.GuideVolume = 0; // off: no sound at all
        Assert.Equal(["True 0.4", "True 1", "True 0.32", "False 0"], engine.Guide);
    }

    [Fact]
    public void Play_SendsTheGuideAgain()
    {
        // The calibration silences the guide: each play sets it back as the user chose.
        var engine = new FakeEngine();
        var vm = new SongViewModel(engine, () => true, engine);
        Assert.True(vm.Open(Assets.Tab("exemple.tex")), vm.Error);
        vm.GuideOn = true;
        engine.Guide.Clear();

        vm.PlayPauseCommand.Execute(null);
        Assert.Equal(["True 0.4"], engine.Guide);
    }
}
