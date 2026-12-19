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

/// <summary>An alphaTex answer that alphaTab rejected, with alphaTab's diagnostics.</summary>
public sealed record TranscriptionAttempt(string AlphaTex, string Error);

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
            string alphaTex = ExtractAlphaTex(answer);
            var check = await Task.Run(() => AlphaTexCheck.Check(alphaTex, Path.ChangeExtension(document.Path, ".tex")), cancellation)
                                  .ConfigureAwait(false);
            if (check.IsValid || attempt >= maxAttempts)
                return new ImportResult(alphaTex, check, attempt);
            rejected.Add(new TranscriptionAttempt(alphaTex, check.Error ?? "Illisible."));
        }
    }

    private static readonly Regex Fence = new(@"```[ \t]*(?:alphatex|tex)?[ \t]*\r?\n(.*?)```", RegexOptions.Singleline | RegexOptions.IgnoreCase);

    /// <summary>The last fenced block of the answer, or the whole answer when it has none.</summary>
    public static string ExtractAlphaTex(string answer)
    {
        var matches = Fence.Matches(answer);
        string text = matches.Count > 0 ? matches[^1].Groups[1].Value : answer;
        return text.Trim() + Environment.NewLine;
    }
}
