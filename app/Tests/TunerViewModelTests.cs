using GuitarTeacher.App.Services;
using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Music;
using GuitarTeacher.Interop;

namespace GuitarTeacher.Tests;

public class TunerViewModelTests
{
    [Fact]
    public void Pitch_ShowsNoteCentsAndOpenString()
    {
        var vm = new TunerViewModel();
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Pitch, Midi = 45, Cents = 12, FrequencyHz = 110.8f, TimeSeconds = 1 });

        Assert.True(vm.HasPitch);
        Assert.Equal("A2", vm.NoteName);
        Assert.Equal("La", vm.Solfege);
        Assert.Equal("+12 cents", vm.CentsText);
        Assert.Equal(12 / 50.0 * TunerViewModel.NeedleHalfWidth, vm.NeedleOffset, precision: 6);
        Assert.False(vm.InTune);
        Assert.Equal(1, vm.ClosestString);
        Assert.True(vm.Strings[1].IsActive);
    }

    [Fact]
    public void Display_ClearsWhenThePitchStops()
    {
        var vm = new TunerViewModel();
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Pitch, Midi = 64, Cents = 2, TimeSeconds = 1 });
        Assert.True(vm.InTune);

        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Level, TimeSeconds = 1.2 });
        Assert.True(vm.HasPitch);
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Level, TimeSeconds = 1.5 });
        Assert.False(vm.HasPitch);
        Assert.Equal("—", vm.NoteName);
        Assert.All(vm.Strings, s => Assert.False(s.IsActive));
    }

    [Fact]
    public void NoteOn_IsListedNewestFirst()
    {
        var vm = new TunerViewModel();
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.NoteOn, Midi = 40, TimeSeconds = 0.5 });
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.NoteOn, Midi = 52, TimeSeconds = 1.0 });

        Assert.StartsWith("E3", vm.RecentNotes[0].Detail);
        Assert.StartsWith("E2", vm.RecentNotes[1].Detail);
    }

    [Fact]
    public void RecognisedNotes_SayTheirGap_AndKeepTheLastTen()
    {
        var vm = new TunerViewModel();
        for (int i = 0; i < 12; i++)
            vm.OnEngineEvent(new GtEvent { Type = GtEventType.NoteOn, Midi = 45, Cents = i == 11 ? -9 : 2, TimeSeconds = i });

        Assert.Equal(TunerViewModel.RecentCount, vm.RecentNotes.Count);
        Assert.Equal(("A2", "−9 c", false), (vm.RecentNotes[0].Note, vm.RecentNotes[0].Cents, vm.RecentNotes[0].InTune));
        Assert.Equal(("+2 c", true), (vm.RecentNotes[1].Cents, vm.RecentNotes[1].InTune));
    }

    [Fact]
    public void Strings_KeepTheirStateOnceHeard_AndTheAdviceSaysWhichWayToTurn()
    {
        var vm = new TunerViewModel();
        Assert.Equal(["Corde 6", "Corde 5", "Corde 4", "Corde 3", "Corde 2", "Corde 1"], vm.Strings.Select(s => s.NumberText));
        Assert.All(vm.Strings, s => Assert.Equal("Pas encore jouée", s.StateText));

        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Pitch, Midi = 40, Cents = -2, TimeSeconds = 1 }); // E2, in tune
        Assert.Equal("Juste, passe à la corde suivante", vm.Verdict);
        Assert.Equal("Juste", vm.Strings[0].StateText);

        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Pitch, Midi = 45, Cents = 18, TimeSeconds = 2 }); // A2, a bit high
        Assert.Equal("Un peu trop haut : desserre doucement", vm.Verdict);
        Assert.Equal("Trop haut, desserre", vm.Strings[1].StateText);
        Assert.True(vm.Strings[1].IsOff);

        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Pitch, Midi = 50, Cents = -31, TimeSeconds = 3 }); // D3, low
        Assert.Equal("Trop bas : serre", vm.Verdict);
        Assert.Equal("Trop bas, serre", vm.Strings[2].StateText);

        // The display clears, the strings keep what was heard.
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Level, TimeSeconds = 4 });
        Assert.Equal("", vm.Verdict);
        Assert.True(vm.Strings[0].IsInTune);
        Assert.False(vm.Strings[3].IsHeard);

        // A new tuning starts unheard.
        vm.SelectedTuning = vm.Choices[1];
        Assert.All(vm.Strings, s => Assert.False(s.IsHeard));
    }

    [Theory]
    [InlineData(4.9, "Juste, passe à la corde suivante")]
    [InlineData(-12, "Un peu trop bas : serre doucement")]
    [InlineData(35, "Trop haut : desserre")]
    public void Verdict_TightensWhatIsLow_AndLoosensWhatIsHigh(double cents, string verdict) =>
        Assert.Equal(verdict, TunerViewModel.VerdictFor(cents));
}

public class NoteNamesTests
{
    [Theory]
    [InlineData(40, "E2", "Mi")]
    [InlineData(69, "A4", "La")]
    [InlineData(61, "C#4", "Do#")]
    [InlineData(88, "E6", "Mi")]
    public void Names(int midi, string name, string solfege)
    {
        Assert.Equal(name, NoteNames.Name(midi));
        Assert.Equal(solfege, NoteNames.Solfege(midi));
    }

    [Fact]
    public void ClosestString_PicksTheNearestOpenString() =>
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, StandardTuning.OpenStrings.Select(m => StandardTuning.ClosestString(m)));
}

public class CommandLineOptionsTests
{
    [Fact]
    public void Parse_ReadsTabAndSimulatedInput()
    {
        var options = CommandLineOptions.Parse(["--tab", "Tuner", "--simulate-input", "a b.wav", "--open-song", "x.gp"]);
        Assert.Equal("tuner", options.Tab);
        Assert.Equal("a b.wav", options.SimulateInput);
        Assert.Equal("x.gp", options.OpenSong);
        Assert.Equal(new CommandLineOptions(null, null), CommandLineOptions.Parse([]));
    }
}

public class TunerTuningTests
{
    [Fact]
    public void DropD_ShowsItsStrings_AndSaysToTuneTheLowStringDown()
    {
        var vm = new TunerViewModel();
        Assert.Equal("E2", vm.Strings[0].Name);
        vm.SelectedTuning = vm.Choices.Single(c => c.Name == "drop D");
        Assert.Equal(["D2", "A2", "D3", "G3", "B3", "E4"], vm.Strings.Select(s => s.Name));
        Assert.Equal("Drop D · D A D G B E", vm.SelectedTuning.Label);

        // The low string still at E2: string 6, one tone down; not "in tune".
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Pitch, Midi = 40, Cents = 1, TimeSeconds = 1 });
        Assert.Equal(0, vm.ClosestString);
        Assert.Equal("Corde 6 (D2) : descendre d'un ton", vm.StringHint);
        Assert.False(vm.InTune);

        // Down to D2.
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Pitch, Midi = 38, Cents = -2, TimeSeconds = 1.1 });
        Assert.Equal("", vm.StringHint);
        Assert.True(vm.InTune);
        Assert.True(vm.Strings[0].IsActive);
    }

    [Fact]
    public void TheDropTunings_AreOffered_AndTheChoiceIsKept()
    {
        var path = Path.Combine(Path.GetTempPath(), $"gt-tuner-{Guid.NewGuid():N}.json");
        try
        {
            var vm = new TunerViewModel(new GuitarTeacher.Core.Settings.SettingsStore(path));
            Assert.Contains(vm.Choices, c => c.Name == "drop C#");
            Assert.Contains(vm.Choices, c => c.Name == "drop C");
            Assert.Contains(vm.Choices, c => c.Name == "drop B");
            vm.SelectedTuning = vm.Choices.Single(c => c.Name == "drop C");
            Assert.Equal("C2", vm.Strings[0].Name);

            var again = new TunerViewModel(new GuitarTeacher.Core.Settings.SettingsStore(path));
            Assert.Equal("drop C", again.SelectedTuning.Name);
        }
        finally
        {
            File.Delete(path);
        }
    }
}

public class TunerLowestFrequencyTests
{
    [Theory]
    [InlineData("standard", 70.0)]
    [InlineData("drop D", 69.3)]
    [InlineData("drop C", 61.7)]
    [InlineData("drop B", 58.3)]
    public void TheDetectorGoesLowerOnlyForLowTunings(string name, double hz)
    {
        var vm = new TunerViewModel();
        Assert.Equal(hz, TunerViewModel.LowestFrequency(vm.Choices.Single(c => c.Name == name)), precision: 1);
    }
}

public class SongTuningTests
{
    private static string DropSong()
    {
        var path = Path.Combine(Path.GetTempPath(), $"gt-drop-{Guid.NewGuid():N}.tex");
        File.WriteAllText(path, """
            \title "Drop"
            \tuning (d#4 a#3 f#3 c#3 g#2 c#2)
            :4 0.6 3.6 0.5 2.5 |
            """);
        return path;
    }

    private static void Play(SongViewModel song, int midi, float cents, int readings = TuningCheck.ReadingsNeeded)
    {
        for (int i = 0; i < readings; i++)
            song.OnEngineEvent(new GtEvent { Type = GtEventType.Pitch, Midi = midi, Cents = cents });
    }

    [Fact]
    public void OpeningASong_ChecksTheStringsFromTheLowest_AndInTuneSetsTheTuner()
    {
        var path = DropSong();
        try
        {
            var tuner = new TunerViewModel();
            var main = new MainWindowViewModel("test", null, tuner, new SongViewModel(isAudioOpen: () => true));
            Assert.True(main.Song.Open(path), main.Song.Error);
            Assert.True(main.Song.IsCheckingTuning);
            Assert.Equal(["C#2", "G#2", "C#3", "F#3", "A#3", "D#4"], main.Song.CheckStrings.Select(c => c.Name));
            Assert.Equal("Avant de jouer, l'accordage du morceau (drop C#) : joue la corde 6 à vide (C#2) et laisse-la sonner.", main.Song.TuningCheckText);
            Assert.True(main.Song.CheckStrings[0].IsCurrent);

            foreach (int midi in new[] { 37, 44, 49, 54, 58, 63 })
                Play(main.Song, midi, 4);
            Assert.False(main.Song.IsCheckingTuning);
            Assert.Equal("drop C#", tuner.SelectedTuning.Name);
            Assert.True(main.IsSongScreen);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Playing_WaitsForTheTuningCheck_UntilItIsDoneOrSkipped()
    {
        var path = DropSong();
        try
        {
            var song = new SongViewModel(isAudioOpen: () => true);
            Assert.True(song.Open(path), song.Error);

            song.StartPlayingCommand.Execute(null);
            Assert.False(song.IsFullScreen); // the banner stays in view: tune first
            Assert.True(song.IsCheckingTuning);

            song.SkipTuningCheckCommand.Execute(null);
            song.StartPlayingCommand.Execute(null);
            Assert.True(song.IsFullScreen);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TheAudioOpeningAfterTheSong_StartsTheCheck_OnlyOnce()
    {
        var path = DropSong();
        try
        {
            bool open = false;
            var song = new SongViewModel(isAudioOpen: () => open);
            Assert.True(song.Open(path), song.Error);
            Assert.False(song.IsCheckingTuning); // no interface yet: nothing to listen to

            open = true;
            song.OnAudioOpened();
            Assert.True(song.IsCheckingTuning);

            song.SkipTuningCheckCommand.Execute(null);
            song.OnAudioOpened(); // the interface reopened (new settings): not asked again for this song
            Assert.False(song.IsCheckingTuning);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void AStringOutOfTune_OpensTheTunerOnTheSongTuning_AndCanBeCheckedAgain()
    {
        var path = DropSong();
        try
        {
            var tuner = new TunerViewModel();
            var main = new MainWindowViewModel("test", null, tuner, new SongViewModel(isAudioOpen: () => true));
            Assert.True(main.Song.Open(path), main.Song.Error);
            Play(main.Song, 37, 40); // the low string 40 cents sharp

            Assert.True(main.Song.TuningCheckFailed);
            Assert.True(main.Song.CheckStrings[0].IsFaulty);
            Assert.Equal("Corde 6 (C#2) trop haute de 40 cents : accorde-la, puis « Revérifier ».", main.Song.TuningCheckText);
            Assert.True(main.IsTunerScreen);
            Assert.Equal("drop C#", tuner.SelectedTuning.Name);

            main.Song.RecheckTuningCommand.Execute(null);
            Assert.False(main.Song.TuningCheckFailed);
            Assert.True(main.Song.CheckStrings[0].IsCurrent);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void WithoutAudio_NoCheck()
    {
        var path = DropSong();
        try
        {
            var main = new MainWindowViewModel("test", null, new TunerViewModel());
            Assert.True(main.Song.Open(path), main.Song.Error);
            Assert.False(main.Song.IsCheckingTuning);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void AnUnusualTuning_IsAddedToTheChoices_NamedByItsNotes()
    {
        var tuner = new TunerViewModel();
        var choice = tuner.Choice([64, 59, 55, 50, 43, 36]);
        Assert.Equal("E4 B3 G3 D3 G2 C2", choice.Name);
        Assert.Contains(choice, tuner.Choices);
        Assert.Same(choice, tuner.Choice([64, 59, 55, 50, 43, 36]));
    }
}
