using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.App.Services;
using GuitarTeacher.Core.Settings;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.App.ViewModels;

/// <summary>
/// Lot 20: the version shown in the rail, the « Mise à jour X.Y.Z » button found by the hourly
/// check (never a forced restart: the player installs when they want), the setting that turns
/// the checks off, and the privacy notice of the first start.
/// </summary>
public sealed partial class UpdatesViewModel : ViewModelBase
{
    public const string ServerName = "guitar-teacher.cheapbutsmart.com";

    private readonly IUpdateService service;
    private readonly SettingsStore? store;

    public UpdatesViewModel(IUpdateService service, SettingsStore? store)
    {
        this.service = service;
        this.store = store;
        var saved = store?.Load().Updates ?? new UpdateSettings();
        checkForUpdates = saved.CheckForUpdates;
        // The notice concerns the installed app only: a development build never asks anything.
        noticeVisible = service.IsInstalled && !saved.NoticeSeen;
        // « Nouveautés », once after an update: an installed copy started before (the notice was
        // answered then) under another version. Not at the first start, never for a development build.
        if (service.IsInstalled && saved.LastVersion != service.CurrentVersion)
        {
            whatsNewVisible = saved.NoticeSeen;
            Save(s => s with { LastVersion = service.CurrentVersion });
        }
    }

    /// <summary>The banner that offers the « Nouveautés » page after an update.</summary>
    [ObservableProperty] private bool whatsNewVisible;

    public string WhatsNewText => Lang.F(Ui.UpdatesVm_Nouveautes, service.CurrentVersion);

    /// <summary>Opens a web page (the browser in the app, a fake in the tests).</summary>
    public Action<string> OpenUrl { get; set; } = url =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });

    [RelayCommand]
    private void OpenWhatsNew()
    {
        WhatsNewVisible = false;
        try
        {
            OpenUrl(HelpLinks.WhatsNew(Lang.Current));
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // No browser: nothing else to do, the page stays in the help.
        }
    }

    [RelayCommand]
    private void DismissWhatsNew() => WhatsNewVisible = false;

    public string VersionText => Lang.F(Ui.UpdatesVm_Version, service.CurrentVersion);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAvailable), nameof(UpdateText))]
    private string? availableVersion;

    public bool IsAvailable => AvailableVersion is not null;

    public string UpdateText => Lang.F(Ui.UpdatesVm_MiseJour, AvailableVersion);

    [ObservableProperty] private bool isInstalling;
    [ObservableProperty] private int progress;
    [ObservableProperty] private string? error;

    /// <summary>Checks on the publication server at start-up and every hour (on by default).</summary>
    [ObservableProperty] private bool checkForUpdates;

    partial void OnCheckForUpdatesChanged(bool value)
    {
        Save(s => s with { CheckForUpdates = value });
        if (!value)
            AvailableVersion = null;
    }

    /// <summary>The privacy notice, until the player has answered it once.</summary>
    [ObservableProperty] private bool noticeVisible;

    /// <summary>The checks may run: an installed copy, turned on, notice answered.</summary>
    public bool CanCheck => service.IsInstalled && CheckForUpdates && !NoticeVisible;

    /// <summary>One silent check; a failure (no network) is only kept for the tooltip.</summary>
    public async Task CheckNowAsync()
    {
        if (!CanCheck || IsInstalling)
            return;
        var check = await service.CheckAsync();
        Error = check.State == UpdateState.Failed ? check.Error : null;
        AvailableVersion = check.State == UpdateState.Available ? check.Version : null;
    }

    [RelayCommand]
    private async Task AcceptNoticeAsync()
    {
        NoticeVisible = false;
        Save(s => s with { NoticeSeen = true });
        await CheckNowAsync();
    }

    [RelayCommand]
    private void DeclineUpdates()
    {
        NoticeVisible = false;
        CheckForUpdates = false;
        Save(s => s with { NoticeSeen = true });
    }

    /// <summary>The player's click: download, then install and start the new version.</summary>
    [RelayCommand]
    private async Task InstallAsync()
    {
        if (!IsAvailable || IsInstalling)
            return;
        IsInstalling = true;
        Error = null;
        try
        {
            await service.DownloadAsync(p => Progress = p);
            service.ApplyAndRestart();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Error = Lang.F(Ui.UpdatesVm_MiseJourNPasPu, ex.Message);
        }
        finally
        {
            IsInstalling = false;
        }
    }

    private void Save(Func<UpdateSettings, UpdateSettings> change)
    {
        if (store is null)
            return;
        var all = store.Load();
        store.Save(all with { Updates = change(all.Updates) });
    }
}
