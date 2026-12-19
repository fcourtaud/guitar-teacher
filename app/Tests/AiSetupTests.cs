using System.Net;
using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Import;
using GuitarTeacher.Core.Settings;

namespace GuitarTeacher.Tests;

/// <summary>The « Modèle d'IA » screen: service, address, key (credential manager) and model.</summary>
public class AiSetupTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("gt-ai-").FullName;
    private readonly MemoryCredentialStore credentials = new();
    private readonly Dictionary<string, string> variables = [];

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private string? Env(string name) => variables.GetValueOrDefault(name);

    private SettingsStore Store() => new(Path.Combine(folder, "settings.json"));

    // Answers every request with a canned response and keeps the request for inspection.
    private sealed class CannedHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Request;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }

    private const string ModelList = "{\"data\":[{\"id\":\"claude-sonnet-5-5\"},{\"id\":\"claude-opus-5-5\"}]}";

    [Fact]
    public void ASavedKey_WinsOverTheEnvironment()
    {
        variables[RouterTabTranscriber.KeyVariable] = "from-env";
        var settings = new AiSettings { RouterUrl = "https://router.example.test/v1" };

        Assert.Equal(KeySource.Environment, AiSetup.Resolve(AiProvider.Router, settings, credentials, Env).KeySource);

        credentials.Write(AiSetup.RouterKeyTarget, "saved");
        var choice = AiSetup.Resolve(AiProvider.Router, settings, credentials, Env);
        Assert.Equal(KeySource.Saved, choice.KeySource);
        Assert.Equal("saved", choice.Key);
        Assert.True(choice.IsReady);
    }

    [Fact]
    public void ARouterWithoutAddress_IsNotReady_AndTheAnthropicApiIsUsedUntilAServiceIsChosen()
    {
        credentials.Write(AiSetup.RouterKeyTarget, "router-key");
        variables[ClaudeTabTranscriber.KeyVariable] = "anthropic-key";

        var current = AiSetup.Current(new AiSettings(), credentials, Env);
        Assert.Equal(AiProvider.Anthropic, current.Provider);
        Assert.IsType<ClaudeTabTranscriber>(AiSetup.CreateTranscriber(new AiSettings(), credentials, Env));

        // Once the router is chosen on the screen, it is used, and nothing converts until its address is set.
        Assert.Null(AiSetup.CreateTranscriber(new AiSettings { Provider = AiProvider.Router }, credentials, Env));
        var ready = AiSetup.CreateTranscriber(new AiSettings { Provider = AiProvider.Router, RouterUrl = "https://router.example.test/v1", RouterModel = "m1" },
                                              credentials, Env);
        Assert.Equal("m1", Assert.IsType<RouterTabTranscriber>(ready).Model);
    }

    [Fact]
    public void TheAnthropicModel_ComesFromTheScreen()
    {
        credentials.Write(AiSetup.AnthropicKeyTarget, "k");
        var transcriber = AiSetup.CreateTranscriber(new AiSettings { Provider = AiProvider.Anthropic, AnthropicModel = "claude-sonnet-5-5" }, credentials, Env);
        Assert.Equal("claude-sonnet-5-5", Assert.IsType<ClaudeTabTranscriber>(transcriber).Model);
    }

    [Theory]
    [InlineData("ftp://router.example.test/v1")]
    [InlineData("router.example.test")]
    [InlineData("")]
    public void OnlyAnHttpAddress_IsAccepted(string url) => Assert.Null(RouterTabTranscriber.BaseAddress(url));

    [Fact]
    public async Task TheRouterTest_ListsItsModels_WithTheBearerKey()
    {
        var handler = new CannedHandler(HttpStatusCode.OK, ModelList);
        var models = await AiConnectionTest.ListModelsAsync(AiProvider.Router, "https://router.example.test/api/v1", "k1", handler);

        Assert.Equal(["claude-opus-5-5", "claude-sonnet-5-5"], models);
        Assert.Equal("https://router.example.test/api/v1/models", handler.Request!.RequestUri!.ToString());
        Assert.Equal("Bearer k1", handler.Request.Headers.Authorization!.ToString());
    }

    [Fact]
    public async Task TheAnthropicTest_SendsTheKeyInItsHeader()
    {
        var handler = new CannedHandler(HttpStatusCode.OK, ModelList);
        await AiConnectionTest.ListModelsAsync(AiProvider.Anthropic, null, "k2", handler);

        Assert.StartsWith("https://api.anthropic.com/v1/models", handler.Request!.RequestUri!.ToString());
        Assert.Equal("k2", handler.Request.Headers.GetValues("x-api-key").Single());
        Assert.True(handler.Request.Headers.Contains("anthropic-version"));
    }

    [Fact]
    public async Task ARefusedKey_IsSaidInWords()
    {
        var error = await Assert.ThrowsAsync<TranscriptionException>(() =>
            AiConnectionTest.ListModelsAsync(AiProvider.Router, "https://router.example.test/v1", "bad", new CannedHandler(HttpStatusCode.Unauthorized, "{}")));
        Assert.Contains("Clé refusée", error.Message);
    }

    [Fact]
    public void Saving_PutsTheKeyInTheCredentialStore_NeverInTheSettingsFile()
    {
        var store = Store();
        var vm = new AiSettingsViewModel(store, credentials, Env);
        vm.SetProviderCommand.Execute("Router");
        vm.RouterUrl = "https://router.example.test/v1/";
        vm.Model = "claude-sonnet-5-5";
        vm.NewKey = "secret-key-123";

        vm.SaveCommand.Execute(null);

        Assert.Equal("secret-key-123", credentials.Read(AiSetup.RouterKeyTarget));
        Assert.Equal("", vm.NewKey);
        Assert.True(vm.HasSavedKey);
        Assert.False(vm.IsError);
        Assert.DoesNotContain("secret-key-123", File.ReadAllText(store.Path));
        var saved = store.Load().Ai;
        Assert.Equal(AiProvider.Router, saved.Provider);
        Assert.Equal("claude-sonnet-5-5", saved.RouterModel);

        vm.ForgetKeyCommand.Execute(null);
        Assert.Null(credentials.Read(AiSetup.RouterKeyTarget));
        Assert.False(vm.HasSavedKey);
    }

    [Fact]
    public void ABadAddress_IsRefused_AndNothingIsSaved()
    {
        var store = Store();
        var vm = new AiSettingsViewModel(store, credentials, Env);
        vm.SetProviderCommand.Execute("Router");
        vm.RouterUrl = "router.example.test";
        vm.NewKey = "k";

        vm.SaveCommand.Execute(null);

        Assert.True(vm.IsError);
        Assert.Null(credentials.Read(AiSetup.RouterKeyTarget));
        Assert.False(File.Exists(store.Path));
    }

    [Fact]
    public async Task TheTest_FillsTheModels_AndPickingOneSetsTheModel()
    {
        var vm = new AiSettingsViewModel(Store(), credentials, Env, new CannedHandler(HttpStatusCode.OK, ModelList));
        vm.SetProviderCommand.Execute("Anthropic");
        vm.NewKey = "k";

        await vm.TestCommand.ExecuteAsync(null);

        Assert.Equal(2, vm.Models.Count);
        Assert.True(vm.HasModels);
        Assert.False(vm.IsError); // claude-opus-5-5, the default, is served
        vm.SelectedModel = "claude-sonnet-5-5";
        Assert.Equal("claude-sonnet-5-5", vm.AnthropicModel);
    }
}
