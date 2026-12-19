using GuitarTeacher.Core.Music;

namespace GuitarTeacher.Tests;

public class TuningCheckTests
{
    private static readonly int[] Standard = [40, 45, 50, 55, 59, 64];

    private static bool Feed(TuningCheck check, double pitch, int readings = TuningCheck.ReadingsNeeded)
    {
        bool moved = false;
        for (int i = 0; i < readings; i++)
        {
            int midi = (int)Math.Round(pitch);
            moved |= check.OnPitch(midi, (pitch - midi) * 100);
        }
        return moved;
    }

    [Fact]
    public void EachStringInTune_MovesToTheNext()
    {
        var check = new TuningCheck(Standard);
        foreach (int midi in Standard)
            Assert.True(Feed(check, midi + 0.05));
        Assert.True(check.Done);
        Assert.Null(check.Faulty);
    }

    [Fact]
    public void AStringStillInTheOldTuning_IsOutOfTune()
    {
        // Drop C#: the low string left at E2 is 3 semitones sharp.
        var check = new TuningCheck([37, 44, 49, 54, 58, 63]);
        Assert.True(Feed(check, 40));
        Assert.Equal(0, check.Faulty);
        Assert.Equal(300, check.FaultyCents, precision: 0);
    }

    [Fact]
    public void AnotherStringOrTheAttack_IsNotJudged()
    {
        var check = new TuningCheck(Standard);
        Assert.False(Feed(check, 45, 30));           // the A string while E is waited for
        Assert.False(Feed(check, 40, TuningCheck.ReadingsNeeded - 1));
        Assert.Equal(0, check.Current);
        Assert.True(Feed(check, 52.02, 1)); // the octave of E2 counts as E2
        Assert.Equal(1, check.Current);
    }

    [Fact]
    public void TheAttack_IsLeftOut()
    {
        var check = new TuningCheck(Standard);
        // Three sharp readings while the string is plucked, then in tune.
        Feed(check, 40.4, 3);
        Assert.True(Feed(check, 40.02, TuningCheck.ReadingsNeeded - 3));
        Assert.Equal(1, check.Current);
    }
}
