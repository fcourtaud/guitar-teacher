using System.Reflection;
using Anthropic;
using Anthropic.Models.Beta.Messages;
using GuitarTeacher.Core.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.Core.Import;

public sealed class TranscriptionException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Transcribes a sheet with Claude (Anthropic API). The PDF is sent as is: the API reads both the
/// page images and the text the PDF carries (fret numbers are often real text in exported tabs).
/// The key and the model come from the « Modèle d'IA » screen, else ANTHROPIC_API_KEY (see <see cref="AiSetup"/>).
/// </summary>
public sealed class ClaudeTabTranscriber : ITabTranscriber
{
    public const string DefaultModel = "claude-opus-5-5";
    public const string KeyVariable = "ANTHROPIC_API_KEY";

    private readonly AnthropicClient client;

    public ClaudeTabTranscriber(string apiKey, string model = DefaultModel)
    {
        client = new AnthropicClient { ApiKey = apiKey };
        Model = model;
    }

    public string Model { get; }

    /// <summary>The key from the process, else from the user's environment (set with setx after the app started).</summary>
    public static string? FindApiKey() =>
        Environment.GetEnvironmentVariable(KeyVariable) is { Length: > 0 } key ? key
        : Environment.GetEnvironmentVariable(KeyVariable, EnvironmentVariableTarget.User) is { Length: > 0 } user ? user
        : null;

    public static string SystemPrompt { get; } = LoadPrompt();

    private static string LoadPrompt()
    {
        var assembly = Assembly.GetExecutingAssembly();
        string name = assembly.GetManifestResourceNames().Single(n => n.EndsWith("TranscriptionPrompt.md", StringComparison.Ordinal));
        using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
        return reader.ReadToEnd();
    }

    public async Task<string> TranscribeAsync(ImportDocument document, IReadOnlyList<TranscriptionAttempt> rejected,
                                              CancellationToken cancellation)
    {
        var parameters = new MessageCreateParams
        {
            Model = Model,
            MaxTokens = 64000,
            System = SystemPrompt,
            OutputConfig = new BetaOutputConfig { Effort = Effort.High },
            // A policy decline is served again by a fallback model inside the same call.
            Betas = ["server-side-fallback-2026-07-01"],
            Fallbacks = new Default(),
            // The sheet is the large, stable part: cached for the correction rounds.
            CacheControl = new BetaCacheControlEphemeral(),
            Messages = BuildMessages(document, rejected),
        };

        var text = new System.Text.StringBuilder();
        bool refused = false, truncated = false;
        try
        {
            await foreach (var streamEvent in client.Beta.Messages.CreateStreaming(parameters, cancellation))
            {
                if (streamEvent.TryPickContentBlockDelta(out var delta) && delta.Delta.TryPickText(out var chunk))
                    text.Append(chunk.Text);
                else if (streamEvent.TryPickDelta(out var messageDelta) && messageDelta.Delta.StopReason is { } reason)
                {
                    // The wire value, whatever the SDK's enum names.
                    string raw = reason.Raw();
                    refused = raw == "refusal";
                    truncated = raw == "max_tokens";
                }
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new TranscriptionException(Lang.F(CoreText.ClaudeTabTranscriber_AppelModeleImpossible, ex.Message), ex);
        }

        if (refused)
            throw new TranscriptionException(CoreText.ClaudeTabTranscriber_ModeleRefuseTraiterDocument);
        if (truncated)
            throw new TranscriptionException(CoreText.ClaudeTabTranscriber_ReponseModeleTropLongueCoupee);
        return text.ToString();
    }

    private static List<BetaMessageParam> BuildMessages(ImportDocument document, IReadOnlyList<TranscriptionAttempt> rejected)
    {
        string data = Convert.ToBase64String(document.Bytes);
        BetaContentBlockParam sheet = document.IsPdf
            ? new BetaRequestDocumentBlock { Source = new BetaBase64PdfSource { Data = data } }
            : new BetaImageBlockParam { Source = new BetaBase64ImageSource { Data = data, MediaType = document.MediaType } };

        // Always a single, fresh user message: no rebuilt assistant turn (the API ties its own turns,
        // thinking included, to the conversation that produced them). The sheet stays the first
        // block, so the cached prefix is reused by the correction rounds.
        return
        [
            new BetaUserMessageParam
            {
                Content = new List<BetaContentBlockParam> { sheet, new BetaTextBlockParam { Text = Instruction(rejected) } },
            },
        ];
    }

    /// <summary>The request, with the last rejected answer and alphaTab's diagnostics when correcting.</summary>
    public static string Instruction(IReadOnlyList<TranscriptionAttempt> rejected)
    {
        const string task = "Transcris cette partition de guitare : en alphaTex si elle a une tablature, sinon au format « notes ».";
        if (rejected.Count == 0)
            return task;
        var last = rejected[^1];
        if (last.Format == NotesText.Label)
            return $"""
                {task}

                Une transcription précédente de cette partition au format « notes » ne se joue pas telle quelle :

                ```notes
                {last.AlphaTex.TrimEnd()}
                ```

                Problème signalé par l'appli :
                {last.Error}

                Vérifie ces notes sur la partition (hauteur, octave, altérations, indications de corde et de doigt), et réponds avec le texte « notes » complet corrigé.
                """;
        return $"""
            {task}

            Une transcription précédente de cette partition n'est pas lisible par alphaTab :

            ```alphatex
            {last.AlphaTex.TrimEnd()}
            ```

            Erreurs signalées par alphaTab (ligne, colonne) :
            {last.Error}

            Corrige ces erreurs en vérifiant sur la partition, et réponds avec l'alphaTex complet corrigé.
            """;
    }
}
