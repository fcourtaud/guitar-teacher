using GuitarTeacher.Core.Settings;

namespace GuitarTeacher.Core.Import;

/// <summary>Where the API keys are kept: the Windows credential manager in the app, a dictionary in the tests.</summary>
public interface ICredentialStore
{
    string? Read(string target);
    void Write(string target, string secret);
    void Delete(string target);
}

/// <summary>Where a key came from, for the screen (the key itself is never shown).</summary>
public enum KeySource
{
    None,
    /// <summary>Kept in the Windows credential manager by the « Modèle d'IA » screen.</summary>
    Saved,
    /// <summary>Read from a user environment variable (GT_ROUTER_API_KEY, ANTHROPIC_API_KEY).</summary>
    Environment,
}

/// <summary>The service a conversion will use, as resolved from the screen, the saved keys and the environment.</summary>
public sealed record AiChoice(AiProvider Provider, string? Url, string Model, string? Key, KeySource KeySource)
{
    /// <summary>Everything needed to convert: a key, and for the router a valid address.</summary>
    public bool IsReady => Key is not null && (Provider == AiProvider.Anthropic || RouterTabTranscriber.BaseAddress(Url) is not null);
}

/// <summary>
/// Resolves the vision model of a conversion. What the « Modèle d'IA » screen saved wins; the user
/// environment variables (GT_ROUTER_*, ANTHROPIC_API_KEY) are the fallback, as before that screen.
/// </summary>
public static class AiSetup
{
    public const string RouterKeyTarget = "GuitarTeacher/router-api-key";
    public const string AnthropicKeyTarget = "GuitarTeacher/anthropic-api-key";

    /// <summary>The process environment, else the user's (set with setx after the app started).</summary>
    public static string? ReadEnvironment(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value
        : Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.User) is { Length: > 0 } user ? user
        : null;

    public static string KeyTarget(AiProvider provider) =>
        provider == AiProvider.Router ? RouterKeyTarget : AnthropicKeyTarget;

    public static string KeyVariable(AiProvider provider) =>
        provider == AiProvider.Router ? RouterTabTranscriber.KeyVariable : ClaudeTabTranscriber.KeyVariable;

    /// <summary>The settings of one service, whether or not it is the one chosen.</summary>
    public static AiChoice Resolve(AiProvider provider, AiSettings settings, ICredentialStore credentials, Func<string, string?> environment)
    {
        string? saved = Safe(() => credentials.Read(KeyTarget(provider)));
        string? fromEnvironment = environment(KeyVariable(provider));
        string? key = saved ?? fromEnvironment;
        var source = saved is not null ? KeySource.Saved : fromEnvironment is not null ? KeySource.Environment : KeySource.None;
        return provider == AiProvider.Router
            ? new AiChoice(provider, Blank(settings.RouterUrl) ?? environment(RouterTabTranscriber.UrlVariable),
                           Blank(settings.RouterModel) ?? environment(RouterTabTranscriber.ModelVariable) ?? RouterTabTranscriber.DefaultModel,
                           key, source)
            : new AiChoice(provider, null, Blank(settings.AnthropicModel) ?? ClaudeTabTranscriber.DefaultModel, key, source);
    }

    /// <summary>The service chosen on the screen; until then the router when it is ready, else the Anthropic API.</summary>
    public static AiChoice Current(AiSettings settings, ICredentialStore credentials, Func<string, string?> environment)
    {
        if (settings.Provider is { } chosen)
            return Resolve(chosen, settings, credentials, environment);
        var router = Resolve(AiProvider.Router, settings, credentials, environment);
        return router.IsReady ? router : Resolve(AiProvider.Anthropic, settings, credentials, environment);
    }

    /// <summary>The transcriber for the current choice, or null when it lacks a key or an address.</summary>
    public static ITabTranscriber? CreateTranscriber(AiSettings settings, ICredentialStore credentials, Func<string, string?> environment)
    {
        var choice = Current(settings, credentials, environment);
        if (!choice.IsReady)
            return null;
        return choice.Provider == AiProvider.Router
            ? RouterTabTranscriber.Create(choice.Url!, choice.Key!, choice.Model)
            : new ClaudeTabTranscriber(choice.Key!, choice.Model);
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // A credential store that cannot be read (no Windows session vault) is the same as no key.
    private static string? Safe(Func<string?> read)
    {
        try
        {
            return read() is { Length: > 0 } value ? value : null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }
}

/// <summary>Keys kept in memory only: the XAML previewer and the tests.</summary>
public sealed class MemoryCredentialStore : ICredentialStore
{
    private readonly Dictionary<string, string> secrets = [];

    public string? Read(string target) => secrets.GetValueOrDefault(target);
    public void Write(string target, string secret) => secrets[target] = secret;
    public void Delete(string target) => secrets.Remove(target);
}
