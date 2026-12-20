using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Evaluation;
using GuitarTeacher.Core.Settings;

namespace GuitarTeacher.Tests;

public class PracticeSettingsTests
{
    [Fact]
    public void ThePlayingSettings_AreKept_ForTheNextSession()
    {
        var path = Path.Combine(Path.GetTempPath(), $"gt-practice-{Guid.NewGuid():N}.json");
        try
        {
            var song = new SongViewModel { PracticeStore = new SettingsStore(path) };
            Assert.Equal(100, song.TempoPercent); // defaults on a first run
            song.TempoPercent = 70;
            song.Tolerance = ToleranceProfile.Beginner;
            song.MetronomeOn = false;
            song.CountIn = false;
            song.WaitMode = true;
            song.GuideOn = true;
            song.GuideVolume = 35;
            song.ShowFretboard = false;
            song.ListenWithMetronome = true;

            var next = new SongViewModel { PracticeStore = new SettingsStore(path) };
            Assert.Equal(70, next.TempoPercent);
            Assert.Equal(ToleranceProfile.Beginner, next.Tolerance);
            Assert.False(next.MetronomeOn);
            Assert.False(next.CountIn);
            Assert.True(next.WaitMode);
            Assert.True(next.GuideOn);
            Assert.Equal(35, next.GuideVolume);
            Assert.False(next.ShowFretboard);
            Assert.True(next.ListenWithMetronome);
            Assert.Equal("standard", new SettingsStore(path).Load().Tuner.Tuning); // the rest of the settings untouched
        }
        finally
        {
            File.Delete(path);
        }
    }
}
