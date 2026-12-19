using System.Net;
using System.Net.Http.Headers;
using GuitarTeacher.Core.Import;

namespace GuitarTeacher.App.Services;

/// <summary>What one round of sending did.</summary>
/// <param name="Sent">Sessions received by the depot.</param>
/// <param name="Error">The problem met, in words; null when all went well.</param>
/// <param name="RetryLater">True when trying again later may work (network, busy, quota per hour).</param>
public sealed record UploadRound(int Sent, string? Error, bool RetryLater);

/// <summary>
/// Lot 21: sends the contributor sessions to the developer's depot, one at a time, each as the zip of
/// its files (POST /contrib/upload with the contributor code). A session received goes to "envoye";
/// one the depot refuses stays for the manual export. Never called from the audio thread; the app
/// only calls it when no song plays, and cancels it when playing starts.
/// </summary>
public sealed class ContributorUploader(ContributorRecorder recorder, ICredentialStore credentials, Func<Uri> depot,
                                        HttpMessageHandler? handler = null)
{
    public const string CodeTarget = "GuitarTeacher/contributor-code";
    public static readonly Uri DefaultDepot = new("https://guitar-teacher.cheapbutsmart.com/contrib/");

    private readonly SemaphoreSlim busy = new(1, 1);
    // Sessions the depot refused (not a session zip, too large): not sent again in this run of the app.
    private readonly HashSet<string> refused = new(StringComparer.OrdinalIgnoreCase);

    public bool HasCode => Read() is not null;

    private string? Read()
    {
        try
        {
            return credentials.Read(CodeTarget) is { Length: > 0 } code ? code : null;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return null;
        }
    }

    private HttpClient Client(TimeSpan timeout)
    {
        var http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        http.Timeout = timeout;
        http.BaseAddress = depot();
        return http;
    }

    /// <summary>Is this code known to the depot? Null when it is, else the reason in words.</summary>
    public async Task<string?> PingAsync(string code, CancellationToken cancellation = default)
    {
        using var http = Client(TimeSpan.FromSeconds(20));
        using var request = new HttpRequestMessage(HttpMethod.Get, "ping");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", code.Trim());
        try
        {
            using var response = await http.SendAsync(request, cancellation);
            return response.StatusCode switch
            {
                HttpStatusCode.NoContent or HttpStatusCode.OK => null,
                HttpStatusCode.Unauthorized => "Code refusé par le serveur : vérifier le code remis par le développeur.",
                var other => $"Le serveur a répondu HTTP {(int)other}.",
            };
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellation.IsCancellationRequested)
        {
            return "Serveur injoignable : vérifier la connexion à Internet.";
        }
    }

    /// <summary>Sends the sessions waiting, oldest first, until one fails or <paramref name="cancellation"/> fires.</summary>
    public async Task<UploadRound> SendPendingAsync(CancellationToken cancellation = default)
    {
        if (!await busy.WaitAsync(0, cancellation))
            return new UploadRound(0, null, RetryLater: false); // a round is already running
        int sent = 0;
        try
        {
            if (Read() is not { } code)
                return new UploadRound(0, "Pas de code contributeur : le saisir, puis « Enregistrer ».", RetryLater: false);
            string? error = null;
            using var http = Client(TimeSpan.FromMinutes(30));
            foreach (var session in recorder.PendingSessions().Where(s => !refused.Contains(s)))
            {
                cancellation.ThrowIfCancellationRequested();
                string zip = Path.Combine(Path.GetTempPath(), $"gt-contrib-{Guid.NewGuid():N}.zip");
                try
                {
                    await Task.Run(() => ContributorRecorder.ZipSession(session, zip), cancellation);
                    await using var body = File.OpenRead(zip);
                    using var request = new HttpRequestMessage(HttpMethod.Post, "upload") { Content = new StreamContent(body) };
                    request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", code);
                    using var response = await http.SendAsync(request, cancellation);
                    switch (response.StatusCode)
                    {
                        case HttpStatusCode.Created or HttpStatusCode.OK or HttpStatusCode.NoContent:
                            recorder.MarkSent(session);
                            sent++;
                            continue;
                        case HttpStatusCode.RequestEntityTooLarge or HttpStatusCode.UnsupportedMediaType:
                            refused.Add(session);
                            error = "Une séance a été refusée par le serveur : elle reste disponible pour « Exporter pour le développeur ».";
                            continue;
                        case HttpStatusCode.Unauthorized:
                            return new UploadRound(sent, "Code refusé par le serveur : vérifier le code remis par le développeur.", RetryLater: false);
                        case HttpStatusCode.TooManyRequests:
                            return new UploadRound(sent, "Beaucoup d'envois cette heure-ci : la suite partira plus tard.", RetryLater: true);
                        case HttpStatusCode.InsufficientStorage:
                            return new UploadRound(sent, "Le dépôt du développeur est plein pour toi : le prévenir. Nouvel essai plus tard.", RetryLater: true);
                        default:
                            return new UploadRound(sent, $"Le serveur a répondu HTTP {(int)response.StatusCode} : nouvel essai plus tard.", RetryLater: true);
                    }
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellation.IsCancellationRequested)
                {
                    return new UploadRound(sent, "Serveur injoignable : nouvel essai plus tard.", RetryLater: true);
                }
                catch (IOException ex)
                {
                    return new UploadRound(sent, $"Séance illisible ({ex.Message}) : nouvel essai plus tard.", RetryLater: true);
                }
                finally
                {
                    try
                    {
                        File.Delete(zip);
                    }
                    catch (IOException)
                    {
                    }
                }
            }
            return new UploadRound(sent, error, RetryLater: false);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            return new UploadRound(sent, null, RetryLater: true); // paused: a song started
        }
        finally
        {
            busy.Release();
        }
    }
}
