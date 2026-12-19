namespace GuitarTeacher.Core.Songs;

/// <summary>
/// Smooth song position for drawing at the screen rate. The engine sends the position about 30 times
/// per second; between two updates the clock extrapolates from host time, and small differences
/// are corrected gently so the cursor never jumps back and forth.
/// </summary>
public sealed class SongClock
{
    /// <summary>Beyond this gap the clock snaps to the engine (seek, loop wrap, start).</summary>
    public const double SnapThreshold = 0.05;

    private double basePosition, baseHost, ratio = 1.0;

    public bool IsPlaying { get; private set; }

    public double TempoRatio => ratio;

    /// <summary>Applies a position received from the engine at host time <paramref name="hostNow"/> (seconds).</summary>
    public void Update(double position, double tempoRatio, bool playing, double hostNow)
    {
        double predicted = Position(hostNow);
        bool smooth = IsPlaying && playing && Math.Abs(predicted - position) < SnapThreshold;
        basePosition = smooth ? predicted + 0.2 * (position - predicted) : position;
        baseHost = hostNow;
        ratio = tempoRatio > 0 ? tempoRatio : 1.0;
        IsPlaying = playing;
    }

    /// <summary>Song position (seconds at 100 % tempo) at host time <paramref name="hostNow"/>.</summary>
    public double Position(double hostNow) =>
        IsPlaying ? basePosition + Math.Max(0, hostNow - baseHost) * ratio : basePosition;
}
