using GuitarTeacher.Core.Resources;
using GuitarTeacher.Core.Localization;
namespace GuitarTeacher.Core.Evaluation;

/// <summary>What happened to one expected note (or an extra attack), as shown to the player.</summary>
public enum FaultKind
{
    Correct,
    WrongNote,
    Early,
    Late,
    Missed,
    Extra,
    IncompleteChord,
}

/// <summary>One judged note. <see cref="ExpectedId"/> is -1 for an extra note.</summary>
public sealed record NoteResult(int ExpectedId, FaultKind Kind, double OffsetMs, int PlayedMidi, double Position)
{
    public bool IsFault => Kind != FaultKind.Correct;
}

/// <summary>Tolerances of a correct note: timing in real milliseconds, pitch in cents.</summary>
public enum ToleranceProfile
{
    Beginner,
    Normal,
    Demanding,
}

public static class ToleranceProfiles
{
    public static (float TimingMs, float PitchCents) Values(ToleranceProfile profile) => profile switch
    {
        ToleranceProfile.Beginner => (120f, 45f),
        ToleranceProfile.Demanding => (50f, 20f),
        _ => (80f, 30f),
    };

    public static string Label(ToleranceProfile profile) => profile switch
    {
        ToleranceProfile.Beginner => CoreText.Tolerance_Debutant,
        ToleranceProfile.Demanding => CoreText.Tolerance_Exigeant,
        _ => CoreText.Tolerance_Normal,
    };
}

/// <summary>
/// Results of a playing session: the result of the latest pass per expected note, extras and counts.
/// In wait mode a note is right only when played right at the first try of its pass: a wrong note or
/// an incomplete chord before the right one keeps the note as a fault.
/// </summary>
public sealed class SessionResults
{
    private readonly Dictionary<int, NoteResult> byExpected = [];
    private readonly List<NoteResult> extras = [];

    // Wait mode: the note waited on that already had a fault in this pass (-1: none). The right
    // note that releases it ends the pass; a loop playing it again starts a new one.
    private int failedId = -1;

    /// <summary>Wrong notes played, all attempts counted (in wait mode the same note can be missed several times).</summary>
    public int WrongAttempts { get; private set; }

    public IReadOnlyDictionary<int, NoteResult> ByExpected => byExpected;
    public IReadOnlyList<NoteResult> Extras => extras;

    /// <param name="result">The verdict of the engine.</param>
    /// <param name="waitMode">Judged in wait mode: the song waited for this note, so it may be tried again until right.</param>
    public void Record(NoteResult result, bool waitMode = false)
    {
        if (result.Kind == FaultKind.WrongNote)
            WrongAttempts++;
        if (result.ExpectedId < 0)
        {
            extras.Add(result);
            failedId = -1;
            return;
        }
        if (waitMode && result.Kind is FaultKind.WrongNote or FaultKind.IncompleteChord)
        {
            // The first fault of the pass stays: the note was not right at the first try.
            if (failedId != result.ExpectedId)
                byExpected[result.ExpectedId] = result;
            failedId = result.ExpectedId;
            return;
        }
        if (waitMode && result.Kind == FaultKind.Correct && failedId == result.ExpectedId)
        {
            failedId = -1; // released after a fault: the pass ends on that fault
            return;
        }
        failedId = -1;
        byExpected[result.ExpectedId] = result; // a loop plays the notes again: the latest pass counts
    }

    public void Clear()
    {
        byExpected.Clear();
        extras.Clear();
        WrongAttempts = 0;
        failedId = -1;
    }

    public int Count(FaultKind kind) =>
        kind == FaultKind.Extra ? extras.Count : byExpected.Values.Count(r => r.Kind == kind);

    public int Judged => byExpected.Count;

    /// <summary>Share of judged notes played right (at the first try in wait mode), in percent (extras count against it).</summary>
    public double ScorePercent => Judged + extras.Count == 0 ? 0 : 100.0 * Count(FaultKind.Correct) / (Judged + extras.Count);
}
