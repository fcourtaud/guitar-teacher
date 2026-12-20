namespace GuitarTeacher.Interop;

/// <summary>A driver type (ASIO, WASAPI...) and its devices, as listed by the engine.</summary>
public sealed record DeviceTypeInfo(
    string Type,
    bool SeparateInputsAndOutputs,
    IReadOnlyList<string> Inputs,
    IReadOnlyList<string> Outputs);

/// <summary>State of the open audio device. Only <see cref="Open"/> is set when closed.</summary>
public sealed record AudioState
{
    public bool Open { get; init; }
    public string Type { get; init; } = "";
    public string Input { get; init; } = "";
    public string Output { get; init; } = "";
    public int InputChannel { get; init; }
    public IReadOnlyList<string> InputChannels { get; init; } = [];
    public double SampleRate { get; init; }
    public int BufferSize { get; init; }
    public IReadOnlyList<double> SampleRates { get; init; } = [];
    public IReadOnlyList<int> BufferSizes { get; init; } = [];
    public double BufferMs { get; init; }
    public double InputLatencyMs { get; init; }
    public double OutputLatencyMs { get; init; }
    public bool Monitoring { get; init; }
    /// <summary>A WAV file currently replaces the guitar input.</summary>
    public bool Simulating { get; init; }
    /// <summary>The raw guitar is being recorded, for this many seconds so far.</summary>
    public bool Recording { get; init; }
    public double RecordedSeconds { get; init; }
    /// <summary>Name of the loaded effect plugin, empty if none.</summary>
    public string Plugin { get; init; } = "";
    public bool PluginBypassed { get; init; }

    /// <summary>Round trip guitar to headphones as reported by the driver (not measured).</summary>
    public double RoundTripMs => InputLatencyMs + OutputLatencyMs;
}

public sealed class EngineException(string message) : Exception(message);

/// <summary>
/// Where a recording sits on the song (lot 11): the recorded sample <see cref="Sample"/> was heard
/// at song position <see cref="PositionSeconds"/> (seconds at 100 % tempo), the transport running
/// at <see cref="TempoRatio"/>.
/// </summary>
public readonly record struct RecordAnchor(long Sample, double PositionSeconds, double TempoRatio);

/// <summary>A note heard in a recording: seconds from the start of the file.</summary>
public sealed record TranscribedNote(double TimeSeconds, double DurationSeconds, int Midi, float Level);

/// <summary>Mirror of GtHeardNote (gt_engine.h), 24 bytes.</summary>
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
internal struct GtHeardNote
{
    public double TimeSeconds;
    public double DurationSeconds;
    public int Midi;
    public float Level;
}

/// <summary>Mirror of GtGuideSample (gt_engine.h), 24 bytes.</summary>
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
internal unsafe struct GtGuideSample
{
    public float* Data;
    public int Length;
    public int Midi;
    public double SampleRate;
}

/// <summary>Lot 27: mirror of GtVoiceClip (gt_engine.h).</summary>
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
internal unsafe struct GtVoiceClip
{
    public float* Data;
    public int Length;
    public double SampleRate;
}
