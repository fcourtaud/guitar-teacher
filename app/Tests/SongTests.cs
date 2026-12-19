using GuitarTeacher.Core.Songs;

namespace GuitarTeacher.Tests;

public class SongTests
{
    private static readonly string Tabs = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "assets", "tabs"));

    private static Song Example(string extension) => SongLoader.Load(Path.Combine(Tabs, "exemple" + extension));

    [Fact]
    public void AlphaTex_GivesTitleTempoAndEvents()
    {
        var song = Example(".tex");

        Assert.Equal("Exercice de démonstration", song.Title);
        Assert.Equal("Guitar Teacher", song.Artist);
        Assert.Equal(80, song.InitialTempo);
        Assert.Equal(29, song.Events.Count);
        Assert.Equal(22.2, song.DurationSeconds, precision: 6);
        Assert.Equal(Enumerable.Range(0, 29), song.Events.Select(e => e.Id));
    }

    [Fact]
    public void Events_UseGuitarStringNumbersAndMidiPitches()
    {
        var first = Example(".tex").Events[0];

        Assert.Equal(0, first.TimeSeconds);
        Assert.Equal(0.75, first.DurationSeconds, precision: 6); // a quarter at 80 bpm
        Assert.Equal(new ExpectedNote(String: 6, Fret: 0, Midi: 40), Assert.Single(first.Notes));
    }

    [Fact]
    public void Repeats_AreUnfoldedInPlayingOrder()
    {
        var events = Example(".tex").Events;

        // Bars 1 and 2 are played twice: the second pass starts at 9 s (after a quarter rest).
        Assert.Equal([0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 1, 1, 1, 1, 2, 2, 2, 3], events.Take(19).Select(e => e.BarIndex));
        Assert.Equal(9.0, events[11].TimeSeconds, precision: 6);
        Assert.Equal(events[4].Notes, events[11].Notes);
    }

    [Fact]
    public void TempoChanges_ChangeTheTiming()
    {
        var events = Example(".tex").Events;

        Assert.Equal(15.0, events[18].TimeSeconds, precision: 6);
        Assert.Equal(0.3, events[18].DurationSeconds, precision: 6); // an eighth at 100 bpm
    }

    [Fact]
    public void ChordsRestsAndTies()
    {
        var events = Example(".tex").Events;

        Assert.Equal([52, 55], events[8].Notes.Select(n => n.Midi)); // chord, low to high
        Assert.DoesNotContain(events, e => e.TimeSeconds is > 7.5 and < 9.0); // the rest after the hammer-on
        Assert.Equal(17.4, events[24].TimeSeconds, precision: 6);
        Assert.Equal(19.8, events[25].TimeSeconds, precision: 6); // the tied half note adds no event
    }

    [Fact]
    public void Techniques_AreFlagged()
    {
        var events = Example(".tex").Events;

        Assert.Equal(Technique.HammerPull, events[10].Techniques);
        Assert.True(events[10].IsLegato);
        Assert.Equal(Technique.Slide, events[23].Techniques);
        Assert.Equal(Technique.PalmMute, events[25].Techniques);
        Assert.Equal(Technique.Bend, events[28].Techniques);
        Assert.False(events[0].IsLegato);
    }

    [Fact]
    public void GuitarPro_GivesTheSameEventsAsTheAlphaTexSource()
    {
        var tex = Example(".tex");
        var gp = Example(".gp");

        Assert.Equal(tex.Title, gp.Title);
        Assert.Equal(tex.Events.Count, gp.Events.Count);
        for (int i = 0; i < tex.Events.Count; i++)
        {
            Assert.Equal(tex.Events[i].TimeSeconds, gp.Events[i].TimeSeconds, precision: 6);
            Assert.Equal(tex.Events[i].Notes, gp.Events[i].Notes);
            Assert.Equal(tex.Events[i].Techniques, gp.Events[i].Techniques);
        }
    }

    [Fact]
    public void UnreadableFile_GivesAClearError()
    {
        var path = Path.Combine(Path.GetTempPath(), $"gt-{Guid.NewGuid():N}.gp");
        File.WriteAllBytes(path, [1, 2, 3, 4]);
        try
        {
            Assert.Throws<SongLoadException>(() => SongLoader.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
