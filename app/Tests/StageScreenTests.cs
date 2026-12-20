using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Evaluation;
using GuitarTeacher.Interop;

namespace GuitarTeacher.Tests;

/// <summary>
/// Lot 18 ("stage" design): the song screen before / after a session and its full-screen play mode,
/// as the view model gives them (header, settings, what the app heard in words, latest verdicts).
/// </summary>
public class StageScreenTests
{
    private static SongViewModel Open(string tab = "exemple.tex")
    {
        var vm = new SongViewModel();
        Assert.True(vm.Open(Assets.Tab(tab)), vm.Error);
        return vm;
    }

    private static GtEvent Evaluation(int id, GtResult result, float offsetMs = 0, int played = -1) => new()
    {
        Type = GtEventType.Evaluation, ExpectedId = id, Result = result, OffsetMs = offsetMs, Midi = played,
    };

    [Fact]
    public void Header_ShowsTheTitleAlone_AndItsFactsAsChips()
    {
        var vm = Open();
        Assert.Equal(vm.Song!.Title, vm.SongName);
        Assert.Contains(vm.HeaderChips, c => c.Contains("bpm") && c.Contains("mesures"));
        Assert.True(vm.HeaderChips.Count >= 2); // and the tuning
    }

    [Fact]
    public void PlayButton_NamesTheLoop()
    {
        var vm = Open();
        Assert.Equal("Jouer", vm.PlayButtonText);
        vm.LoopFromBar = 1;
        vm.LoopToBar = 2;
        vm.LoopEnabled = true;
        Assert.Equal("Jouer, mesures 1 à 2", vm.PlayButtonText);
        vm.LoopToBar = 1;
        Assert.Equal("Jouer la mesure 1", vm.PlayButtonText);
    }

    [Fact]
    public void Play_GoesFullScreen_WithTheFretboardBand()
    {
        var vm = Open();
        Assert.False(vm.PlayFretboardVisible); // before / after: no fretboard band
        vm.StartPlayingCommand.Execute(null);
        Assert.True(vm.IsFullScreen);
        Assert.True(vm.PlayFretboardVisible);
        vm.ToggleFretboardCommand.Execute(null);
        Assert.False(vm.PlayFretboardVisible);
    }

    [Fact]
    public void Tempo_StepsByFive_WithinItsBounds()
    {
        var vm = Open();
        vm.TempoPercent = 145;
        vm.TempoUpCommand.Execute(null);
        vm.TempoUpCommand.Execute(null);
        Assert.Equal(150, vm.TempoPercent);
        vm.TempoPercent = 45;
        vm.TempoDownCommand.Execute(null);
        vm.TempoDownCommand.Execute(null);
        Assert.Equal(40, vm.TempoPercent);
    }

    [Fact]
    public void Accuracy_IsChosenFromSegments_AndExplained()
    {
        var vm = Open();
        vm.SetToleranceCommand.Execute("Demanding");
        Assert.True(vm.IsDemanding);
        Assert.False(vm.IsBeginner);
        Assert.Equal("À temps à ±50 ms, juste à ±20 cents", vm.ToleranceHint);
    }

    [Fact]
    public void WhatTheAppHeard_IsCountedAndSaidInWords()
    {
        var vm = Open("accords.tex");
        Assert.False(vm.HasResults);
        var chord = vm.Song!.Events[0];
        // The engine's field is the mask of the expected notes not heard: the second lowest here.
        vm.OnEngineEvent(Evaluation(chord.Id, GtResult.IncompleteChord, 0, 1 << 1));
        vm.OnEngineEvent(Evaluation(vm.Song.Events[1].Id, GtResult.Correct, 70));

        Assert.True(vm.HasResults);
        Assert.Equal(1, vm.CorrectCount);
        Assert.Equal(1, vm.IncompleteCount);
        var silent = chord.Notes.OrderBy(n => n.Midi).ElementAt(1);
        var remark = Assert.Single(vm.Remarks);
        Assert.Equal($"Mesure 1 : corde {silent.String} ({GuitarTeacher.Core.Music.NoteNames.Name(silent.Midi)}) non entendue", remark.Text);
        Assert.True(remark.IsBad);

        // Full screen: the latest first, a right note out of time in amber.
        Assert.Equal(2, vm.RecentVerdicts.Count);
        Assert.EndsWith("juste, 70 ms en retard", vm.RecentVerdicts[0].Text);
        Assert.True(vm.RecentVerdicts[0].IsTiming);
    }

    [Fact]
    public void LatestVerdicts_KeepThree_AndAreClearedWithTheResults()
    {
        var vm = Open();
        for (int i = 0; i < 5; i++)
            vm.OnEngineEvent(Evaluation(vm.Song!.Events[i].Id, GtResult.Correct));
        Assert.Equal(3, vm.RecentVerdicts.Count);
        vm.RewindCommand.Execute(null);
        vm.RestartFromZeroCommand.Execute(null);
        Assert.Empty(vm.RecentVerdicts);
        Assert.False(vm.HasResults);
    }

    [Fact]
    public void NowAndNext_DescribeTheNotes()
    {
        var vm = Open();
        vm.UpdateFrame(vm.Song!.Events[0].TimeSeconds + 1e-4);
        Assert.False(string.IsNullOrEmpty(vm.NowText));
        Assert.False(string.IsNullOrEmpty(vm.NextText));
    }

    private static GuitarTeacher.Core.Songs.ExpectedEvent At(GuitarTeacher.Core.Songs.Technique technique, params (int String, int Fret, int Midi)[] notes) =>
        new(0, 0, 0.5, notes.Select(n => new GuitarTeacher.Core.Songs.ExpectedNote(n.String, n.Fret, n.Midi)).ToList(), technique, 0, 0);

    [Fact]
    public void NowNext_SaysWhereToPlay_AndHowTheLegatoGoes()
    {
        var open = At(GuitarTeacher.Core.Songs.Technique.None, (3, 0, 55));
        var up = At(GuitarTeacher.Core.Songs.Technique.HammerPull, (3, 2, 57));
        var down = At(GuitarTeacher.Core.Songs.Technique.HammerPull, (3, 0, 55));

        Assert.Equal("G3 · corde 3 à vide", SongViewModel.Describe(open, null));
        Assert.Equal("A3 · corde 3 case 2 · hammer-on (sans repiquer)", SongViewModel.Describe(up, open));
        Assert.Equal("G3 · corde 3 à vide · pull-off (sans repiquer)", SongViewModel.Describe(down, up));
    }

    [Fact]
    public void NowNext_NamesTwoNotes_ThenAChordShapeFromTheLowString()
    {
        var dyad = At(GuitarTeacher.Core.Songs.Technique.None, (4, 0, 50), (5, 0, 45));
        var chord = At(GuitarTeacher.Core.Songs.Technique.None, (1, 0, 64), (2, 1, 60), (3, 0, 55), (4, 2, 52), (5, 3, 48));

        Assert.Equal("A2 + D3 · corde 5 à vide, corde 4 à vide", SongViewModel.Describe(dyad, null));
        Assert.Equal("Accord x32010 (de la corde grave à l'aiguë)", SongViewModel.Describe(chord, null));
    }
}
