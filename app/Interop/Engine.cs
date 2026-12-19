using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace GuitarTeacher.Interop;

/// <summary>
/// Managed facade over the native engine. Call from a single thread (the UI thread):
/// the engine forwards device work to its own message thread.
/// </summary>
public static unsafe class Engine
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    /// <summary>Engine and JUCE versions, e.g. "0.3.0 (JUCE v8.0.17)".</summary>
    public static string Version =>
        Marshal.PtrToStringUTF8(NativeMethods.GtVersion())
        ?? throw new InvalidOperationException("gt_version returned a null pointer.");

    public static void Init() => Check(NativeMethods.GtInit());

    public static void Shutdown() => NativeMethods.GtShutdown();

    public static IReadOnlyList<DeviceTypeInfo> ListDevices() =>
        JsonSerializer.Deserialize<List<DeviceTypeInfo>>(ReadJson(ListDevicesRaw), Json) ?? [];

    public static void OpenAudio(string type, string input, string output,
                                 int inputChannel = 0, int sampleRate = 0, int bufferSize = 0) =>
        Check(NativeMethods.GtOpenAudio(type, input, output, inputChannel, sampleRate, bufferSize));

    public static void CloseAudio() => NativeMethods.GtCloseAudio();

    public static AudioState GetAudioState() =>
        JsonSerializer.Deserialize<AudioState>(ReadJson(AudioStateRaw), Json) ?? new AudioState();

    public static void SetMonitoring(bool on) => NativeMethods.GtSetMonitoring(on ? 1 : 0);

    /// <summary>Plays a WAV file as if it were the guitar; null stops. The device must be open.</summary>
    public static void SimulateInput(string? wavPath) => Check(NativeMethods.GtSimulateInput(wavPath));

    /// <summary>Starts recording the raw guitar (before any effect) to a mono WAV file. The device must be open.</summary>
    public static void StartRecording(string wavPath, double maxSeconds) => Check(NativeMethods.GtRecordStart(wavPath, maxSeconds));

    /// <summary>Stops the recording, writes the file and returns its length in seconds.</summary>
    public static unsafe double StopRecording()
    {
        double seconds = 0;
        Check(NativeMethods.GtRecordStop(&seconds));
        return seconds;
    }

    /// <summary>Where the last recording sits on the song; null when the song did not play during it.</summary>
    public static RecordAnchor? GetRecordAnchor()
    {
        long sample;
        double position, ratio;
        return NativeMethods.GtRecordAnchor(&sample, &position, &ratio) == NativeMethods.GtOk
            ? new RecordAnchor(sample, position, ratio)
            : null;
    }

    /// <summary>Lot 17: engine clock (event TimeSeconds) of the last recording's first sample; null before any.</summary>
    public static double? GetRecordStartTime()
    {
        double start;
        return NativeMethods.GtRecordStartTime(&start) == NativeMethods.GtOk ? start : null;
    }

    /// <summary>The notes heard in a WAV recording of the guitar (slow: call off the UI thread).</summary>
    public static IReadOnlyList<TranscribedNote> TranscribeWav(string wavPath)
    {
        // Room for a long take at once; a second pass only if it held more.
        var notes = new GtHeardNote[8192];
        int count;
        fixed (GtHeardNote* p = notes)
            count = NativeMethods.GtTranscribeWav(wavPath, p, notes.Length);
        Check(Math.Min(count, 0));
        if (count > notes.Length)
        {
            notes = new GtHeardNote[count];
            fixed (GtHeardNote* p = notes)
                count = NativeMethods.GtTranscribeWav(wavPath, p, notes.Length);
            Check(Math.Min(count, 0));
        }
        return notes.Take(Math.Min(count, notes.Length))
                    .Select(n => new TranscribedNote(n.TimeSeconds, n.DurationSeconds, n.Midi, n.Level)).ToList();
    }

    /// <summary>Opens the driver's settings window (ASIO); throws if the device has none.</summary>
    public static void ShowDriverPanel() => Check(NativeMethods.GtShowDriverPanel());

    /// <summary>Non-blocking: fills <paramref name="buffer"/> with pending events, returns the count.</summary>
    public static unsafe int PollEvents(Span<GtEvent> buffer)
    {
        fixed (GtEvent* p = buffer)
            return NativeMethods.GtPollEvents(p, buffer.Length);
    }

    private static unsafe int ListDevicesRaw(byte* json, int size) => NativeMethods.GtListDevices(json, size);
    private static unsafe int AudioStateRaw(byte* json, int size) => NativeMethods.GtGetAudioState(json, size);

    private unsafe delegate int JsonWriter(byte* json, int size);

    private static unsafe string ReadJson(JsonWriter writer)
    {
        int length = Check(writer(null, 0));
        while (true)
        {
            var buffer = new byte[length + 1];
            int written;
            fixed (byte* p = buffer)
                written = Check(writer(p, buffer.Length));
            if (written < buffer.Length)
                return Encoding.UTF8.GetString(buffer, 0, written);
            length = written; // grew between the two calls
        }
    }

    internal static int Check(int result) =>
        result >= NativeMethods.GtOk ? result : throw new EngineException(LastError());

    /// <summary>The engine's last error message.</summary>
    public static string LastErrorMessage() => LastError();

    private static unsafe string LastError()
    {
        int length = NativeMethods.GtLastError(null, 0);
        var buffer = new byte[length + 1];
        fixed (byte* p = buffer)
            NativeMethods.GtLastError(p, buffer.Length);
        return Encoding.UTF8.GetString(buffer, 0, length);
    }
}
