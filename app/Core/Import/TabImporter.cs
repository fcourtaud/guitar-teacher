using System.Text.RegularExpressions;
using GuitarTeacher.Core.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.Core.Import;

/// <summary>A sheet to transcribe: a PDF or a picture (PNG, JPEG) of a score with tablature.</summary>
public sealed record ImportDocument(string Path, byte[] Bytes, string MediaType)
{
    public static ImportDocument Load(string path)
    {
        string mediaType = System.IO.Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            _ => throw new NotSupportedException(CoreText.TabImporter_FormatsAcceptesPdfPngJpeg),
        };
        return new ImportDocument(path, File.ReadAllBytes(path), mediaType);
    }

    public bool IsPdf => MediaType == "application/pdf";

    /// <summary>The PDF's pages as PNG pictures, for models that take images only (rendered by the app).</summary>
    public IReadOnlyList<byte[]> PageImages { get; init; } = [];
}

/// <summary>
/// An answer that could not be read, with the diagnostics: alphaTex rejected by alphaTab, or (lot 24)
/// a « notes » text (<see cref="NotesText"/>) whose notes could not be placed on the neck.
/// </summary>
public sealed record TranscriptionAttempt(string AlphaTex, string Error, string Format = TranscriptionAttempt.AlphaTexFormat)
{
    public const string AlphaTexFormat = "alphatex";
}

/// <summary>Turns a sheet into alphaTex (a vision model). Returns the model's answer as is.</summary>
public interface ITabTranscriber
{
    /// <param name="rejected">Previous answers of this conversion that alphaTab could not read, oldest first.</param>
    Task<string> TranscribeAsync(ImportDocument document, IReadOnlyList<TranscriptionAttempt> rejected, CancellationToken cancellation);

    /// <summary>True when a PDF must come with its pages as pictures (<see cref="ImportDocument.PageImages"/>).</summary>
    bool WantsPageImages => false;
}

public sealed record ImportResult(string AlphaTex, AlphaTexCheckResult Check, int Attempts);

/// <summary>
/// Converts a sheet to alphaTex and checks the answer with alphaTab; an answer alphaTab cannot read
/// goes back to the model with the diagnostics, a bounded number of times. The last answer is kept
/// either way: the correction screen shows the errors that remain.
/// </summary>
public sealed class TabImporter(ITabTranscriber transcriber, int maxAttempts = 3)
{
    public async Task<ImportResult> ImportAsync(ImportDocument document, IProgress<string>? progress = null,
                                                CancellationToken cancellation = default)
    {
        var rejected = new List<TranscriptionAttempt>();
        for (int attempt = 1; ; attempt++)
        {
            progress?.Report(attempt == 1 ? CoreText.TabImporter_LecturePartitionModele : Lang.F(CoreText.TabImporter_CorrectionErreursSyntaxeEssai, attempt));
            string answer = await transcriber.TranscribeAsync(document, rejected, cancellation).ConfigureAwait(false);
            var (block, format) = ExtractBlock(answer);
            string alphaTex = block;
            if (format == NotesText.Label || (format is null && NotesText.HasPitches(block)))
            {
                // Lot 24: standard notation read as pitches; the app chooses strings and frets.
                try
                {
                    alphaTex = NotesText.ToAlphaTex(block);
                }
                catch (NotesTextException ex)
                {
                    if (attempt >= maxAttempts)
                        return new ImportResult(block, new AlphaTexCheckResult(null, ex.Message), attempt);
                    rejected.Add(new TranscriptionAttempt(block, ex.Message, NotesText.Label));
                    continue;
                }
            }
            var check = await Task.Run(() => AlphaTexCheck.Check(alphaTex, Path.ChangeExtension(document.Path, ".tex")), cancellation)
                                  .ConfigureAwait(false);
            if (check.IsValid || attempt >= maxAttempts)
                return new ImportResult(alphaTex, check, attempt);
            rejected.Add(new TranscriptionAttempt(alphaTex, check.Error ?? "Illisible."));
        }
    }

    private static readonly Regex Fence = new(@"```[ \t]*(alphatex|tex|notes)?[ \t]*\r?\n(.*?)```", RegexOptions.Singleline | RegexOptions.IgnoreCase);

    /// <summary>The last fenced block of the answer, or the whole answer when it has none.</summary>
    public static string ExtractAlphaTex(string answer) => ExtractBlock(answer).Text;

    /// <summary>The last fenced block and its label (« alphatex », « notes »; null when none).</summary>
    public static (string Text, string? Format) ExtractBlock(string answer)
    {
        var matches = Fence.Matches(answer);
        if (matches.Count == 0)
            return (answer.Trim() + Environment.NewLine, null);
        var last = matches[^1];
        string? label = last.Groups[1].Success ? last.Groups[1].Value.ToLowerInvariant() : null;
        return (last.Groups[2].Value.Trim() + Environment.NewLine, label == "tex" ? TranscriptionAttempt.AlphaTexFormat : label);
    }
}
