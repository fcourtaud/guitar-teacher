using GuitarTeacher.Core.Import;
using GuitarTeacher.Core.Recording;
using GuitarTeacher.Core.Songs;

namespace GuitarTeacher.Tests;

/// <summary>Lot 11: what was played, written as a tablature that alphaTab reads back the same.</summary>
public class TabWriterTests
{
    private static Song ReadBack(TabDraft draft)
    {
        var check = AlphaTexCheck.Check(draft.AlphaTex, "enregistrement.tex");
        Assert.True(check.IsValid, check.Error + "\n" + draft.AlphaTex);
        return check.Song!;
    }

    [Fact]
    public void SingleNotes_AreSnappedToTheGrid_AndReadBackAtTheirTimes()
    {
        // A C major scale in quarter notes at 60 bpm, played a little early or late.
        int[] scale = [48, 50, 52, 53, 55, 57, 59, 60];
        double[] played = [0.04, 0.97, 2.06, 2.95, 4.02, 5.08, 5.93, 7.01];
        var notes = scale.Select((m, i) => new HeardNote(played[i], 0.9, m)).ToList();

        var draft = TabWriter.Write(notes, new TabWriterOptions { Tempo = 60 });
        var song = ReadBack(draft);

        Assert.Equal(8, draft.EventCount);
        Assert.Equal(2, draft.BarCount);
        Assert.Equal(scale, song.Events.Select(e => e.Notes.Single().Midi));
        Assert.Equal(Enumerable.Range(0, 8).Select(i => (double)i), song.Events.Select(e => Math.Round(e.TimeSeconds, 3)));
    }

    [Fact]
    public void NotesStruckTogether_AreOneChord_OnNeighbouringStrings()
    {
        // Open D chord (without the open D string): A3, D4, F#4.
        var notes = new[] { new HeardNote(0, 2, 57), new HeardNote(0.02, 2, 62), new HeardNote(0.01, 2, 66), new HeardNote(2, 2, 57) };
        var draft = TabWriter.Write(notes, new TabWriterOptions());
        var song = ReadBack(draft);

        Assert.Equal(2, song.Events.Count);
        var chord = song.Events[0].Notes.OrderBy(n => n.String).ToList();
        Assert.Equal([66, 62, 57], chord.Select(n => n.Midi));
        Assert.Equal([1, 2, 3], chord.Select(n => n.String));
        Assert.Equal([2, 3, 2], chord.Select(n => n.Fret));
    }

    [Fact]
    public void ALongNote_IsTiedOverTheBarLine_NotStruckAgain()
    {
        var notes = new[] { new HeardNote(3, 2, 64), new HeardNote(5, 1, 67) };
        var draft = TabWriter.Write(notes, new TabWriterOptions());
        var song = ReadBack(draft);

        Assert.Equal(2, draft.BarCount);
        Assert.Contains("-.", draft.AlphaTex);
        Assert.Equal([64, 67], song.Events.Select(e => e.Notes.Single().Midi));
        Assert.Equal(3.0 * 0.75, song.Events[0].TimeSeconds, 3); // tempo 80: a beat is 0.75 s
    }

    [Fact]
    public void NotesBelowTheGuitar_AreMovedUpAnOctave_AndCounted()
    {
        // The pitch tracker can hear a chord's root an octave low (D2 for an open D chord).
        var draft = TabWriter.Write([new HeardNote(0, 1, 38)], new TabWriterOptions());
        var song = ReadBack(draft);
        Assert.Equal(50, song.Events.Single().Notes.Single().Midi);
        Assert.Equal(1, draft.TransposedNotes);
    }

    [Fact]
    public void DottedValues_ThreeFour_AndAnEighthGrid()
    {
        // 3/4 on an eighth grid: dotted quarter, eighth, quarter; then a dotted half.
        var notes = new[]
        {
            new HeardNote(0, 1.5, 52), new HeardNote(1.5, 0.5, 55), new HeardNote(2, 1, 57), new HeardNote(3.1, 3, 59),
        };
        var draft = TabWriter.Write(notes, new TabWriterOptions { BeatsPerBar = 3, StepsPerQuarter = 2, Tempo = 60 });
        var song = ReadBack(draft);

        Assert.Contains("{d}", draft.AlphaTex);
        Assert.Contains("\\ts 3 4", draft.AlphaTex);
        Assert.Equal([0.0, 1.5, 2.0, 3.0], song.Events.Select(e => Math.Round(e.TimeSeconds, 3)));
        Assert.Equal(2, draft.BarCount);
    }

    [Fact]
    public void ARiff_StaysWithinOneHandSpan()
    {
        int[] riff = [57, 60, 62, 64, 67, 69, 72, 69, 67];
        var notes = riff.Select((m, i) => new HeardNote(i * 0.5, 0.5, m)).ToList();
        var song = ReadBack(TabWriter.Write(notes, new TabWriterOptions()));
        var frets = song.Events.Select(e => e.Notes.Single().Fret).Where(f => f > 0).ToList();
        Assert.True(frets.Max() - frets.Min() <= 4, string.Join(' ', frets));
    }

    [Fact]
    public void WithinABar_TheEndOfANote_IsARest_NotATie()
    {
        // 7 sixteenths, then silence until beat 3: a dotted quarter and rests, no tied sixteenth.
        var draft = TabWriter.Write([new HeardNote(0, 1.75, 64), new HeardNote(3, 1, 64)], new TabWriterOptions());
        Assert.DoesNotContain("-.", draft.AlphaTex);
        Assert.Contains("0.1{d}", draft.AlphaTex);
        Assert.Equal([0.0, 2.25], ReadBack(draft).Events.Select(e => Math.Round(e.TimeSeconds, 3)));
    }

    [Fact]
    public void ANoteLetGoJustBeforeTheNext_IsWrittenLegato()
    {
        // Each quarter note heard a little shorter than the beat: no sixteenth rests in between.
        var notes = Enumerable.Range(0, 4).Select(i => new HeardNote(i, 0.8, 60 + i)).ToList();
        var draft = TabWriter.Write(notes, new TabWriterOptions());
        // Only the last note, with nothing after it, ends on a rest to complete the bar.
        Assert.Single(draft.AlphaTex.Split([' ', '\n']), t => t == "r");
        Assert.Equal(4, ReadBack(draft).Events.Count);
    }

    [Fact]
    public void NothingPlayed_StillGivesOneEmptyBar()
    {
        var draft = TabWriter.Write([], new TabWriterOptions());
        Assert.Equal(0, draft.EventCount);
        Assert.Equal(1, draft.BarCount);
    }
}
