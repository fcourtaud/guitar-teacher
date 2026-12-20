namespace GuitarTeacher.Interop;

/// <summary>One expected event as the engine evaluator needs it.</summary>
public readonly record struct ExpectedForEngine(int Id, double TimeSeconds, double DurationSeconds, IReadOnlyList<int> Midi, int Techniques);

/// <summary>Evaluation in the engine (fakeable in tests).</summary>
public interface IEvaluator
{
    void LoadExpected(IReadOnlyList<ExpectedForEngine> events);
    /// <summary>A correct note: within <paramref name="timingMs"/> (real time) and <paramref name="pitchCents"/>.</summary>
    void SetTolerances(float timingMs, float pitchCents);
    /// <summary>The song waits on each note until it is played right.</summary>
    void SetWaitMode(bool on);
    /// <summary>Lot 28: strings muted, every event judged on its attack alone (the rhythm of a strum pattern).</summary>
    void SetRhythmOnly(bool on) { }
}

/// <summary><see cref="IEvaluator"/> backed by gt_engine.dll.</summary>
public sealed class NativeEvaluator : IEvaluator
{
    public unsafe void LoadExpected(IReadOnlyList<ExpectedForEngine> events)
    {
        var native = new GtExpectedEvent[events.Count];
        for (int i = 0; i < events.Count; i++)
        {
            var e = events[i];
            native[i].Id = e.Id;
            native[i].TimeSeconds = e.TimeSeconds;
            native[i].DurationSeconds = e.DurationSeconds;
            native[i].Techniques = e.Techniques;
            native[i].NoteCount = Math.Min(6, e.Midi.Count);
            for (int n = 0; n < native[i].NoteCount; n++)
                native[i].Midi[n] = e.Midi[n];
        }
        fixed (GtExpectedEvent* p = native)
            NativeMethods.GtLoadExpected(p, native.Length);
    }

    public void SetTolerances(float timingMs, float pitchCents) => NativeMethods.GtSetTolerances(timingMs, pitchCents);

    public void SetWaitMode(bool on) => NativeMethods.GtSetWaitMode(on ? 1 : 0);

    public void SetRhythmOnly(bool on) => NativeMethods.GtSetRhythmOnly(on ? 1 : 0);
}
