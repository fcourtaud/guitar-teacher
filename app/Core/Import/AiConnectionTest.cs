using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using GuitarTeacher.Core.Settings;
using GuitarTeacher.Core.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.Core.Import;

/// <summary>
/// « Tester » on the « Modèle d'IA » screen: lists the models the service serves with this key.
/// Listing models is free on both services, so the test never costs a conversion.
/// </summary>
public static class AiConnectionTest
{
    public const string AnthropicModelsUrl = "https://api.anthropic.com/v1/models?limit=100";

    /// <summary>The model ids served, sorted; a <see cref="TranscriptionException"/> says in words what went wrong.</summary>
    public static async Task<IReadOnlyList<string>> ListModelsAsync(AiProvider provider, string? url, string key,
                                                                    HttpMessageHandler? handler = null, CancellationToken cancellation = default)
    {
        Uri address;
        if (provider == AiProvider.Router)
        {
            address = RouterTabTranscriber.BaseAddress(url) is { } root
                ? new Uri(root, "models")
                : throw new TranscriptionException(CoreText.AiConnectionTest_AdresseRouteurNEstPas);
        }
        else
        {
            address = new Uri(AnthropicModelsUrl);
        }

        using var http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        http.Timeout = TimeSpan.FromSeconds(20);
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        if (provider == AiProvider.Router)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        }
        else
        {
            request.Headers.Add("x-api-key", key);
            request.Headers.Add("anthropic-version", "2023-06-01");
        }

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, cancellation).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new TranscriptionException(Lang.F(CoreText.AiConnectionTest_ServiceEstInjoignable, ex.Message), ex);
        }
        catch (TaskCanceledException ex) when (!cancellation.IsCancellationRequested)
        {
            throw new TranscriptionException(CoreText.AiConnectionTest_ServiceNPasReponduDans, ex);
        }

        using (response)
        {
            string body = await response.Content.ReadAsStringAsync(cancellation).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw new TranscriptionException(response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => CoreText.AiConnectionTest_CleRefuseeServiceVerifierCle,
                    HttpStatusCode.NotFound => CoreText.AiConnectionTest_AdresseIntrouvableVerifierAdresseRouteur,
                    _ => Lang.F(CoreText.AiConnectionTest_ServiceReponduHttp, (int)response.StatusCode),
                });
            }
            try
            {
                using var json = JsonDocument.Parse(body);
                return json.RootElement.GetProperty("data").EnumerateArray()
                    .Select(m => m.TryGetProperty("id", out var id) ? id.GetString() : null)
                    .OfType<string>().Distinct().Order(StringComparer.Ordinal).ToList();
            }
            catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
            {
                throw new TranscriptionException(CoreText.AiConnectionTest_ServiceReponduMaisPasAvec, ex);
            }
        }
    }
}
