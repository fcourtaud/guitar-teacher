using GuitarTeacher.Core.Editing;
using GuitarTeacher.Core.Import;

namespace GuitarTeacher.Tests;

/// <summary>Lot 24: placing notes read from standard notation (invented examples only).</summary>
public sealed class FingeringTests
{
    private static readonly IReadOnlyList<int> Standard = Tunings.Parse("standard")!;

    private static IReadOnlyList<IReadOnlyList<Placement>> Place(IReadOnlyList<int> open, params FingeringNote[][] groups) =>
        Fingering.Place(groups.Select(g => (IReadOnlyList<FingeringNote>)g).ToList(), open);

    private static FingeringNote N(string name, int? @string = null, int? finger = null) =>
        new(GuitarTeacher.Core.Music.NoteNames.Parse(name)!.Value, @string, finger);

    private static string Show(IReadOnlyList<IReadOnlyList<Placement>> result) =>
        string.Join(" ", result.Select(g => g.Count == 1 ? $"{g[0].Fret}.{g[0].String}" : "(" + string.Join(" ", g.Select(p => $"{p.Fret}.{p.String}")) + ")"));

    [Fact]
    public void CMajorScale_StaysInTheFirstPositionWithOpenStrings()
    {
        // Sounding C3 to C4: the scale every method starts with.
        var notes = new[] { "C3", "D3", "E3", "F3", "G3", "A3", "B3", "C4" }.Select(n => new[] { N(n) }).ToArray();
        Assert.Equal("3.5 0.4 2.4 3.4 0.3 2.3 0.2 1.2", Show(Place(Standard, notes)));
    }

    [Fact]
    public void OpenBasses_AreTakenOnTheirOpenStrings()
    {
        var result = Place(Standard, [N("E2")], [N("A2")], [N("D3")], [N("G3")], [N("B3")], [N("E4")]);
        Assert.Equal("0.6 0.5 0.4 0.3 0.2 0.1", Show(result));
    }

    [Fact]
    public void BassAndMelody_OneNotePerString()
    {
        // A2 with C4 above, then D3 with A3.
        Assert.Equal("(0.5 1.2) (0.4 2.3)", Show(Place(Standard, [N("A2"), N("C4")], [N("D3"), N("A3")])));
        // D3 and F3 both live on string 4 in the first position: D3 goes to string 5, fret 5, next to F3.
        Assert.Equal("(5.5 3.4)", Show(Place(Standard, [N("D3"), N("F3")])));
    }

    [Fact]
    public void ACircledString_IsImposed()
    {
        // E4 is the open first string, unless the sheet says string 2.
        Assert.Equal("0.1", Show(Place(Standard, [N("E4")])));
        Assert.Equal("5.2", Show(Place(Standard, [N("E4", @string: 2)])));
    }

    [Fact]
    public void AWrittenFinger_SetsThePosition()
    {
        // B3: open second string, or fret 4 of the third string with finger 4 in the first position.
        Assert.Equal("0.2", Show(Place(Standard, [N("B3")])));
        Assert.Equal("4.3", Show(Place(Standard, [N("B3", finger: 4)])));
        // C4 with finger 1: the hand goes to the fifth position on string 3.
        Assert.Equal("5.3", Show(Place(Standard, [N("C4", @string: 3, finger: 1)])));
    }

    [Fact]
    public void APositionBox_MovesTheHandThere_AndTheNextNotesStay()
    {
        // « Case 5 » over C4: string 3, fret 5; D4 follows in the same position rather than going back.
        Assert.Equal("5.3 7.3", Show(Place(Standard, [new FingeringNote(60, Position: 5)], [N("D4")])));
    }

    [Fact]
    public void TheLittleFingerOnFret3_StaysInTheFirstPosition()
    {
        // D4 with finger 4 (fret 3 of string 2, as many methods write it), and G4 with finger 4 over open strings.
        Assert.Equal("3.2", Show(Place(Standard, [N("D4", finger: 4)])));
        Assert.Equal("(0.3 0.2 3.1)", Show(Place(Standard, [N("G3"), N("B3"), N("G4", finger: 4)])));
        // Finger 2 on fret 3 (the hand one fret up) is also taken as written.
        Assert.Equal("3.6", Show(Place(Standard, [N("G2", finger: 2)])));
    }

    [Fact]
    public void AnOpenStringFinger_ForbidsAFret()
    {
        Assert.Equal("0.3", Show(Place(Standard, [N("G3", finger: 0)])));
    }

    [Fact]
    public void FingersThatCannotAllBeHonoured_AreDropped_TheStringStays()
    {
        // Finger 4 on an open string makes no sense: the note is still placed, on the imposed string.
        Assert.Equal("0.3", Show(Place(Standard, [N("G3", @string: 3, finger: 4)])));
    }

    [Fact]
    public void AHighPassage_MovesTheHandOnce_AndStaysThere()
    {
        // A4 with finger 1: fifth position, where B4 and C5 follow without moving.
        Assert.Equal("5.1 7.1 8.1", Show(Place(Standard, [N("A4", finger: 1)], [N("B4")], [N("C5")])));
    }

    [Fact]
    public void DropD_PutsTheLowDOnTheOpenSixthString()
    {
        var dropD = Tunings.Parse("drop D")!;
        Assert.Equal("0.6", Show(Place(dropD, [N("D2")])));
        Assert.Equal("0.4", Show(Place(Standard, [N("D3")])));
    }

    [Fact]
    public void Capo_FretsAreCountedFromTheCapo()
    {
        var capo2 = Standard.Select(m => m + 2).ToList();
        // F#2 sounds on the open sixth string behind a capo on fret 2.
        Assert.Equal("0.6", Show(Place(capo2, [N("F#2")])));
    }

    [Fact]
    public void ANoteBelowTheGuitar_IsReported()
    {
        var ex = Assert.Throws<FingeringException>(() => Place(Standard, [N("C2")]));
        Assert.Equal(Fingering.Reason.OutOfRange, ex.Reason);
        Assert.Equal(0, ex.Note);
    }

    [Fact]
    public void AnImpossibleString_IsReported()
    {
        var ex = Assert.Throws<FingeringException>(() => Place(Standard, [N("E2", @string: 1)]));
        Assert.Equal(Fingering.Reason.WrongString, ex.Reason);
    }

    [Fact]
    public void AnUnplayableChord_IsReported()
    {
        // Two notes that only exist on the sixth string.
        var ex = Assert.Throws<FingeringException>(() => Place(Standard, [N("E2"), N("F2")]));
        Assert.Equal(Fingering.Reason.Chord, ex.Reason);
        Assert.Equal(0, ex.Group);
    }

    [Fact]
    public void SameNotes_AlwaysGiveTheSameTablature()
    {
        var groups = new[] { "E3", "G3", "C4", "A3", "F3", "D3" }.Select(n => new[] { N(n) }).ToArray();
        Assert.Equal(Show(Place(Standard, groups)), Show(Place(Standard, groups)));
    }
}

public sealed class NotesTextTests
{
    [Fact]
    public void WrittenPitches_SoundAnOctaveLower_AndBecomeFretsAndStrings()
    {
        // Written C4 (first ledger line below the staff) is the C of string 5, fret 3.
        string tab = NotesText.ToAlphaTex(":4 C4 E4 G4 C5 |");
        Assert.Equal(":4 3.5 2.4 0.3 1.2 |", tab);
    }

    [Fact]
    public void BassAndMelody_ChordsAndEffectsAreKept()
    {
        string tab = NotesText.ToAlphaTex(":4 (A3{lr} C5) D5{f3} E5 | :2 (E3 B3 G4){d} |");
        Assert.Equal(":4 (0.5{lr} 1.2) 3.2 0.1 | :2 (0.6 2.5 0.3){d} |", tab);
    }

    [Fact]
    public void Hints_AreUsedAndRemoved()
    {
        string tab = NotesText.ToAlphaTex(":4 E5{s2} B4{f4} G4{f0} r |");
        Assert.Equal(":4 5.2 4.3 0.3 r |", tab);
    }

    [Fact]
    public void APositionHint_IsUsedAndRemoved()
    {
        Assert.Equal(":4 5.3 7.3 r r |", NotesText.ToAlphaTex(":4 C5{p5} D5 r r |"));
    }

    [Fact]
    public void KeySignatureAccidentals_AreWrittenOnTheNotes()
    {
        string tab = NotesText.ToAlphaTex(":4 F#4 Bb4 C#5 r |");
        Assert.Equal(":4 4.4 3.3 2.2 r |", tab);
    }

    [Fact]
    public void ATie_ContinuesTheSameStringWithoutPlayingAgain()
    {
        string tab = NotesText.ToAlphaTex(":2 (C4{lr} G4) :4 G4{tie} | :2 G4 r |");
        Assert.Equal(":2 (3.5{lr} 0.3) :4 -.3 | :2 0.3 r |", tab);
    }

    [Fact]
    public void HeaderTagsStringsAndComments_AreLeftAlone()
    {
        const string text = """
            \title "Étude en C4"
            \tuning (E4 B3 G3 D3 A2 D2)
            \section "A" "Partie A4"
            // la mesure 1 commence par C4
            \ts 3 4 :4 D3 A3 D4 |
            """;
        string tab = NotesText.ToAlphaTex(text);
        Assert.Contains("\\title \"Étude en C4\"", tab);
        Assert.Contains("\\tuning (E4 B3 G3 D3 A2 D2)", tab);
        Assert.Contains("// la mesure 1 commence par C4", tab);
        // Drop D read from the header: written D3 sounds D2, the open sixth string.
        Assert.Contains(":4 0.6 0.5 0.4 |", tab);
    }

    [Fact]
    public void TheCapoOfTheHeader_IsTakenIntoAccount()
    {
        string tab = NotesText.ToAlphaTex("\\capo 2\n:4 F#3 B3 E4 A4 |");
        Assert.Contains(":4 0.6 0.5 0.4 0.3 |", tab);
    }

    [Fact]
    public void FretStringNotes_StayAsTheyAre()
    {
        Assert.Equal(":4 3.5 0.3 5.1 r |", NotesText.ToAlphaTex(":4 C4 0.3 5.1 r |"));
    }

    [Fact]
    public void RepeatsAndAlternateEndings_AreCopied()
    {
        string tab = NotesText.ToAlphaTex("\\ro :2 E4 :4 G4 | \\ae (1) \\rc 2 :2. A3 | \\ae (2) :2. E3 |");
        Assert.Equal("\\ro :2 2.4 :4 0.3 | \\ae (1) \\rc 2 :2. 0.5 | \\ae (2) :2. 0.6 |", tab);
    }

    [Fact]
    public void Errors_NameTheBarAndTheNote()
    {
        var low = Assert.Throws<NotesTextException>(() => NotesText.ToAlphaTex(":4 E4 r r r | :4 C3 r r r |"));
        Assert.Contains("2", low.Message);
        Assert.Contains("C3", low.Message);

        var hint = Assert.Throws<NotesTextException>(() => NotesText.ToAlphaTex(":4 E4{s9} r r r |"));
        Assert.Contains("s9", hint.Message);

        var tie = Assert.Throws<NotesTextException>(() => NotesText.ToAlphaTex(":4 E4 G4{tie} r r |"));
        Assert.Contains("G4", tie.Message);
    }

    [Fact]
    public void TheResult_IsATablatureTheAppCanPlay()
    {
        const string text = """
            \title "Valse inventée"
            \tempo 100
            \ts 3 4
            :4 (C4{lr s5 f3} G4) A4{f2} B4 |
            :4 (A3{lr} C5{f1}) F4{f3} :8 G4 G4 |
            \ro :2 (D4{lr} F4{f1}) :4 F4{tie} |
            \rc 2 :2 (G3 B3 G4){d} |
            """;
        var check = AlphaTexCheck.Check(NotesText.ToAlphaTex(text));
        Assert.True(check.IsValid, check.Error);
        Assert.Equal(6, check.Song!.Bars.Count); // bars 3 and 4 played twice
    }
}
