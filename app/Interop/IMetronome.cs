namespace GuitarTeacher.Interop;

/// <summary>A metronome beat in song seconds (negative during a count-in); Accent on the first beat of a bar.</summary>
public readonly record struct BeatTime(double Time, bool Accent);

/// <summary>Metronome of the engine (fakeable in tests).</summary>
public interface IMetronome
{
    /// <summary>Replaces the beat grid the clicks follow.</summary>
    void SetBeats(IReadOnlyList<BeatTime> beats);

    void SetEnabled(bool on, float gain = 0.5f);

    /// <summary>The song played by the engine on its expected notes (guide voice), at the transport's tempo.</summary>
    void SetGuide(bool on, float gain = 0.6f) { }

    /// <summary>Lot 27: the clips the app announces with (mono samples at their rate), played in the headphones on request.</summary>
    void SetVoiceClips(IReadOnlyList<(int SampleRate, float[] Data)> clips) { }

    /// <summary>Lot 27: plays a clip once, now (-1: stops the one playing).</summary>
    void PlayVoiceClip(int index) { }
}

/// <summary><see cref="IMetronome"/> backed by gt_engine.dll.</summary>
public sealed class NativeMetronome : IMetronome
{
    public unsafe void SetBeats(IReadOnlyList<BeatTime> beats)
    {
        var times = beats.Select(b => b.Time).ToArray();
        var accents = beats.Select(b => b.Accent ? 1 : 0).ToArray();
        fixed (double* t = times)
        fixed (int* a = accents)
            NativeMethods.GtSetBeats(t, a, times.Length);
    }

    public void SetEnabled(bool on, float gain = 0.5f) => NativeMethods.GtSetMetronome(on ? 1 : 0, gain);

    public void SetGuide(bool on, float gain = 0.6f) => NativeMethods.GtSetGuide(on ? 1 : 0, gain);

    public unsafe void SetVoiceClips(IReadOnlyList<(int SampleRate, float[] Data)> clips)
    {
        var handles = clips.Select(c => System.Runtime.InteropServices.GCHandle.Alloc(c.Data, System.Runtime.InteropServices.GCHandleType.Pinned)).ToList();
        try
        {
            var native = new GtVoiceClip[clips.Count];
            for (int i = 0; i < clips.Count; i++)
                native[i] = new GtVoiceClip
                {
                    Data = (float*)handles[i].AddrOfPinnedObject(),
                    Length = clips[i].Data.Length,
                    SampleRate = clips[i].SampleRate,
                };
            fixed (GtVoiceClip* p = native)
                Engine.Check(NativeMethods.GtSetVoiceClips(p, native.Length));
        }
        finally
        {
            foreach (var h in handles)
                h.Free();
        }
    }

    public void PlayVoiceClip(int index) => NativeMethods.GtPlayVoiceClip(index);
}
