using System.Runtime.InteropServices;

namespace GuitarTeacher.Interop;

public enum GtEventType
{
    Level = 1,
    NoteOn = 2,
    NoteOff = 3,
    Pitch = 4,
    Position = 5,
    /// <summary>Any attack, pitched or not (muted strum).</summary>
    Onset = 6,
    /// <summary>A metronome click at its exact sample; Midi = 1 on an accent.</summary>
    Click = 7,
    /// <summary>An expected event judged (see <see cref="GtResult"/>).</summary>
    Evaluation = 8,
    /// <summary>
    /// Lot 17: a transport command applied, at the start of its block: Midi = command (1 play, 2 pause,
    /// 3 seek, 4 tempo, 5 loop), PositionSeconds = its position, TempoRatio = its tempo, OffsetMs = loop end (s).
    /// </summary>
    Transport = 9,
}

/// <summary>Result of an evaluation (lot 6 rules).</summary>
public enum GtResult
{
    None = 0,
    Correct = 1,
    WrongNote = 2,
    /// <summary>Right pitch, 80 to 250 ms off: OffsetMs &lt; 0 early, &gt; 0 late.</summary>
    Timing = 3,
    Missed = 4,
    /// <summary>An attack with no expected event near it (ExpectedId = -1).</summary>
    Extra = 5,
    IncompleteChord = 6,
}

/// <summary>Mirror of the C struct GtEvent (64 bytes). Unused fields are zero.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct GtEvent
{
    public const int PitchApproximate = 1;

    public GtEventType Type;
    /// <summary>NoteOn / NoteOff / Pitch: MIDI note. Evaluation: played note or -1. Position: 0 paused, 1 playing, 2 waiting.</summary>
    public int Midi;
    /// <summary>Engine clock: seconds of audio processed since the device started.</summary>
    public double TimeSeconds;
    /// <summary>Song position (seconds at 100 % tempo) at <see cref="TimeSeconds"/>.</summary>
    public double PositionSeconds;
    public int ExpectedId;
    public GtResult Result;
    public float InputPeak;
    public float OutputPeak;
    public float FrequencyHz;
    public float Cents;
    public float Level;
    public float TempoRatio;
    /// <summary>Evaluation: played minus expected time, in real milliseconds.</summary>
    public float OffsetMs;
    public int Flags;

    public readonly bool IsPlaying => Type == GtEventType.Position && Midi >= 1;
    public readonly bool IsWaiting => Type == GtEventType.Position && Midi == 2;
}

/// <summary>Mirror of the C struct GtExpectedEvent (56 bytes).</summary>
[StructLayout(LayoutKind.Sequential)]
public unsafe struct GtExpectedEvent
{
    public int Id;
    public int NoteCount;
    public double TimeSeconds;
    public double DurationSeconds;
    public fixed int Midi[6];
    public int Techniques;
    private int reserved;
}
