using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.App.Services;
using GuitarTeacher.Core.History;
using GuitarTeacher.Core.Settings;
using GuitarTeacher.Interop;

namespace GuitarTeacher.App.ViewModels;

/// <summary>
/// Lot 17: the "mode contributeur" panel of the audio screen: on or off, the sessions waiting to be
/// sent, and "Exporter pour le développeur", which writes them in one zip on the desktop.
/// </summary>
public sealed partial class ContributorViewModel : ObservableObject
{
    private readonly SettingsStore store;
    private readonly Func<string> exportFolder;

    public ContributorViewModel(SettingsStore store, IAudioEngine engine, Func<bool> isAudioOpen, Func<double?> latencySeconds,
                                Func<double> lowestHz, string? folder = null, bool? installedCopy = null,
                                Func<string>? exportFolder = null)
    {
        this.store = store;
        this.exportFolder = exportFolder ?? (() => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        // Never chosen: off. Since the public distribution (lot 20) nothing is recorded unless the
        // player turns it on (the teacher does it in the Audio screen); the tests can force a default.
        enabled = store.Load().Contributor?.Enabled ?? installedCopy ?? false;
        Recorder = new ContributorRecorder(engine, () => Enabled, isAudioOpen, latencySeconds, lowestHz, folder);
        Recorder.SessionsChanged += Refresh;
        Refresh();
    }

    public ContributorRecorder Recorder { get; }

    [ObservableProperty] private bool enabled;
    [ObservableProperty] private string pendingText = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    private int pendingCount;

    partial void OnEnabledChanged(bool value)
    {
        store.Save(store.Load() with { Contributor = new ContributorSettings { Enabled = value } });
        Refresh();
    }

    private void Refresh()
    {
        PendingCount = Recorder.PendingSessions().Count;
        PendingText = PendingCount switch
        {
            0 when Enabled => "Chaque séance de l'écran Morceau est enregistrée. Aucune à envoyer.",
            0 => "Mode contributeur coupé : rien n'est enregistré.",
            1 => "1 séance à envoyer : « Exporter pour le développeur ».",
            var n => $"{n} séances à envoyer : « Exporter pour le développeur ».",
        };
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private void Export()
    {
        try
        {
            if (Recorder.Export(exportFolder()) is not { } zip)
                return;
            PendingText = $"Écrit sur le Bureau : {Path.GetFileName(zip)}. À remettre au développeur.";
            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{zip}\"") { UseShellExecute = true });
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                // The zip is written; the folder just does not open.
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            PendingText = $"Export impossible : {ex.Message}";
        }
    }

    private bool CanExport() => PendingCount > 0;
}
