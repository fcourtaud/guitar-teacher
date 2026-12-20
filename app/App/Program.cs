using Avalonia;
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using GuitarTeacher.App.Services;
using GuitarTeacher.Core.Settings;
using Velopack;

namespace GuitarTeacher.App;

sealed class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    /// <summary>Lot 20: the app's updates (Velopack), shared with the window.</summary>
    public static IUpdateService Updates { get; } = new VelopackUpdateService();

    /// <summary>The start-up check, when it ran: an update found here is installed before the window shows.</summary>
    public static UpdateCheck? StartupCheck { get; private set; }

    private static bool restartedByUpdate;

    [STAThread]
    public static void Main(string[] args)
    {
        // Lot 20: first instruction. Velopack runs its install / update / uninstall hooks here and
        // exits when the process was started for one of them.
        VelopackApp.Build().OnRestarted(_ => restartedByUpdate = true).Run();

        // Lot 16: started by Claude Desktop as a local MCP server, relayed to the running app.
        // No window, no single-instance lock: the app itself may already be running.
        if (args.Contains(GuitarTeacher.App.Mcp.McpStdioBridge.Argument))
        {
            Environment.Exit(GuitarTeacher.App.Mcp.McpStdioBridge.Run());
            return;
        }

        // Lot 22: the language of the interface (and the format of numbers and dates), before any text is read.
        // --lang fr|en|de|es shows the app in that language without keeping it (screen checks).
        int langAt = Array.IndexOf(args, "--lang");
        string? forcedLanguage = langAt >= 0 && langAt + 1 < args.Length ? args[langAt + 1] : null;
        GuitarTeacher.Core.Localization.Lang.Apply(forcedLanguage ?? new SettingsStore(SettingsStore.DefaultPath).Load().Language);

        // One instance only: two would fight over the audio driver (ASIO serves one program at a time).
        // Lot 25: a copy run on other data (GUITAR_TEACHER_DATA, for screen checks) has a lock of its own.
        string lockName = Core.Settings.AppDataFolder.IsRedirected
            ? @"Local\GuitarTeacher.App." + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                  System.Text.Encoding.UTF8.GetBytes(Core.Settings.AppDataFolder.Root.ToLowerInvariant())))[..16]
            : @"Local\GuitarTeacher.App";
        using var single = new Mutex(true, lockName, out bool first);
        if (!first && args.Contains(RestartArgument))
            first = WaitForPreviousInstance(single);
        if (!first)
        {
            ShowRunningInstance();
            return;
        }
        // Lot 20: the update at start-up, at most 5 s (a plain start of an installed copy only).
        var updateSettings = new SettingsStore(SettingsStore.DefaultPath).Load().Updates;
        if (StartupUpdate.ShouldCheck(args, restartedByUpdate, Updates.IsInstalled, updateSettings))
            StartupCheck = StartupUpdate.CheckAsync(Updates, StartupUpdate.Timeout).GetAwaiter().GetResult();

        var builder = BuildAvaloniaApp();
#if DEBUG
        // --show-appearance: popups drawn inside the window, so a window capture shows the picker.
        if (args.Contains("--show-appearance"))
            builder = builder.With(new Win32PlatformOptions { OverlayPopups = true });
#endif
        builder.StartWithClassicDesktopLifetime(args);
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();

    /// <summary>Lot 22: passed by the app to the copy it starts when it restarts (new language).</summary>
    public const string RestartArgument = "--restart-wait";

    /// <summary>The instance that asked for the restart is closing: wait until it is gone (20 s at most).</summary>
    private static bool WaitForPreviousInstance(Mutex single)
    {
        try
        {
            return single.WaitOne(TimeSpan.FromSeconds(20));
        }
        catch (AbandonedMutexException)
        {
            return true; // ended without releasing it: the mutex is ours anyway
        }
    }

    private static void ShowRunningInstance()
    {
        using var current = Process.GetCurrentProcess();
        foreach (var other in Process.GetProcessesByName(current.ProcessName))
        {
            using (other)
            {
                if (other.Id != current.Id && other.MainWindowHandle != IntPtr.Zero)
                {
                    ShowWindow(other.MainWindowHandle, 9); // SW_RESTORE
                    SetForegroundWindow(other.MainWindowHandle);
                    return;
                }
            }
        }
    }

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
}
