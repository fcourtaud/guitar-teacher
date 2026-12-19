namespace GuitarTeacher.Interop;

/// <summary>Audio side of the engine, as the view models see it (fakeable in tests).</summary>
public interface IAudioEngine
{
    IReadOnlyList<DeviceTypeInfo> ListDevices();
    void OpenAudio(string type, string input, string output, int inputChannel, int sampleRate, int bufferSize);
    void CloseAudio();
    AudioState GetAudioState();
    void SetMonitoring(bool on);
    void ShowDriverPanel();
    void SimulateInput(string? wavPath);
    void StartRecording(string wavPath, double maxSeconds);
    double StopRecording();

    /// <summary>Where the last recording sits on the song; null when the song did not play during it.</summary>
    RecordAnchor? GetRecordAnchor() => null;

    /// <summary>Lot 17: engine clock of the last recording's first sample (event times minus it: recording seconds).</summary>
    double? GetRecordStartTime() => null;

    /// <summary>The notes heard in a WAV recording of the guitar (slow: call off the UI thread).</summary>
    IReadOnlyList<TranscribedNote> TranscribeWav(string wavPath) => [];

    /// <summary>Round-trip latency (s) subtracted from the song position of detected notes.</summary>
    void SetLatencyCompensation(double seconds);

    /// <summary>Lowest pitch the detector searches (Hz, 55 to 70): for tunings lower than drop D.</summary>
    void SetLowestFrequency(double hz) { }

    /// <summary>Recorded notes of the user's guitar the guide plays the score with (empty: synthesized strings).</summary>
    void SetGuideSamples(IReadOnlyList<(int Midi, int SampleRate, float[] Data)> samples) { }
}

/// <summary><see cref="IAudioEngine"/> backed by gt_engine.dll.</summary>
public sealed class NativeAudioEngine : IAudioEngine
{
    public IReadOnlyList<DeviceTypeInfo> ListDevices() => Engine.ListDevices();

    public void OpenAudio(string type, string input, string output, int inputChannel, int sampleRate, int bufferSize) =>
        Engine.OpenAudio(type, input, output, inputChannel, sampleRate, bufferSize);

    public void CloseAudio() => Engine.CloseAudio();

    public AudioState GetAudioState() => Engine.GetAudioState();

    public void SetMonitoring(bool on) => Engine.SetMonitoring(on);

    public void ShowDriverPanel() => Engine.ShowDriverPanel();

    public void SimulateInput(string? wavPath) => Engine.SimulateInput(wavPath);

    public void StartRecording(string wavPath, double maxSeconds) => Engine.StartRecording(wavPath, maxSeconds);

    public double StopRecording() => Engine.StopRecording();

    public RecordAnchor? GetRecordAnchor() => Engine.GetRecordAnchor();

    public double? GetRecordStartTime() => Engine.GetRecordStartTime();

    public IReadOnlyList<TranscribedNote> TranscribeWav(string wavPath) => Engine.TranscribeWav(wavPath);

    public void SetLatencyCompensation(double seconds) => NativeMethods.GtSetLatencyCompensation(seconds);

    public void SetLowestFrequency(double hz) => NativeMethods.GtSetLowestFrequency((float)hz);

    public unsafe void SetGuideSamples(IReadOnlyList<(int Midi, int SampleRate, float[] Data)> samples)
    {
        var handles = samples.Select(s => System.Runtime.InteropServices.GCHandle.Alloc(s.Data, System.Runtime.InteropServices.GCHandleType.Pinned)).ToList();
        try
        {
            var native = new GtGuideSample[samples.Count];
            for (int i = 0; i < samples.Count; i++)
                native[i] = new GtGuideSample
                {
                    Data = (float*)handles[i].AddrOfPinnedObject(),
                    Length = samples[i].Data.Length,
                    Midi = samples[i].Midi,
                    SampleRate = samples[i].SampleRate,
                };
            fixed (GtGuideSample* p = native)
                Engine.Check(NativeMethods.GtSetGuideSamples(p, native.Length));
        }
        finally
        {
            foreach (var h in handles)
                h.Free();
        }
    }
}
