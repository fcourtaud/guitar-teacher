using Avalonia.Controls;
using Avalonia.Threading;
using GuitarTeacher.App.Services;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.App.Views;

/// <summary>
/// Lot 20: the update found at start-up, downloaded and installed before the app opens. Any
/// failure (network lost, download too long) opens the installed version instead.
/// </summary>
public partial class UpdateWindow : Window
{
    /// <summary>A delta takes seconds; past this, the player gets the installed version and the hourly check retries.</summary>
    private static readonly TimeSpan DownloadLimit = TimeSpan.FromMinutes(3);

    private readonly IUpdateService? service;
    private readonly Action? startInstead;

    /// <summary>For the XAML previewer.</summary>
    public UpdateWindow() => InitializeComponent();

    public UpdateWindow(IUpdateService service, string version, Action startInstead) : this()
    {
        this.service = service;
        this.startInstead = startInstead;
        Heading.Text = Lang.F(Ui.UpdateWindowCs_MiseJourVersVersion, version);
        Opened += async (_, _) => await RunAsync();
    }

    private async Task RunAsync()
    {
        if (service is null)
            return;
        using var limit = new CancellationTokenSource(DownloadLimit);
        try
        {
            await service.DownloadAsync(p => Dispatcher.UIThread.Post(() => Bar.Value = p), limit.Token);
            Detail.Text = Ui.UpdateWindowCs_InstallationPuisRedemarrage;
            service.ApplyAndRestart(); // ends this process
        }
        catch (Exception)
        {
            // Started as it is; the button in the rail offers the update again later.
            startInstead?.Invoke();
            Close();
        }
    }
}
