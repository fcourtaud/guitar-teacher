using System.Reflection;
using GuitarTeacher.Core.Settings;
using Velopack;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.App.Services;

public enum UpdateState
{
    /// <summary>Not an installed copy (a development build), or checks turned off.</summary>
    Unavailable,
    UpToDate,
    Available,
    Failed,
}

/// <summary>The answer of one check: a newer version, or why there is none.</summary>
public sealed record UpdateCheck(UpdateState State, string? Version = null, string? Error = null);

/// <summary>Lot 20: the app's updates (Velopack in the app, fakes in the tests).</summary>
public interface IUpdateService
{
    /// <summary>Installed by the Velopack setup (false for a development build).</summary>
    bool IsInstalled { get; }

    string CurrentVersion { get; }

    Task<UpdateCheck> CheckAsync(CancellationToken cancellation = default);

    /// <summary>Downloads the version found by the last check (deltas when possible).</summary>
    Task DownloadAsync(Action<int>? progress, CancellationToken cancellation = default);

    /// <summary>Installs the downloaded version and starts it again (without arguments).</summary>
    void ApplyAndRestart();
}

/// <summary>
/// Velopack: the feed of the publication server. The <see cref="UpdateManager"/> is created at the
/// first question only: outside an installed copy it cannot work, and nothing must fail at start-up.
/// </summary>
public sealed class VelopackUpdateService : IUpdateService
{
    public const string FeedUrl = "https://guitar-teacher.cheapbutsmart.com/maj/win";

    private readonly Lazy<UpdateManager?> manager = new(Create);
    private UpdateInfo? found;

    private static UpdateManager? Create()
    {
        try
        {
            var created = new UpdateManager(FeedUrl);
            return created.IsInstalled ? created : null;
        }
        catch (Exception)
        {
            return null; // no Velopack locator: a development build
        }
    }

    public bool IsInstalled => manager.Value is not null;

    public string CurrentVersion => manager.Value?.CurrentVersion?.ToString() ?? AssemblyVersion;

    /// <summary>The version this build carries (-p:Version of the release), without the commit suffix.</summary>
    public static string AssemblyVersion { get; } =
        (Assembly.GetEntryAssembly() ?? typeof(VelopackUpdateService).Assembly)
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";

    public async Task<UpdateCheck> CheckAsync(CancellationToken cancellation = default)
    {
        if (manager.Value is not { } updates)
            return new UpdateCheck(UpdateState.Unavailable);
        try
        {
            var info = await updates.CheckForUpdatesAsync().WaitAsync(cancellation).ConfigureAwait(false);
            found = info;
            return info is null
                ? new UpdateCheck(UpdateState.UpToDate)
                : new UpdateCheck(UpdateState.Available, info.TargetFullRelease.Version.ToString());
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new UpdateCheck(UpdateState.Failed, Error: ex.Message);
        }
    }

    public Task DownloadAsync(Action<int>? progress, CancellationToken cancellation = default) =>
        manager.Value is { } updates && found is { } info
            ? updates.DownloadUpdatesAsync(info, progress, cancellation)
            : throw new InvalidOperationException("No update was found to download.");

    public void ApplyAndRestart()
    {
        if (manager.Value is { } updates && found is { } info)
            updates.ApplyUpdatesAndRestart(info.TargetFullRelease);
    }
}

/// <summary>
/// The update at start-up: installed right away when the window has not shown yet, so the player
/// always starts the latest version. Only for a plain start (no arguments: --mcp-stdio, a song to
/// open… never start an update), not right after an update, and bounded so a slow network never
/// delays the app more than <see cref="Timeout"/>.
/// </summary>
public static class StartupUpdate
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public static bool ShouldCheck(IReadOnlyList<string> args, bool restartedByUpdate, bool installed, UpdateSettings settings) =>
        args.Count == 0 && !restartedByUpdate && installed && settings.CheckForUpdates && settings.NoticeSeen;

    /// <summary>The check, or <see cref="UpdateState.Failed"/> when it takes longer than <paramref name="timeout"/>.</summary>
    public static async Task<UpdateCheck> CheckAsync(IUpdateService service, TimeSpan timeout)
    {
        using var cancel = new CancellationTokenSource();
        var check = Task.Run(() => service.CheckAsync(cancel.Token));
        if (await Task.WhenAny(check, Task.Delay(timeout)).ConfigureAwait(false) != check)
        {
            cancel.Cancel();
            return new UpdateCheck(UpdateState.Failed, Error: Ui.UpdateService_DelaiDepasse);
        }
        try
        {
            return await check.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return new UpdateCheck(UpdateState.Failed, Error: Ui.UpdateService_Annule);
        }
    }
}
