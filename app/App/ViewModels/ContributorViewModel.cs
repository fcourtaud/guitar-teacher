using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.App.Services;
using GuitarTeacher.Core.Import;
using GuitarTeacher.Core.History;
using GuitarTeacher.Core.Settings;
using GuitarTeacher.Interop;

namespace GuitarTeacher.App.ViewModels;

/// <summary>
/// Lot 17: the "mode contributeur" panel of the audio screen: on or off, the sessions waiting to be
/// sent, and "Exporter pour le développeur", which writes them in one zip on the desktop.
/// Lot 21: or « Envoyer automatiquement mes séances au développeur », with a contributor code kept in
/// the Windows credential manager: each session then goes to the depot when no song plays.
/// </summary>
public sealed partial class ContributorViewModel : ObservableObject
{
    private readonly SettingsStore store;
    private readonly Func<string> exportFolder;

    public ContributorViewModel(SettingsStore store, IAudioEngine engine, Func<bool> isAudioOpen, Func<double?> latencySeconds,
                                Func<double> lowestHz, string? folder = null, bool? installedCopy = null,
                                Func<string>? exportFolder = null, ICredentialStore? credentials = null,
                                HttpMessageHandler? handler = null, Func<bool>? isPlaying = null)
    {
        this.store = store;
        this.isPlaying = isPlaying ?? (() => false);
        this.exportFolder = exportFolder ?? (() => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        // Never chosen: off. Since the public distribution (lot 20) nothing is recorded unless the
        // player turns it on (the teacher does it in the Audio screen); the tests can force a default.
        enabled = store.Load().Contributor?.Enabled ?? installedCopy ?? false;
        Recorder = new ContributorRecorder(engine, () => Enabled, isAudioOpen, latencySeconds, lowestHz, folder);
        Recorder.SessionsChanged += Refresh;
        var saved = store.Load().Contributor ?? new ContributorSettings();
        autoUpload = saved.AutoUpload;
        uploaded = saved.Uploaded;
        this.credentials = credentials ?? new MemoryCredentialStore();
        Uploader = new ContributorUploader(Recorder, this.credentials,
            () => Uri.TryCreate(store.Load().Contributor?.UploadUrl, UriKind.Absolute, out var url) ? url : ContributorUploader.DefaultDepot,
            handler);
        hasCode = Uploader.HasCode;
        Refresh();
    }

    private readonly Func<bool> isPlaying;
    private readonly ICredentialStore credentials;
    private CancellationTokenSource? sending;
    private int uploaded;

    /// <summary>Lot 21: the automatic sending to the developer's depot.</summary>
    public ContributorUploader Uploader { get; }

    [ObservableProperty] private bool autoUpload;
    [ObservableProperty] private bool hasCode;
    [ObservableProperty] private bool isSending;
    [ObservableProperty] private string newCode = "";
    [ObservableProperty] private string uploadText = "";
    [ObservableProperty] private bool uploadError;

    /// <summary>True when the last round failed in a way a later try may fix (the app retries then).</summary>
    public bool RetryLater { get; private set; }

    partial void OnAutoUploadChanged(bool value)
    {
        Save(s => s with { AutoUpload = value });
        if (!value)
            PauseSending();
        Refresh();
    }

    private void Save(Func<ContributorSettings, ContributorSettings> change)
    {
        var all = store.Load();
        store.Save(all with { Contributor = change(all.Contributor ?? new ContributorSettings { Enabled = Enabled }) });
    }

    /// <summary>Keeps the code typed in the Windows credential manager (never in a file).</summary>
    [RelayCommand]
    private void SaveCode()
    {
        if (string.IsNullOrWhiteSpace(NewCode))
            return;
        try
        {
            credentials.Write(ContributorUploader.CodeTarget, NewCode.Trim());
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Report($"Le code n'a pas pu être enregistré : {ex.Message}", error: true);
            return;
        }
        NewCode = "";
        HasCode = true;
        Report("Code enregistré dans le Gestionnaire d'identifiants de Windows.", error: false);
    }

    [RelayCommand]
    private void ForgetCode()
    {
        try
        {
            credentials.Delete(ContributorUploader.CodeTarget);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Report($"Le code n'a pas pu être retiré : {ex.Message}", error: true);
            return;
        }
        HasCode = false;
        AutoUpload = false;
        Report("Code retiré : plus aucun envoi automatique.", error: false);
    }

    /// <summary>Asks the depot whether the code (typed, else saved) is known. Sends nothing.</summary>
    [RelayCommand]
    private async Task TestCodeAsync()
    {
        string? code = !string.IsNullOrWhiteSpace(NewCode) ? NewCode.Trim() : SafeRead();
        if (code is null)
        {
            Report("Saisir le code remis par le développeur.", error: true);
            return;
        }
        Report("Test en cours…", error: false);
        string? problem = await Uploader.PingAsync(code);
        Report(problem ?? "Code reconnu par le serveur.", error: problem is not null);
    }

    private string? SafeRead()
    {
        try
        {
            return credentials.Read(ContributorUploader.CodeTarget);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    /// Sends the sessions waiting, when the automatic sending is on, a code is saved and no song plays.
    /// Called after a session, at start-up and now and then by the app; a song starting pauses it.
    /// </summary>
    public async Task TrySendAsync()
    {
        if (!AutoUpload || !HasCode || IsSending || isPlaying() || PendingCount == 0)
            return;
        sending = new CancellationTokenSource();
        IsSending = true;
        Report("Envoi au développeur…", error: false);
        try
        {
            var round = await Uploader.SendPendingAsync(sending.Token);
            if (round.Sent > 0)
            {
                uploaded += round.Sent;
                Save(s => s with { Uploaded = uploaded });
            }
            RetryLater = round.RetryLater;
            Report(round.Error ?? "", error: round.Error is not null);
        }
        finally
        {
            IsSending = false;
            sending.Dispose();
            sending = null;
            Refresh();
        }
    }

    /// <summary>A song starts: the sending stops at once and resumes later.</summary>
    public void PauseSending() => sending?.Cancel();

    private void Report(string text, bool error)
    {
        UploadText = text;
        UploadError = error;
    }

    public ContributorRecorder Recorder { get; }

    [ObservableProperty] private bool enabled;
    [ObservableProperty] private string pendingText = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    private int pendingCount;

    partial void OnEnabledChanged(bool value)
    {
        Save(s => s with { Enabled = value });
        Refresh();
    }

    private void Refresh()
    {
        PendingCount = Recorder.PendingSessions().Count;
        PendingText = PendingCount switch
        {
            _ when AutoUpload && HasCode => $"Envoi automatique : {Plural(uploaded, "séance envoyée", "séances envoyées")}, {PendingCount} en attente.",
            0 when Enabled => "Chaque séance de l'écran Morceau est enregistrée. Aucune à envoyer.",
            0 => "Mode contributeur coupé : rien n'est enregistré.",
            1 => "1 séance à envoyer : « Exporter pour le développeur ».",
            var n => $"{n} séances à envoyer : « Exporter pour le développeur ».",
        };
    }

    /// <summary>The code field's hint: whether a code is already kept.</summary>
    public static Avalonia.Data.Converters.IValueConverter CodeWatermark { get; } =
        new Avalonia.Data.Converters.FuncValueConverter<bool, string>(has => has ? "Code enregistré (saisir pour le remplacer)" : "Coller le code ici");

    private static string Plural(int n, string one, string many) => n <= 1 ? $"{n} {one}" : $"{n} {many}";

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
