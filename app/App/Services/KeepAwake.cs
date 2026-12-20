using System.Runtime.InteropServices;

namespace GuitarTeacher.App.Services;

/// <summary>
/// Lot 26: keeps the screen and the computer awake while a song runs (played, counted in, or
/// listened to); sleep is allowed again on pause, at the end, off the song screen and on exit.
/// </summary>
public interface IKeepAwake
{
    /// <summary>True: no screen saver, no sleep. False: Windows decides again.</summary>
    void Set(bool awake);
}

/// <summary>
/// Several screens asking for the same thing (the song, the rhythm screen): awake as soon as one of
/// them asks, so that one screen going idle never lets the computer sleep under the other.
/// </summary>
public sealed class SharedKeepAwake(IKeepAwake target)
{
    private readonly HashSet<object> asking = [];

    /// <summary>The handle of one screen.</summary>
    public IKeepAwake For(object owner) => new Client(this, owner);

    private void Set(object owner, bool awake)
    {
        if (awake)
            asking.Add(owner);
        else
            asking.Remove(owner);
        target.Set(asking.Count > 0);
    }

    private sealed class Client(SharedKeepAwake shared, object owner) : IKeepAwake
    {
        public void Set(bool awake) => shared.Set(owner, awake);
    }
}

/// <summary>Does nothing (tests, the XAML previewer).</summary>
public sealed class NoKeepAwake : IKeepAwake
{
    public void Set(bool awake) { }
}

/// <summary>
/// SetThreadExecutionState: the request belongs to the calling thread, so it is always made from the
/// UI thread, which lives as long as the app. Windows drops it anyway when the process ends.
/// </summary>
public sealed class WindowsKeepAwake : IKeepAwake
{
    private const uint Continuous = 0x80000000;
    private const uint SystemRequired = 0x00000001;
    private const uint DisplayRequired = 0x00000002;

    private bool awake;

    public void Set(bool value)
    {
        if (value == awake || !OperatingSystem.IsWindows())
            return;
        awake = value;
        SetThreadExecutionState(value ? Continuous | SystemRequired | DisplayRequired : Continuous);
    }

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);
}
