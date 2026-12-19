using GuitarTeacher.Core.Editing;

namespace GuitarTeacher.Tests;

/// <summary>Lot 12: chord diagrams and tablature settings, changed like the bars (undoable, checked).</summary>
public class TabHeaderTests
{
    private const string Tab = """
        \title "Grille"
        \artist "Moi"
        \capo 1
        \chord ("Em" 7 8 9 9 7 x) {firstfret 7}
        \chord ("G" 3 3 0 0 2 3)
        \ts 4 4 \tempo 73 :2 (0.1 0.2 0.3 2.4 2.5 0.6){ch "Em"} (3.1 3.2 0.3 0.4 2.5 3.6){ch "G"} |
        :1 (0.1 0.2 0.3 2.4 2.5 0.6)
        """;

    [Fact]
    public void Chords_AreListed_FromString1_WithTheirFirstFret()
    {
        var chords = TabDocument.Load(Tab).Info().Chords;
        Assert.Equal(["Em", "G"], chords.Select(c => c.Name));
        Assert.Equal("7 8 9 9 7 x", chords[0].Frets);
        Assert.Equal(7, chords[0].FirstFret);
        Assert.Equal(1, chords[1].FirstFret);
        Assert.True(chords.All(c => c.Used));
    }

    [Fact]
    public void SetChord_ChangesTheDiagram_AndShowsTheHeaderBeforeAndAfter()
    {
        var result = TabHeader.SetChord(Tab, "Em", "0 0 0 2 2 0", null);

        var em = TabDocument.Load(result.Text).Info().Chords.Single(c => c.Name == "Em");
        Assert.Equal("0 0 0 2 2 0", em.Frets);
        Assert.Equal(1, em.FirstFret);
        Assert.Contains("7 8 9 9 7 x (schéma à partir de la case 7) → 0 0 0 2 2 0", result.Summary);
        Assert.Contains("""- \chord ("Em" 7 8 9 9 7 x) {firstfret 7}""", result.Diff);
        Assert.Contains("""+ \chord ("Em" 0 0 0 2 2 0)""", result.Diff);
        Assert.Empty(result.Changes); // no bar touched
    }

    [Fact]
    public void SetChord_AddsANewChord_AndSaysItIsNotOnABeatYet()
    {
        var result = TabHeader.SetChord(Tab, "A", "0 2 2 2 0 x", null);
        var chords = TabDocument.Load(result.Text).Info().Chords;
        Assert.Equal(["Em", "G", "A"], chords.Select(c => c.Name));
        Assert.False(chords[2].Used);
        Assert.Contains("{ch \"A\"}", result.Summary);

        // High up the neck, the diagram starts at the lowest fret.
        var barre = TabHeader.SetChord(Tab, "Bm", "7 7 7 9 9 7", null);
        Assert.Equal(7, TabDocument.Load(barre.Text).Info().Chords.Single(c => c.Name == "Bm").FirstFret);
    }

    [Theory]
    [InlineData("0 0 0 2 2", "il en faut 6")]
    [InlineData("0 0 0 2 2 y", "« y »")]
    [InlineData("0 0 0 2 2 25", "« 25 »")]
    [InlineData("1 1 2 3 7 1", "ne tiennent pas")]
    public void SetChord_RefusesWhatCannotBeADiagram(string frets, string reason)
    {
        var ex = Assert.Throws<TabEditException>(() => TabHeader.SetChord(Tab, "Em", frets, null));
        Assert.Contains(reason, ex.Message);
    }

    [Fact]
    public void SetMetadata_ChangesOnlyWhatIsGiven()
    {
        var result = TabHeader.SetMetadata(Tab, title: "Driving", artist: null, tempo: 80, capo: 0, tuning: "drop D");

        var document = TabDocument.Load(result.Text);
        var info = document.Info();
        Assert.Equal("Driving", info.Title);
        Assert.Equal("Moi", info.Artist);
        Assert.Equal(80, info.Tempo);
        Assert.Equal(0, info.Capo);
        Assert.Contains("drop D", info.Tuning);
        Assert.Equal(2, info.Chords.Count);
        Assert.Equal(2, document.MeasureCount);
        Assert.Contains("tempo 73 → 80", result.Summary);
        Assert.Contains("capo 1 → 0", result.Summary);
        var first = Assert.Single(result.Changes);
        Assert.Contains(@"\tempo 73", first.Before);
        Assert.Contains(@"\tempo 80", first.After);
    }

    [Fact]
    public void SetMetadata_RefusesNothingToChange_AndWrongValues()
    {
        Assert.Throws<TabEditException>(() => TabHeader.SetMetadata(Tab, null, null, null, null, null));
        Assert.Contains("Capo 13", Assert.Throws<TabEditException>(() => TabHeader.SetMetadata(Tab, null, null, null, 13, null)).Message);
        Assert.Contains("7 cordes", Assert.Throws<TabEditException>(() => TabHeader.SetMetadata(Tab, null, null, null, null, "B4 E4 B3 G3 D3 A2 E2")).Message);
        Assert.Throws<TabEditException>(() => TabHeader.SetMetadata(Tab, "  ", null, null, null, null));
    }
}
