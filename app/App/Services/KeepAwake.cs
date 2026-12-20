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
