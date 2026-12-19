using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.Core.Import;
using GuitarTeacher.Core.Settings;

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
        KeySource.Saved => "Clé enregistrée dans le Gestionnaire d'identifiants de Windows.",
        KeySource.Environment => $"Clé lue dans la variable d'environnement {AiSetup.KeyVariable(Provider)}.",
        _ => "Aucune clé pour ce service.",
    };

    public string KeyHint => HasSavedKey ? "Nouvelle clé (pour remplacer celle enregistrée)" : "Clé d'API";

    public string ServiceHint => IsRouter
        ? "Un routeur compatible OpenAI (POST chat/completions). Son adresse se termine en général par /v1/."
        : "L'API d'Anthropic, avec ta propre clé (console.anthropic.com).";

    /// <summary>The service a conversion uses now, for the editor and the header of this screen.</summary>
    public string Summary
    {
        get
        {
            var current = AiSetup.Current(store?.Load().Ai ?? new AiSettings(), credentials, environment);
            string service = current.Provider == AiProvider.Router ? "routeur" : "API Anthropic";
            return current.IsReady ? $"Conversion par {service}, modèle {current.Model}." : "Aucun modèle d'IA prêt : la conversion est impossible.";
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
            Report("L'adresse du routeur n'est pas valable : elle doit commencer par https://.", error: true);
            return;
        }
        try
        {
            if (!string.IsNullOrWhiteSpace(NewKey))
                credentials.Write(AiSetup.KeyTarget(Provider), NewKey.Trim());
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Report($"La clé n'a pas pu être enregistrée dans Windows : {ex.Message}", error: true);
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
        Report(choice.IsReady ? $"Enregistré. {Summary}" : $"Enregistré, mais il manque {(choice.Key is null ? "la clé" : "l'adresse du routeur")}.",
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
            Report($"La clé n'a pas pu être retirée : {ex.Message}", error: true);
            return;
        }
        Refresh();
        Report(Shown.KeySource == KeySource.Environment
            ? $"Clé retirée de Windows. La variable {AiSetup.KeyVariable(Provider)} reste utilisée."
            : "Clé retirée de Windows.", error: false);
    }

    /// <summary>Asks the service for its models (free): checks the address and the key, and fills the list.</summary>
    [RelayCommand]
    private async Task TestAsync()
    {
        string? key = !string.IsNullOrWhiteSpace(NewKey) ? NewKey.Trim() : Shown.Key;
        if (key is null)
        {
            Report("Saisir une clé avant de tester.", error: true);
            return;
        }
        IsTesting = true;
        Report("Test en cours…", error: false);
        try
        {
            var models = await AiConnectionTest.ListModelsAsync(Provider, RouterUrl, key, handler);
            Models.Clear();
            foreach (var id in models)
                Models.Add(id);
            bool served = models.Contains(Model);
            Report(served || models.Count == 0
                ? $"Connexion réussie : {models.Count} modèles proposés{(served ? $", dont {Model}" : "")}."
                : $"Connexion réussie, mais le modèle {Model} n'est pas proposé : en choisir un dans la liste.",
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
