using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.Core.Settings;
using GuitarTeacher.Interop;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.App.ViewModels;

/// <summary>
/// Lot 13: the VST3 instrument (Kontakt with a guitar library) that plays the song for "Entendre la
/// partition", instead of the guide's own notes. Its sound is chosen in its own window and kept in
/// <see cref="InstrumentSettings.StatePath"/> when that window closes. It goes straight to the
/// headphones: the guitar library has its own amp, Guitar Rig stays for the user's guitar.
/// </summary>
public partial class InstrumentViewModel : ViewModelBase
{
    private readonly IInstrumentHost host;
    private readonly SettingsStore store;
    private readonly string statePath;

    public InstrumentViewModel(IInstrumentHost host, SettingsStore store, string? statePath = null)
    {
        this.host = host;
        this.store = store;
        this.statePath = statePath ?? InstrumentSettings.StatePath;
        pluginPath = store.Load().Instrument.PluginPath;
    }

    [ObservableProperty] private string pluginPath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SourceText))]
    [NotifyCanExecuteChangedFor(nameof(LoadCommand), nameof(UnloadCommand), nameof(ChooseSoundCommand))]
    private bool isLoaded;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoadCommand), nameof(UnloadCommand), nameof(ChooseSoundCommand))]
    private bool isBusy;

    [ObservableProperty] private string status = Ui.InstrumentVm_AucunInstrumentPartitionEstJouee;
    [ObservableProperty] private bool hasError;

    public string PluginName => Path.GetFileNameWithoutExtension(PluginPath);

    /// <summary>What plays the song, for the song screen.</summary>
    public string SourceText => IsLoaded ? Lang.F(Ui.InstrumentVm_PartitionPlugin, PluginName) : Ui.InstrumentVm_PartitionNotesFreepats;

    /// <summary>
    /// Loads the instrument and its sound at start-up, when it is in use, installed and has a kept
    /// sound. Without a kept sound (a new computer with Kontakt installed), an empty instrument would
    /// play the song silently: the FreePats notes play it until "Charger" and "Choisir le son".
    /// </summary>
    public async Task StartAsync()
    {
        if (store.Load().Instrument.Enabled && (File.Exists(PluginPath) || Directory.Exists(PluginPath))
            && File.Exists(statePath))
            await Load();
    }

    [RelayCommand(CanExecute = nameof(CanLoad))]
    private async Task Load()
    {
        IsBusy = true;
        HasError = false;
        Status = Lang.F(Ui.InstrumentVm_ChargementSonSon, PluginName);
        try
        {
            await host.LoadAsync(PluginPath);
            if (File.Exists(statePath))
                await host.SetStateAsync(await File.ReadAllBytesAsync(statePath));
            IsLoaded = true;
            Status = File.Exists(statePath)
                ? Lang.F(Ui.InstrumentVm_JouePartitionAvecSonMemorise, PluginName)
                : Lang.F(Ui.InstrumentVm_ChargeSansSonChoisirSon, PluginName);
            Save(i => i with { PluginPath = PluginPath, Enabled = true });
        }
        catch (Exception ex) when (ex is EngineException or IOException or UnauthorizedAccessException)
        {
            IsLoaded = false;
            HasError = true;
            Status = Lang.F(Ui.InstrumentVm_InstrumentNonCharge, ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanLoad() => !IsBusy && !IsLoaded;

    [RelayCommand(CanExecute = nameof(CanUseLoaded))]
    private async Task Unload()
    {
        IsBusy = true;
        try
        {
            await host.UnloadAsync();
            IsLoaded = false;
            Status = Ui.InstrumentVm_AucunInstrumentPartitionEstJouee;
            Save(i => i with { Enabled = false });
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Opens the instrument's window; its sound is kept when the window closes.</summary>
    [RelayCommand(CanExecute = nameof(CanUseLoaded))]
    private async Task ChooseSound()
    {
        try
        {
            await host.ShowEditorAsync(true);
            Status = Lang.F(Ui.InstrumentVm_ChoisisSonDansFenetreIl, PluginName);
            while (await host.IsEditorVisibleAsync())
                await Task.Delay(500);
            await SaveSoundAsync();
        }
        catch (Exception ex) when (ex is EngineException or IOException or UnauthorizedAccessException)
        {
            HasError = true;
            Status = ex.Message;
        }
    }

    private bool CanUseLoaded() => !IsBusy && IsLoaded;

    private async Task SaveSoundAsync()
    {
        if (!IsLoaded)
            return;
        var state = await host.GetStateAsync();
        Directory.CreateDirectory(Path.GetDirectoryName(statePath)!);
        await File.WriteAllBytesAsync(statePath, state);
        Status = Lang.F(Ui.InstrumentVm_SonMemoriseIlJouePartition, PluginName);
    }

    /// <summary>Releases the instrument when the app closes, keeping its use for the next start.</summary>
    public async Task ReleaseForExitAsync()
    {
        if (IsLoaded)
            await host.UnloadAsync();
        IsLoaded = false;
    }

    private void Save(Func<InstrumentSettings, InstrumentSettings> change)
    {
        var current = store.Load();
        store.Save(current with { Instrument = change(current.Instrument) });
    }
}
