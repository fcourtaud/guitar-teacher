using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Evaluation;
using GuitarTeacher.Core.Songs;
using GuitarTeacher.Interop;

namespace GuitarTeacher.Tests;

public class ChordTests
{
    private static string Asset(params string[] parts) => Path.GetFullPath(Path.Combine(
        [AppContext.BaseDirectory, "..", "..", "..", "..", "..", "assets", .. parts]));

    [Fact]
    public void ChordSong_MatchesTheTestAudio()
    {
        var song = SongLoader.Load(Asset("tabs", "accords.tex"));
        var lines = File.ReadAllLines(Asset("test-audio", "synth", "open_chords.chords.csv")).Skip(1)
            .Select(l => l.Split(',')).ToList();

        Assert.Equal(12, song.Events.Count);
        for (int i = 0; i < 12; i++)
        {
            Assert.Equal(lines[i][3].Split(' ').Select(int.Parse), song.Events[i].Notes.Select(n => n.Midi));
            // The WAV starts after the count-in bar (4 s at 60 bpm).
            Assert.Equal(double.Parse(lines[i][2], System.Globalization.CultureInfo.InvariantCulture) - 4.0,
                         song.Events[i].TimeSeconds, precision: 6);
        }
    }

    [Fact]
    public void IncompleteChord_ShowsTheMissingStrings()
    {
        var vm = new SongViewModel(null, () => true);
        Assert.True(vm.Open(Asset("tabs", "accords.tex")), vm.Error);

        // E major (E2 B2 E3 G#3 B3 E4) without G#3: bit 3 of the mask.
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Evaluation, ExpectedId = 0, Result = GtResult.IncompleteChord, Midi = 1 << 3 });

        Assert.Equal(FaultKind.IncompleteChord, vm.LastFeedback!.Kind);
        var missing = Assert.Single(vm.LastFeedback.Missing);
        Assert.Equal(new ExpectedNote(3, 1, 56), missing);
        Assert.Null(vm.LastFeedback.Played);
        Assert.Contains("accords incomplets 1", vm.ScoreText);
    }

    [Fact]
    public void CompleteChord_HasNothingMissing()
    {
        var vm = new SongViewModel(null, () => true);
        Assert.True(vm.Open(Asset("tabs", "accords.tex")), vm.Error);
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Evaluation, ExpectedId = 1, Result = GtResult.Correct, Midi = 0 });

        Assert.Equal(FaultKind.Correct, vm.LastFeedback!.Kind);
        Assert.Empty(vm.LastFeedback.Missing);
    }
}
