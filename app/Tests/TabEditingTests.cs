using GuitarTeacher.Core.Editing;
using GuitarTeacher.Core.Import;
using GuitarTeacher.Core.Songs;

namespace GuitarTeacher.Tests;

/// <summary>Lot 12: the edits shared by the editor and the MCP server, on the canonical alphaTex.</summary>
public class TabEditingTests
{
    private static string Example => File.ReadAllText(Assets.Tab("exemple.tex"));

    private static Song Read(string text)
    {
        var check = AlphaTexCheck.Check(text);
        Assert.True(check.IsValid, check.Error + "\n" + text);
        return check.Song!;
    }

    private static string Signature(Song song) => string.Join("\n", song.Events.Select(e =>
        $"{e.TimeSeconds:F4} {e.DurationSeconds:F4} {e.Techniques} " + string.Join(",", e.Notes.Select(n => $"{n.String}/{n.Fret}"))));

    [Theory]
    [InlineData("exemple.tex")]
    [InlineData("accords.tex")]
    [InlineData("notes-simples.tex")]
    [InlineData("scenario-fautes.tex")]
    public void CanonicalText_IsCompact_AndPlaysExactlyLikeTheOriginal(string name)
    {
        string original = File.ReadAllText(Assets.Tab(name));
        var document = TabDocument.Load(original);

        Assert.Equal(2, document.Canonical.Compaction);
        Assert.Equal(document.MeasureCount, document.Canonical.Bars.Count);
        Assert.Equal(Signature(Read(original)), Signature(Read(document.Canonical.Text)));
        // Written again, the canonical text does not move.
        Assert.Equal(document.Canonical.Text, TabDocument.Load(document.Canonical.Text).Canonical.Text);
    }

    [Fact]
    public void CanonicalText_OneLinePerBar_DurationsGrouped_DefaultsLeftOut()
    {
        var bars = TabDocument.Load(Example).Canonical.Bars;
        Assert.Equal(@"\ts (4 4) \tempo 80 :4 0.6 2.6 3.6 0.5", bars[0]);
        Assert.Equal(@"\ro :4 2.5 3.5 0.4 2.4", bars[1]);
        Assert.Equal(@"\tempo 100 :8 0.2 1.2 3.2 1.2 :4 3.2{sl} 5.2", bars[3]);
        Assert.DoesNotContain("volume", TabDocument.Load(Example).Canonical.Text);
    }

    [Fact]
    public void Measures_DescribeBeatsNotesAndDurations_InTheUsersTerms()
    {
        var measure = TabDocument.Load(Example).Measures(4, 4).Single();
        Assert.Equal("4/4", measure.TimeSignature);
        Assert.Equal(100, measure.TempoChange);
        Assert.Equal([1, 1.5, 2, 2.5, 3, 4], measure.Beats.Select(b => b.Position));
        Assert.Equal("croche", measure.Beats[0].Duration);
        Assert.Equal((2, 0), (measure.Beats[0].Notes.Single().String, measure.Beats[0].Notes.Single().Fret));
        Assert.Empty(measure.Beats[0].Notes.Single().Effects);
        Assert.Equal(["sl"], measure.Beats[4].Notes.Single().Effects);
        Assert.Empty(measure.Problems);
    }

    [Fact]
    public void SetNote_ChangesTheFret_AndShowsTheBarBeforeAndAfter()
    {
        // Bar 2, beat 3: open D string (string 4) → fret 2.
        var result = TabEditor.SetNote(Example, 2, 3, null, 4, 2);

        Assert.Contains(@"- \ro :4 2.5 3.5 0.4 2.4", result.Diff);
        Assert.Contains(@"+ \ro :4 2.5 3.5 2.4 2.4", result.Diff);
        Assert.Single(result.Changes);
        var song = Read(result.Text);
        var changed = song.Events.First(e => e.BarIndex == 1 && e.Notes.Any(n => n.String == 4));
        Assert.Equal(2, changed.Notes.Single().Fret);
        Assert.Equal(52, changed.Notes.Single().Midi);
    }

    [Fact]
    public void SetNote_OnARest_PutsTheNoteThere_AndByIndexToo()
    {
        var onRest = TabEditor.SetNote(Example, 3, 4, null, 1, 3);
        Assert.Contains(@"+ \rc 2 :4 (0.3 2.4) 2.3{h} 4.3 3.1", onRest.Diff);
        Assert.Contains("silence", onRest.Summary);

        var byIndex = TabEditor.SetNote(Example, 1, null, 2, 6, 3);
        Assert.Contains(@"+ \ts (4 4) \tempo 80 :4 0.6 3.6 3.6 0.5", byIndex.Diff);
    }

    [Fact]
    public void SetNote_AddsTheNoteToTheChord_WhenTheStringIsFree()
    {
        // Bar 3, beat 1 is (0.3 2.4): string 2 is free.
        var result = TabEditor.SetNote(Example, 3, 1, null, 2, 1);
        var chord = TabDocument.Load(result.Text).Measures(3, 3).Single().Beats[0].Notes;
        Assert.Equal([(2, 1), (3, 0), (4, 2)], chord.Select(n => (n.String, n.Fret)));
    }

    [Theory]
    [InlineData(1, 2.5, 1, 3, "positions : 1, 2, 3, 4")]
    [InlineData(9, 1.0, 1, 3, "6 mesure(s)")]
    [InlineData(1, 1.0, 7, 3, "Corde 7")]
    [InlineData(1, 1.0, 1, 25, "Case 25")]
    public void SetNote_Refuses_WithAReasonThatSaysWhatToDo(int measure, double position, int guitarString, int fret, string expected)
    {
        var ex = Assert.Throws<TabEditException>(() => TabEditor.SetNote(Example, measure, position, null, guitarString, fret));
        Assert.Contains(expected, ex.Message);
    }

    [Fact]
    public void ReplaceMeasures_RefusesAnIncompleteBar_AndSaysWhatIsMissing()
    {
        var ex = Assert.Throws<TabEditException>(() => TabEditor.ReplaceMeasures(Example, 2, 2, ":4 0.1 0.1 0.1"));
        Assert.Contains("rien n'a été appliqué", ex.Message);
        Assert.Contains("Mesure 2", ex.Message);
        Assert.Contains("il manque une noire", ex.Message);
    }

    [Fact]
    public void ReplaceMeasures_RefusesAnUnreadableBar_AndPointsAtIt()
    {
        var ex = Assert.Throws<TabEditException>(() => TabEditor.ReplaceMeasures(Example, 2, 2, ":4 0.1 0.1 0.1 (0.1"));
        Assert.Contains("mesure 2", ex.Message);
    }

    [Fact]
    public void ReplaceMeasures_RefusesWholeTablatureSettings()
    {
        var ex = Assert.Throws<TabEditException>(() => TabEditor.ReplaceMeasures(Example, 1, 1, "\\title \"x\" :1 0.1"));
        Assert.Contains("\\title", ex.Message);
    }

    [Fact]
    public void ReplaceMeasures_KeepsTheOpeningTempoAndSignature()
    {
        var result = TabEditor.ReplaceMeasures(Example, 1, 1, ":4 0.1 1.1 3.1 5.1");
        var song = Read(result.Text);
        Assert.Equal(80, song.InitialTempo);
        Assert.StartsWith(@"\ts (4 4) \tempo 80 :4 0.1 1.1 3.1 5.1", TabDocument.Load(result.Text).Canonical.Bars[0]);
    }

    [Fact]
    public void ReplaceMeasures_ABarIn34_DoesNotChangeTheBarsAfter()
    {
        var result = TabEditor.ReplaceMeasures(Example, 2, 2, "\\ts 3 4 :4 0.1 1.1 3.1");
        var document = TabDocument.Load(result.Text);
        Assert.Equal("3/4", TabDocument.Signature(document.Score.MasterBars[1]));
        Assert.Equal("4/4", TabDocument.Signature(document.Score.MasterBars[2]));
        Assert.Empty(TabValidator.Check(document));
    }

    [Fact]
    public void ReplaceMeasures_CanGrow_Insert_AndAppend()
    {
        var grown = TabEditor.ReplaceMeasures(Example, 5, 5, ":2 0.1 1.1 | :1 3.1");
        Assert.Equal(7, TabDocument.Load(grown.Text).MeasureCount);
        Assert.Equal(2, grown.Changes.Count(c => c.After is not null));

        var inserted = TabEditor.ReplaceMeasures(Example, 1, 0, ":1 0.6");
        var document = TabDocument.Load(inserted.Text);
        Assert.Equal(7, document.MeasureCount);
        Assert.Equal(80, Read(inserted.Text).InitialTempo);
        Assert.Contains(":1 0.6", document.Canonical.Bars[0]);

        var appended = TabEditor.ReplaceMeasures(Example, 7, 6, ":1 (0.6 2.5 2.4)");
        Assert.Equal(7, TabDocument.Load(appended.Text).MeasureCount);
        Assert.Contains("(nouvelle)", appended.Diff);
    }

    [Fact]
    public void NewTab_WritesHeaderAndEmptyBar_OrTheGivenBars()
    {
        var empty = TabDocument.Load(TabEditor.NewTab("Essai", null, 90, "6/8", "drop D", null));
        Assert.Equal("Essai", empty.Score.Title);
        Assert.Equal(90, empty.Score.Tempo);
        Assert.Equal("6/8", TabDocument.Signature(empty.Score.MasterBars[0]));
        Assert.Contains("drop D", empty.TuningText());
        Assert.Empty(TabValidator.Check(empty));

        var ex = Assert.Throws<TabEditException>(() => TabEditor.NewTab("Essai", null, 90, "4/4", "accordage bizarre", null));
        Assert.Contains("standard", ex.Message);
    }

    [Fact]
    public void Validator_ReportsBarsThatDoNotFillTheSignature()
    {
        var document = TabDocument.Load("\\title \"x\"\n:4 0.1 0.1 0.1 0.1 | :4 0.1 0.1 0.1 | :2 0.1 0.1 0.1");
        var issues = TabValidator.Check(document);
        Assert.Equal([2, 3], issues.Select(i => i.Measure));
        Assert.Contains("il manque une noire", issues[0].Message);
        Assert.Contains("une blanche de trop", issues[1].Message);
    }

    [Fact]
    public void AnEdit_ElsewhereThanAnOldProblem_IsApplied_AndTheProblemIsReported()
    {
        string text = "\\title \"x\"\n:4 0.1 0.1 0.1 0.1 | :4 0.1 0.1 0.1";
        var result = TabEditor.SetNote(text, 1, 1, null, 2, 1);
        Assert.Equal(2, result.OtherIssues.Single().Measure);
    }

    [Fact]
    public void History_UndoesAndRedoes_TypingAndCommandsAlike()
    {
        var history = new EditHistory();
        history.Reset("a");
        history.Record("ab");          // typing, recorded when checked
        history.Record("abc");         // a command
        Assert.Equal("ab", history.Undo("abc"));
        Assert.Equal("a", history.Undo("ab"));
        Assert.Null(history.Undo("a"));
        Assert.Equal("ab", history.Redo());
        history.Record("abX");         // new edit: what could be redone is dropped
        Assert.False(history.CanRedo);
        Assert.Equal("abX", history.Undo("abXY")); // typing not yet recorded is a state of its own
        Assert.Equal("abXY", history.Redo());
    }
}
