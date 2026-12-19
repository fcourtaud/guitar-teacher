using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.Core.Import;
using GuitarTeacher.Core.Settings;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.App.ViewModels;

/// <summary>
/// The « Modèle d'IA » screen, opened from the editor: which service converts a sheet (an
/// OpenAI-compatible router or the Anthropic API), the router's address, the key and the model.
/// The key goes to the Windows credential manager and is never shown again, nor written to a file.
/// </summary>
public sealed partial class AiSettingsViewModel : ViewModelBase
{
    private readonly SettingsStore? store;
    private readonly ICredentialStore credentials;
    private readonly Func<string, string?> environment;
    private readonly HttpMessageHandler? handler;

    public AiSettingsViewModel(SettingsStore? store, ICredentialStore credentials, Func<string, string?>? environment = null,
                               HttpMessageHandler? handler = null)
    {
        this.store = store;
        this.credentials = credentials;
        this.environment = environment ?? AiSetup.ReadEnvironment;
        this.handler = handler;
        Models.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasModels));
        Reload();
    }

    /// <summary>Back to the editor.</summary>
    public event Action? BackRequested;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRouter), nameof(IsAnthropic), nameof(Model), nameof(KeyState), nameof(HasSavedKey),
                              nameof(KeyHint), nameof(ServiceHint))]
    private AiProvider provider;

    public bool IsRouter => Provider == AiProvider.Router;
    public bool IsAnthropic => Provider == AiProvider.Anthropic;

    [ObservableProperty] private string routerUrl = "";
    [ObservableProperty] private string routerModel = ClaudeTabTranscriber.DefaultModel;
    [ObservableProperty] private string anthropicModel = ClaudeTabTranscriber.DefaultModel;

    /// <summary>A key being typed; emptied once saved. The saved key is never read back into the screen.</summary>
    [ObservableProperty] private string newKey = "";

    [ObservableProperty] private string status = "";
    [ObservableProperty] private bool isError;
    [ObservableProperty] private bool isTesting;

    /// <summary>The models the service answered with on the last test; picking one sets the model.</summary>
    public ObservableCollection<string> Models { get; } = [];

    public bool HasModels => Models.Count > 0;

    [ObservableProperty] private string? selectedModel;

    partial void OnSelectedModelChanged(string? value)
    {
        if (value is not null)
            Model = value;
    }

    /// <summary>The model of the service shown.</summary>
    public string Model
    {
        get => IsRouter ? RouterModel : AnthropicModel;
        set
        {
            if (IsRouter)
                RouterModel = value;
            else
                AnthropicModel = value;
            OnPropertyChanged();
        }
    }

    private AiChoice Shown => AiSetup.Resolve(Provider, Settings(), credentials, environment);

    public bool HasSavedKey => Shown.KeySource == KeySource.Saved;

    /// <summary>Where the key of the service shown comes from, in words.</summary>
    public string KeyState => Shown.KeySource switch
    {
        KeySource.Saved => Ui.AiSettingsVm_CleEnregistreeDansGestionnaireIdentifian,
        KeySource.Environment => Lang.F(Ui.AiSettingsVm_CleLueDansVariableEnvironnement, AiSetup.KeyVariable(Provider)),
        _ => Ui.AiSettingsVm_AucuneCleService,
    };

    public string KeyHint => HasSavedKey ? Ui.AiSettingsVm_NouvelleCleRemplacerCelleEnregistree : Ui.AiSettingsVm_CleApi;

    public string ServiceHint => IsRouter
        ? Ui.AiSettingsVm_RouteurCompatibleOpenaiPostChat
        : Ui.AiSettingsVm_ApiAnthropicAvecTaPropre;

    /// <summary>The service a conversion uses now, for the editor and the header of this screen.</summary>
    public string Summary
    {
        get
        {
            var current = AiSetup.Current(store?.Load().Ai ?? new AiSettings(), credentials, environment);
            string service = current.Provider == AiProvider.Router ? Ui.AiSettingsVm_Routeur : Ui.AiSettingsVm_ApiAnthropic;
            return current.IsReady ? Lang.F(Ui.AiSettingsVm_ConversionModele, service, current.Model) : Ui.AiSettingsVm_AucunModeleIaPretConversion;
        }
    }

    [RelayCommand]
    private void SetProvider(string name)
    {
        if (Enum.TryParse<AiProvider>(name, out var chosen))
        {
            Provider = chosen;
            Models.Clear();
            SelectedModel = null;
            Report("", error: false);
        }
    }

    /// <summary>Saves the service, the address and the model; a typed key goes to the credential manager.</summary>
    [RelayCommand]
    private void Save()
    {
        if (IsRouter && !string.IsNullOrWhiteSpace(RouterUrl) && RouterTabTranscriber.BaseAddress(RouterUrl) is null)
        {
            Report(Ui.AiSettingsVm_AdresseRouteurNEstPas, error: true);
            return;
        }
        try
        {
            if (!string.IsNullOrWhiteSpace(NewKey))
                credentials.Write(AiSetup.KeyTarget(Provider), NewKey.Trim());
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Report(Lang.F(Ui.AiSettingsVm_CleNPasPuEtre, ex.Message), error: true);
            return;
        }
        NewKey = "";
        if (store is not null)
        {
            var all = store.Load();
            store.Save(all with { Ai = Settings() });
        }
        Refresh();
        var choice = Shown;
        Report(choice.IsReady ? Lang.F(Ui.AiSettingsVm_Enregistre, Summary) : (choice.Key is null ? Ui.AiSettingsVm_EnregistreManqueCle : Ui.AiSettingsVm_EnregistreManqueAdresse),
               error: !choice.IsReady);
    }

    [RelayCommand]
    private void ForgetKey()
    {
        try
        {
            credentials.Delete(AiSetup.KeyTarget(Provider));
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Report(Lang.F(Ui.AiSettingsVm_CleNPasPuEtre2, ex.Message), error: true);
            return;
        }
        Refresh();
        Report(Shown.KeySource == KeySource.Environment
            ? Lang.F(Ui.AiSettingsVm_CleRetireeWindowsVariableReste, AiSetup.KeyVariable(Provider))
            : Ui.AiSettingsVm_CleRetireeWindows, error: false);
    }

    /// <summary>Asks the service for its models (free): checks the address and the key, and fills the list.</summary>
    [RelayCommand]
    private async Task TestAsync()
    {
        string? key = !string.IsNullOrWhiteSpace(NewKey) ? NewKey.Trim() : Shown.Key;
        if (key is null)
        {
            Report(Ui.AiSettingsVm_SaisirCleAvantTester, error: true);
            return;
        }
        IsTesting = true;
        Report(Ui.AiSettingsVm_TestCours, error: false);
        try
        {
            var models = await AiConnectionTest.ListModelsAsync(Provider, RouterUrl, key, handler);
            Models.Clear();
            foreach (var id in models)
                Models.Add(id);
            bool served = models.Contains(Model);
            Report(served || models.Count == 0
                ? (served ? Lang.F(Ui.AiSettingsVm_ConnexionReussieModelesDont, models.Count, Model) : Lang.F(Ui.AiSettingsVm_ConnexionReussieModeles, models.Count))
                : Lang.F(Ui.AiSettingsVm_ConnexionReussieMaisModeleN, Model),
                error: !served && models.Count > 0);
        }
        catch (TranscriptionException ex)
        {
            Report(ex.Message, error: true);
        }
        finally
        {
            IsTesting = false;
        }
    }

    [RelayCommand]
    private void Back() => BackRequested?.Invoke();

    /// <summary>Shows what is saved (when the screen opens).</summary>
    public void Reload()
    {
        var saved = store?.Load().Ai ?? new AiSettings();
        var current = AiSetup.Current(saved, credentials, environment);
        RouterUrl = saved.RouterUrl ?? environment(RouterTabTranscriber.UrlVariable) ?? "";
        RouterModel = saved.RouterModel ?? environment(RouterTabTranscriber.ModelVariable) ?? RouterTabTranscriber.DefaultModel;
        AnthropicModel = saved.AnthropicModel ?? ClaudeTabTranscriber.DefaultModel;
        Provider = saved.Provider ?? current.Provider;
        NewKey = "";
        Models.Clear();
        Report("", error: false);
        Refresh();
    }

    private AiSettings Settings() => new()
    {
        Provider = Provider,
        RouterUrl = string.IsNullOrWhiteSpace(RouterUrl) ? null : RouterUrl.Trim(),
        RouterModel = string.IsNullOrWhiteSpace(RouterModel) ? null : RouterModel.Trim(),
        AnthropicModel = string.IsNullOrWhiteSpace(AnthropicModel) ? null : AnthropicModel.Trim(),
    };

    private void Refresh()
    {
        OnPropertyChanged(nameof(KeyState));
        OnPropertyChanged(nameof(HasSavedKey));
        OnPropertyChanged(nameof(KeyHint));
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(Model));
    }

    private void Report(string text, bool error)
    {
        Status = text;
        IsError = error;
    }
}
