using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Settings;
using GuitarTeacher.Core.Songs;
using GuitarTeacher.Interop;

namespace GuitarTeacher.Tests;

/// <summary>« Sans capo »: a song written with a capo, played without it.</summary>
public sealed class CapoTests : IDisposable
{
    // Capo on fret 1: the low E string's fret 3 sounds G#2 (44), and G2 (43) without the capo.
    private const string WithCapo = "\\title \"Capo\" \\capo 1 . :4 3.6 0.5 | 2.4 0.3 |";

    private readonly string folder = Path.Combine(Path.GetTempPath(), $"gt-capo-{Guid.NewGuid():N}");
    private readonly FakeEvaluator evaluator = new();

    public CapoTests() => Directory.CreateDirectory(folder);

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private string Tab(string text, string name = "capo.tex")
    {
        var path = Path.Combine(folder, name);
        File.WriteAllText(path, text);
        return path;
    }

    private SongViewModel NewSong(string? settings = null) =>
        new(new NullTransport(), () => true, null, evaluator) { PracticeStore = new SettingsStore(settings ?? Path.Combine(folder, "settings.json")) };

    [Fact]
    public void TheCapo_IsInThePitches_AndWithoutCapoLowersThem()
    {
        var song = SongLoader.Load(Tab(WithCapo));
        Assert.Equal(1, song.Capo);
        Assert.Equal(44, song.Events[0].Notes[0].Midi);

        var without = song.WithoutCapo();
        Assert.True(without.CapoIgnored);
        Assert.Equal(43, without.Events[0].Notes[0].Midi);
        Assert.Equal(3, without.Events[0].Notes[0].Fret); // same string and fret
        Assert.Equal(6, without.Events[0].Notes[0].String);
        Assert.Same(without, without.WithoutCapo());
    }

    [Fact]
    public void WithoutCapo_LeavesASongWithoutCapoAlone()
    {
        var song = SongLoader.Load(Tab("\\title \"Sans\" . :4 3.6 |"));
        Assert.Equal(0, song.Capo);
        Assert.Same(song, song.WithoutCapo());
    }

    [Fact]
    public void TheOption_IsOfferedOnlyForASongWithACapo()
    {
        var vm = NewSong();
        Assert.True(vm.Open(Tab("\\title \"Sans\" . :4 3.6 |", "sans.tex")), vm.Error);
        Assert.False(vm.HasCapo);

        Assert.True(vm.Open(Tab(WithCapo)), vm.Error);
        Assert.True(vm.HasCapo);
        Assert.Equal("capo en case 1", vm.CapoText);
    }

    [Fact]
    public void Ticking_SendsTheLowerNotes_AndUnticking_TheWrittenOnes()
    {
        var vm = NewSong();
        Assert.True(vm.Open(Tab(WithCapo)), vm.Error);
        Assert.Equal([44], evaluator.Loaded[0].Midi);

        vm.WithoutCapo = true;
        Assert.Equal([43], evaluator.Loaded[0].Midi);
        Assert.Equal(43, vm.Song!.Events[0].Notes[0].Midi);
        Assert.Equal("le morceau sonne un demi-ton plus bas", vm.CapoText);
        Assert.EndsWith("· sans capo", vm.SettingsSummary);

        vm.WithoutCapo = false;
        Assert.Equal([44], evaluator.Loaded[0].Midi);
    }

    [Fact]
    public void TheOption_IsKept_AndAppliedToTheNextSongOpened()
    {
        var settings = Path.Combine(folder, "kept.json");
        NewSong(settings).WithoutCapo = true;

        var next = NewSong(settings);
        Assert.True(next.WithoutCapo);
        Assert.True(next.Open(Tab(WithCapo)), next.Error);
        Assert.Equal([43], evaluator.Loaded[0].Midi);
    }

    private sealed class FakeEvaluator : IEvaluator
    {
        public IReadOnlyList<ExpectedForEngine> Loaded { get; private set; } = [];
        public void LoadExpected(IReadOnlyList<ExpectedForEngine> events) => Loaded = events;
        public void SetTolerances(float timingMs, float pitchCents) { }
        public void SetWaitMode(bool on) { }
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
