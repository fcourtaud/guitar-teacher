using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Interop;

namespace GuitarTeacher.Tests;

/// <summary>
/// Design of 29/11: what the screens show large, what folds away, the full-screen
/// play mode and the header menu that replaces the tabs.
/// </summary>
public class ScreenLayoutTests
{
    private static SongViewModel OpenSong()
    {
        // Without a transport: no engine is needed to lay the screen out.
        var vm = new SongViewModel();
        Assert.True(vm.Open(Assets.Tab("exemple.tex")), vm.Error);
        return vm;
    }

    [Fact]
    public void Position_IsSplitForTheLargeDisplay_AndKeepsItsOneLineForm()
    {
        var vm = OpenSong();
        vm.UpdateFrame(1.0);

        Assert.Equal("1,0 s / " + vm.Song!.DurationSeconds.ToString("0.0", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")) + " s",
                     vm.PositionMain);
        Assert.Equal($"mesure 1 sur {vm.BarCount}", vm.PositionDetail);
        Assert.Equal(vm.PositionMain + " · mesure 1", vm.PositionText);
    }

    [Fact]
    public void Settings_AreFolded_AndTheirSummaryFollowsTempoAndAccuracy()
    {
        var vm = OpenSong();
        Assert.False(vm.ShowSettings);
        Assert.False(vm.ShowEvents);
        Assert.Equal("Tempo 100 % · Normal (±80 ms, ±30 cents)", vm.SettingsSummary);

        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        vm.TempoPercent = 80;
        vm.Tolerance = GuitarTeacher.Core.Evaluation.ToleranceProfile.Demanding;

        Assert.Equal("Tempo 80 % · Exigeant (±50 ms, ±20 cents)", vm.SettingsSummary);
        Assert.Equal(2, changed.Count(p => p == nameof(SongViewModel.SettingsSummary)));

        vm.ToggleSettingsCommand.Execute(null);
        vm.ToggleEventsCommand.Execute(null);
        Assert.True(vm.ShowSettings);
        Assert.True(vm.ShowEvents);
    }

    [Fact]
    public void PlayWord_HasNoSymbol()
    {
        var vm = OpenSong();
        Assert.Equal("Lecture", vm.PlayWord);
        Assert.Equal("▶ Lecture", vm.PlayLabel);
    }

    [Fact]
    public void FullScreen_NeedsASong_AndTheFretboardCanBeHidden()
    {
        var empty = new SongViewModel();
        empty.ToggleFullScreenCommand.Execute(null);
        Assert.False(empty.IsFullScreen);
        Assert.False(empty.FretboardVisible);

        var vm = OpenSong();
        Assert.True(vm.FretboardVisible);
        vm.ToggleFullScreenCommand.Execute(null);
        Assert.True(vm.IsFullScreen);
        Assert.True(vm.FretboardVisible);

        vm.ToggleFretboardCommand.Execute(null);
        Assert.False(vm.FretboardVisible);

        // Out of full screen the fretboard is always there.
        vm.ToggleFullScreenCommand.Execute(null);
        Assert.False(vm.IsFullScreen);
        Assert.True(vm.FretboardVisible);
    }

    [Fact]
    public void OpenASong_FromTheSongScreen_GoesToTheLibrary()
    {
        var main = new MainWindowViewModel();
        main.Song.OpenLibraryCommand.Execute(null);
        Assert.True(main.IsLibraryScreen);
    }

    [Fact]
    public void Menu_OpensAScreen_AndLeavingTheSongLeavesFullScreen()
    {
        var main = new MainWindowViewModel();
        Assert.Equal("Morceau", main.CurrentScreenName);
        Assert.True(main.IsSongScreen);

        main.SelectScreenCommand.Execute("3");
        Assert.Equal(3, main.SelectedTabIndex);
        Assert.Equal("Historique", main.CurrentScreenName);
        Assert.Equal("HistoryView", main.CurrentViewId);

        // Tuner and audio need the engine (none in the previewer's constructor).
        main.SelectScreenCommand.Execute("1");
        Assert.Equal(3, main.SelectedTabIndex);

        main.SelectScreenCommand.Execute("0");
        Assert.True(main.Song.Open(Assets.Tab("exemple.tex")));
        main.Song.IsFullScreen = true;
        Assert.True(main.IsFullScreen);
        main.SelectScreenCommand.Execute("4");
        Assert.False(main.Song.IsFullScreen);
        Assert.True(main.IsNotFullScreen);
    }

    [Fact]
    public void Tuner_ShowsTheVuMeter_FoldsTheNotes_AndRestsTheNeedle()
    {
        var vm = new TunerViewModel();
        Assert.True(vm.ShowVuMeter);
        Assert.False(vm.ShowBar);
        Assert.True(vm.ShowNotes); // lot 19: the column of recognised notes is shown, and can be folded
        Assert.Equal(TunerViewModel.NeedleRestAngle, vm.NeedleAngle);

        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Pitch, Midi = 45, Cents = 12, TimeSeconds = 1 });
        Assert.Equal(12, vm.NeedleAngle, precision: 6);
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Pitch, Midi = 47, Cents = 80, TimeSeconds = 1.1 });
        Assert.Equal(50, vm.NeedleAngle, precision: 6); // clamped to the scale

        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Level, TimeSeconds = 2 });
        Assert.Equal(TunerViewModel.NeedleRestAngle, vm.NeedleAngle);

        vm.ShowBarViewCommand.Execute(null);
        Assert.True(vm.ShowBar);
        vm.ToggleNotesCommand.Execute(null);
        Assert.False(vm.ShowNotes);
    }
}
