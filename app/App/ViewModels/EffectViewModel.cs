using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.Core.Audio;
using GuitarTeacher.Core.History;
using GuitarTeacher.Core.Settings;
using GuitarTeacher.Interop;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.App.ViewModels;

/// <summary>
/// Lot 8: the effect plugin (Guitar Rig) on the headphone path, its editor, and the sound kept for
/// each song. Detection never hears it: the engine analyses the raw guitar.
/// </summary>
public partial class EffectViewModel : ViewModelBase
{
    private readonly IPluginHost host;
    private readonly SettingsStore store;
    private readonly IHistory history;
    private readonly string presetFolder;

    /// <param name="presetFolder">Guitar Rig's rack presets (lot 14); the installed ones by default.</param>
    public EffectViewModel(IPluginHost host, SettingsStore store, IHistory history, string? presetFolder = null)
    {
        this.host = host;
        this.store = store;
        this.history = history;
        this.presetFolder = presetFolder ?? GuitarSounds.PresetFolder;
        pluginPath = store.Load().Effect.PluginPath;
    }

    [ObservableProperty] private string pluginPath;
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoadCommand), nameof(UnloadCommand), nameof(ShowEditorCommand))]
    private bool isLoaded;
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoadCommand), nameof(UnloadCommand), nameof(ShowEditorCommand))]
    private bool isBusy;
    [ObservableProperty] private string pluginName = "";
    [ObservableProperty] private string status = Ui.EffectVm_AucunEffetGuitareEstEntendue;
    [ObservableProperty] private bool hasError;
    [ObservableProperty] private bool bypass;

    /// <summary>Loads the plugin saved last time, if it was in use.</summary>
    public async Task StartAsync()
    {
        if (store.Load().Effect.LoadAtStartup)
            await Load();
    }

    [RelayCommand(CanExecute = nameof(CanLoad))]
    private async Task Load()
    {
        IsBusy = true;
        HasError = false;
        Status = Ui.EffectVm_ChargementEffet;
        try
        {
            await host.LoadAsync(PluginPath);
            IsLoaded = true;
            PluginName = Path.GetFileNameWithoutExtension(PluginPath);
            Status = Lang.F(Ui.EffectVm_ChargeSonCasquePasseEffet, PluginName);
            Save(e => e with { PluginPath = PluginPath, LoadAtStartup = true });
        }
        catch (EngineException ex)
        {
            IsLoaded = false;
            HasError = true;
            Status = Lang.F(Ui.EffectVm_ChargementImpossible, ex.Message);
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
            PluginName = "";
            Status = Ui.EffectVm_AucunEffetGuitareEstEntendue;
            Save(e => e with { LoadAtStartup = false });
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Releases the plugin when the app closes, keeping "load at startup" as it is.</summary>
    public async Task ReleaseForExitAsync()
    {
        if (IsLoaded)
            await host.UnloadAsync();
        IsLoaded = false;
    }

    [RelayCommand(CanExecute = nameof(CanUseLoaded))]
    private async Task ShowEditor()
    {
        try
        {
            await host.ShowEditorAsync(true);
        }
        catch (EngineException ex)
        {
            HasError = true;
            Status = ex.Message;
        }
    }

    private bool CanUseLoaded() => !IsBusy && IsLoaded;

    partial void OnBypassChanged(bool value) => host.SetBypass(value);

    // --- Sound per song ---------------------------------------------------------------------------

    public bool HasPreset(string songPath) => history.GetPreset(songPath) is not null;

    /// <summary>The effect state kept with this song, or null.</summary>
    public byte[]? KeptSound(string songPath) => history.GetPreset(songPath);

    /// <summary>Keeps the current effect settings for this song; false when no effect is loaded.</summary>
    public async Task<bool> SavePresetAsync(string songPath, string title)
    {
        if (!IsLoaded)
            return false;
        history.SetPreset(songPath, title, await host.GetStateAsync());
        return true;
    }

    /// <summary>Restores the sound kept for this song, if any and if the effect is loaded.</summary>
    public async Task<bool> ApplyPresetAsync(string songPath)
    {
        if (!IsLoaded || history.GetPreset(songPath) is not { } preset)
            return false;
        await host.SetStateAsync(preset);
        return true;
    }

    // --- Ready-made sounds (lot 14) ----------------------------------------------------------------

    /// <summary>
    /// Puts one of the ready-made sounds in Guitar Rig: its factory rack preset replaces the rack of
    /// the current state. False when no effect is loaded.
    /// </summary>
    /// <exception cref="IOException">The preset file is missing.</exception>
    /// <exception cref="FormatException">The state or the preset is not in Guitar Rig's format.</exception>
    public async Task<bool> ApplySoundAsync(GuitarSound sound)
    {
        if (!IsLoaded)
            return false;
        byte[] preset = await File.ReadAllBytesAsync(GuitarSounds.PresetPath(sound, presetFolder));
        byte[] state = await host.GetStateAsync();
        await host.SetStateAsync(GuitarRigState.WithRackPreset(state, preset));
        return true;
    }

    private void Save(Func<EffectSettings, EffectSettings> change)
    {
        var current = store.Load();
        store.Save(current with { Effect = change(current.Effect) });
    }
}
