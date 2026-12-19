namespace GuitarTeacher.Interop;

/// <summary>Song transport of the engine (fakeable in tests). Positions are song seconds at 100 % tempo.</summary>
public interface ITransport
{
    void Play();
    void Pause();
    void Seek(double positionSeconds);
    void SetTempo(double ratio);
    /// <summary>A-B loop; <paramref name="endSeconds"/> &lt;= <paramref name="startSeconds"/> turns it off.</summary>
    void SetLoop(double startSeconds, double endSeconds);
}

/// <summary><see cref="ITransport"/> backed by gt_engine.dll.</summary>
public sealed class NativeTransport : ITransport
{
    private const int Play_ = 1, Pause_ = 2, Seek_ = 3, Tempo_ = 4;

    public void Play() => NativeMethods.GtTransport(Play_, 0, 0);
    public void Pause() => NativeMethods.GtTransport(Pause_, 0, 0);
    public void Seek(double positionSeconds) => NativeMethods.GtTransport(Seek_, positionSeconds, 0);
    public void SetTempo(double ratio) => NativeMethods.GtTransport(Tempo_, 0, (float)ratio);
    public void SetLoop(double startSeconds, double endSeconds) => NativeMethods.GtSetLoop(startSeconds, endSeconds);
}
