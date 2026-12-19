using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using GuitarTeacher.Core.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.Core.Import;

/// <summary>
/// Transcribes a sheet through an OpenAI-compatible router chosen by the user (POST chat/completions,
/// Bearer key, streamed answer, Anthropic model ids). Its address and key come from the user's
/// environment only: none is built in.
/// The facade takes images, not PDF documents: the pages are sent as PNG pictures, rendered by the
/// app (<see cref="ImportDocument.PageImages"/>). The text a PDF carries is therefore not used.
/// </summary>
public sealed class RouterTabTranscriber : ITabTranscriber
{
    public const string KeyVariable = "GT_ROUTER_API_KEY";
    public const string ModelVariable = "GT_ROUTER_MODEL";
    public const string UrlVariable = "GT_ROUTER_URL";
    public const string DefaultModel = "claude-opus-5-5";

    private static readonly JsonSerializerOptions Json = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true,
    };

    private readonly HttpClient http;
    private readonly string apiKey;

    public RouterTabTranscriber(HttpClient http, string apiKey, string model = DefaultModel)
    {
        this.http = http;
        this.apiKey = apiKey;
        Model = model;
    }

    public string Model { get; }

    public bool WantsPageImages => true;

    /// <summary>The transcriber configured by the user's environment, or null without a key and an address.</summary>
    public static RouterTabTranscriber? FromEnvironment() =>
        AiSetup.ReadEnvironment(KeyVariable) is { } key && AiSetup.ReadEnvironment(UrlVariable) is { } url
            ? Create(url, key, AiSetup.ReadEnvironment(ModelVariable) ?? DefaultModel)
            : null;

    /// <summary>A transcriber for this router, or null when the address is not an absolute http(s) URL.</summary>
    public static RouterTabTranscriber? Create(string url, string key, string model)
    {
        if (BaseAddress(url) is not { } address)
            return null;
        var http = new HttpClient
        {
            BaseAddress = address,
            // A full page answered with high effort takes minutes; the user can cancel.
            Timeout = TimeSpan.FromMinutes(10),
        };
        return new RouterTabTranscriber(http, key, model);
    }

    /// <summary>The router's address with a final slash (relative calls go under it), or null.</summary>
    public static Uri? BaseAddress(string? url) =>
        Uri.TryCreate((url ?? "").Trim().TrimEnd('/') + "/", UriKind.Absolute, out var address)
        && address.Scheme is "https" or "http" ? address : null;

    public async Task<string> TranscribeAsync(ImportDocument document, IReadOnlyList<TranscriptionAttempt> rejected,
                                              CancellationToken cancellation)
    {
        var pictures = document.IsPdf ? document.PageImages : [document.Bytes];
        string pictureType = document.IsPdf ? "image/png" : document.MediaType;
        if (pictures.Count == 0)
            throw new TranscriptionException(CoreText.RouterTabTranscriber_PagesPartitionNOntPas);

        var content = new List<object>();
        foreach (var picture in pictures)
            content.Add(new { type = "image_url", image_url = new { url = $"data:{pictureType};base64,{Convert.ToBase64String(picture)}" } });
        content.Add(new { type = "text", text = ClaudeTabTranscriber.Instruction(rejected) });

        string body = JsonSerializer.Serialize(new
        {
            model = Model,
            stream = true,
            max_tokens = 32000,
            messages = new object[]
            {
                new { role = "system", content = ClaudeTabTranscriber.SystemPrompt },
                new { role = "user", content },
            },
        }, Json);

        using var request = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new TranscriptionException(Lang.F(CoreText.RouterTabTranscriber_RouteurEstInjoignable, ex.Message), ex);
        }
        catch (OperationCanceledException ex) when (!cancellation.IsCancellationRequested)
        {
            // The HttpClient timeout raises the same exception as a cancellation by the user.
            throw new TranscriptionException(CoreText.RouterTabTranscriber_RouteurNPasReponduDans, ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
                throw Refusal((int)response.StatusCode, await response.Content.ReadAsStringAsync(cancellation).ConfigureAwait(false));
            return await ReadStreamAsync(response, cancellation).ConfigureAwait(false);
        }
    }

    private static async Task<string> ReadStreamAsync(HttpResponseMessage response, CancellationToken cancellation)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var text = new StringBuilder();
        string? finish = null;
        while (await reader.ReadLineAsync(cancellation).ConfigureAwait(false) is { } line)
        {
            if (!line.StartsWith("data:", StringComparison.Ordinal))
                continue;
            string data = line["data:".Length..].Trim();
            if (data == "[DONE]")
                break;
            if (data.Length == 0)
                continue;
            Chunk? chunk;
            try
            {
                chunk = JsonSerializer.Deserialize<Chunk>(data, Json);
            }
            catch (JsonException)
            {
                continue; // an unreadable piece is not a failure: the rest still comes
            }
            if (chunk?.Error is { } error)
                throw new TranscriptionException(Lang.F(CoreText.Router_ModeleArreteReponse, error.Message ?? error.Code ?? CoreText.Router_Erreur));
            var choice = chunk?.Choices?.FirstOrDefault();
            if (choice?.Delta?.Content is { Length: > 0 } piece)
                text.Append(piece);
            if (choice?.FinishReason is { Length: > 0 } reason)
                finish = reason;
        }

        switch (finish)
        {
            case "length":
                throw new TranscriptionException(CoreText.RouterTabTranscriber_ReponseModeleTropLongueCoupee);
            case "content_filter" or "refusal":
                throw new TranscriptionException(CoreText.RouterTabTranscriber_ModeleRefuseTraiterDocument);
        }
        if (text.Length == 0)
            throw new TranscriptionException(CoreText.RouterTabTranscriber_ModeleNRienRepondu);
        return text.ToString();
    }

    // The facade's codes are stable (invalid_api_key, model_not_found, budget_exceeded...); messages vary.
    private static TranscriptionException Refusal(int status, string body)
    {
        string? code = null, message = null;
        try
        {
            var envelope = JsonSerializer.Deserialize<ErrorEnvelope>(body, Json);
            code = envelope?.Error?.Code;
            message = envelope?.Error?.Message;
        }
        catch (JsonException)
        {
            // Not JSON: a network intermediary answered instead of the facade.
        }
        string hint = code switch
        {
            "invalid_api_key" => Lang.F(CoreText.RouterTabTranscriber_VerifierCleDansVariable, KeyVariable),
            "model_not_found" => Lang.F(CoreText.RouterTabTranscriber_ChoisirModeleServiRouteurDans, ModelVariable),
            "budget_exceeded" => CoreText.RouterTabTranscriber_ForfaitCetteCleEstEpuise,
            _ => "",
        };
        return new TranscriptionException(Lang.F(CoreText.Router_RouteurRefuseDemande, code is null ? $"{status}" : $"{status}, {code}", message ?? CoreText.Router_SansDetail, hint));
    }

    private sealed record Chunk
    {
        [JsonPropertyName("choices")] public List<Choice>? Choices { get; init; }
        [JsonPropertyName("error")] public ErrorDetail? Error { get; init; }
    }

    private sealed record Choice
    {
        [JsonPropertyName("delta")] public Delta? Delta { get; init; }
        [JsonPropertyName("finish_reason")] public string? FinishReason { get; init; }
    }

    private sealed record Delta
    {
        [JsonPropertyName("content")] public string? Content { get; init; }
    }

    private sealed record ErrorEnvelope
    {
        [JsonPropertyName("error")] public ErrorDetail? Error { get; init; }
    }

    private sealed record ErrorDetail
    {
        [JsonPropertyName("message")] public string? Message { get; init; }
        [JsonPropertyName("code")] public string? Code { get; init; }
    }
}
