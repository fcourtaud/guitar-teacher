using Avalonia;
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace GuitarTeacher.App;

sealed class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        // Lot 16: started by Claude Desktop as a local MCP server, relayed to the running app.
        // No window, no single-instance lock: the app itself may already be running.
        if (args.Contains(GuitarTeacher.App.Mcp.McpStdioBridge.Argument))
        {
            Environment.Exit(GuitarTeacher.App.Mcp.McpStdioBridge.Run());
            return;
        }

        // One instance only: two would fight over the audio driver (ASIO serves one program at a time).
        using var single = new Mutex(true, @"Local\GuitarTeacher.App", out bool first);
        if (!first)
        {
            ShowRunningInstance();
            return;
        }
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
