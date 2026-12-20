using System.Net;
using System.Text.RegularExpressions;
using GuitarTeacher.App.Services;
using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Import;
using GuitarTeacher.Core.Songs;
using Xunit.Abstractions;

namespace GuitarTeacher.Tests;

/// <summary>Scripted vision model: returns the given answers in turn and records what it was sent.</summary>
internal sealed class ScriptedTranscriber(params string[] answers) : ITabTranscriber
{
    public List<IReadOnlyList<TranscriptionAttempt>> Calls { get; } = [];

    public Task<string> TranscribeAsync(ImportDocument document, IReadOnlyList<TranscriptionAttempt> rejected, CancellationToken cancellation)
    {
        Calls.Add(rejected.ToList());
        return Task.FromResult(answers[Math.Min(Calls.Count - 1, answers.Length - 1)]);
    }
}

internal static class Assets
{
    public static string Root { get; } = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "assets"));
    public static string Tab(string name) => Path.Combine(Root, "tabs", name);
}

public sealed class TabImporterTests
{
    private const string Valid = """
        \title "Gamme"
        \tempo 90
        :4 0.5 2.5 3.5 0.4 |
        """;

    private static ImportDocument Pdf => new("sheet.pdf", [1, 2, 3], "application/pdf");

    [Fact]
    public async Task ValidAnswer_IsKeptAtTheFirstAttempt()
    {
        var transcriber = new ScriptedTranscriber($"Voici la transcription :\n```alphatex\n{Valid}\n```");
        var result = await new TabImporter(transcriber).ImportAsync(Pdf);

        Assert.True(result.Check.IsValid, result.Check.Error);
        Assert.Equal(1, result.Attempts);
        Assert.Equal(4, result.Check.Song!.Events.Count);
        Assert.StartsWith("\\title \"Gamme\"", result.AlphaTex);
    }

    [Fact]
    public async Task UnreadableAnswer_GoesBackWithAlphaTabsDiagnostics()
    {
        const string broken = ":4 0.5 2.5{zz 3.5 |";
        var transcriber = new ScriptedTranscriber($"```alphatex\n{broken}\n```", $"```alphatex\n{Valid}\n```");
        var result = await new TabImporter(transcriber).ImportAsync(Pdf);

        Assert.True(result.Check.IsValid);
        Assert.Equal(2, result.Attempts);
        var rejected = Assert.Single(transcriber.Calls[1]);
        Assert.Contains("2.5{zz", rejected.AlphaTex);
        Assert.Contains("AT2", rejected.Error); // alphaTab's error code, with its position
    }

    [Fact]
    public async Task AClassicalSheet_AnsweredAsNotes_GetsItsFingeringFromTheApp()
    {
        const string notes = """
            \title "Valse inventée"
            \tempo 100
            \ts 3 4
            :4 (C4{lr s5 f3} G4) A4{f2} B4 |
            :2 (E3 B3 G4){d} |
            """;
        var transcriber = new ScriptedTranscriber($"Partition sans tablature :\n```notes\n{notes}\n```");
        var result = await new TabImporter(transcriber).ImportAsync(Pdf);

        Assert.True(result.Check.IsValid, result.Check.Error);
        Assert.Equal(1, result.Attempts);
        Assert.Contains(":4 (3.5{lr} 0.3) 2.3 0.2 |", result.AlphaTex);
        Assert.Contains(":2 (0.6 2.5 0.3){d} |", result.AlphaTex);
    }

    [Fact]
    public async Task UnplayableNotes_GoBackToTheModelAsNotes_WithTheReason()
    {
        var transcriber = new ScriptedTranscriber("```notes\n\\ts 3 4\n:2 C3{d} |\n```", "```notes\n\\ts 3 4\n:2 C4{d} |\n```");
        var result = await new TabImporter(transcriber).ImportAsync(Pdf);

        Assert.True(result.Check.IsValid, result.Check.Error);
        Assert.Equal(2, result.Attempts);
        var rejected = Assert.Single(transcriber.Calls[1]);
        Assert.Equal(NotesText.Label, rejected.Format);
        Assert.Contains("C3", rejected.Error);
        string request = ClaudeTabTranscriber.Instruction(transcriber.Calls[1]);
        Assert.Contains("```notes", request);
        Assert.Contains("C3{d}", request);
    }

    [Fact]
    public void ThePrompt_DescribesTheNotesFormat()
    {
        Assert.Contains("```notes", ClaudeTabTranscriber.SystemPrompt);
        Assert.Contains("written", ClaudeTabTranscriber.SystemPrompt);
        Assert.Contains("never `{h}`", ClaudeTabTranscriber.SystemPrompt);
    }

    [Fact]
    public async Task AfterThreeAttempts_TheLastAnswerIsKeptWithItsErrors()
    {
        var transcriber = new ScriptedTranscriber("```alphatex\n:4 0.5{zz\n```");
        var result = await new TabImporter(transcriber).ImportAsync(Pdf);

        Assert.False(result.Check.IsValid);
        Assert.Equal(3, result.Attempts);
        Assert.Equal(3, transcriber.Calls.Count);
        Assert.NotNull(result.Check.Error);
    }

    [Theory]
    [InlineData("```alphatex\nA\n```", "A")]
    [InlineData("texte\n```\nA\n```\nsuite\n```tex\nB\n```", "B")] // the last block wins
    [InlineData("A sans bloc", "A sans bloc")]
    public void AlphaTex_IsTakenFromTheLastFencedBlock(string answer, string expected) =>
        Assert.Equal(expected + Environment.NewLine, TabImporter.ExtractAlphaTex(answer));

    // The syntax shown to the model must itself be valid for the alphaTab version in use.
    [Fact]
    public void PromptExample_IsReadByAlphaTab()
    {
        var example = Regex.Match(ClaudeTabTranscriber.SystemPrompt, "```alphatex\\r?\\n(.*?)```", RegexOptions.Singleline);
        Assert.True(example.Success);
        var check = AlphaTexCheck.Check(example.Groups[1].Value);

        Assert.True(check.IsValid, check.Error);
        var song = check.Song!;
        Assert.Equal(1 + 2 * 4 + 1, song.Bars.Count); // bars as played, repeats unfolded
        // Pickup bar: 2 attacks; bars 2-3 (4 and 5 attacks) played 4 times; bar 4: 2 chords (the tie is not struck again).
        Assert.Equal(2 + (4 + 5) * 4 + 2, song.Events.Count);
    }

    [Fact]
    public void AlternateEndings_AsDescribedInThePrompt_AreRead()
    {
        var check = AlphaTexCheck.Check("""
            \title "T"
            \ro :1 0.1 | \ae (1) \rc 2 :1 1.1 | \ae (2) :1 3.1 |
            """);
        Assert.True(check.IsValid, check.Error);
        Assert.Equal([0, 1, 0, 3], check.Song!.Events.Select(e => e.Notes[0].Fret));
    }

    [Fact]
    public void CorrectionRequest_CarriesTheLastAnswerAndItsErrors_InOneUserMessage()
    {
        Assert.DoesNotContain("précédente", ClaudeTabTranscriber.Instruction([]));

        string request = ClaudeTabTranscriber.Instruction(
        [
            new TranscriptionAttempt(":4 0.1{aa |\n", "Error AT205(1,8): first"),
            new TranscriptionAttempt(":4 0.1{zz |\n", "Error AT205(1,8): Unrecognized property 'zz'."),
        ]);

        Assert.Contains(":4 0.1{zz |", request);
        Assert.Contains("Unrecognized property 'zz'", request);
        Assert.DoesNotContain("{aa", request); // only the latest answer
    }

    [Fact]
    public void ApiKey_IsNotRequiredToBuildThePrompt() =>
        Assert.Contains("alphaTex", ClaudeTabTranscriber.SystemPrompt);
}

public sealed class PdfPagesTests
{
    [Fact]
    public async Task TeacherStylePdf_IsRenderedAsOnePngPage()
    {
        var pages = await PdfPages.RenderPngAsync(Assets.Tab("exemple-prof.pdf"), width: 800);

        var page = Assert.Single(pages);
        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], page.Take(4));
        int width = (page[16] << 24) | (page[17] << 16) | (page[18] << 8) | page[19]; // IHDR width
        Assert.True(width >= 800, $"{width}"); // Windows scales it by the display scaling
    }
}

public sealed class ImportViewModelTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "gt-tests-" + Guid.NewGuid().ToString("N"));
    private readonly string pdf;

    public ImportViewModelTests()
    {
        Directory.CreateDirectory(dir);
        pdf = Path.Combine(dir, "exemple-prof.pdf");
        File.Copy(Assets.Tab("exemple-prof.pdf"), pdf);
    }

    public void Dispose() => Directory.Delete(dir, recursive: true);

    private static string Reference => File.ReadAllText(Assets.Tab("exemple.tex"));

    private static ImportViewModel Create(ITabTranscriber? transcriber) =>
        new(() => transcriber, _ => Task.FromResult<IReadOnlyList<Avalonia.Media.Imaging.Bitmap>>([]), TimeSpan.FromMilliseconds(1));

    [Fact]
    public async Task Convert_ShowsTheSongAndSavesTheTextNextToThePdf()
    {
        var transcriber = new ScriptedTranscriber($"```alphatex\n{Reference}\n```");
        var vm = Create(transcriber);
        await vm.OpenAsync(pdf);
        Assert.True(vm.ConvertCommand.CanExecute(null));

        await vm.ConvertCommand.ExecuteAsync(null);

        Assert.False(vm.HasError, vm.Status);
        Assert.NotNull(vm.Song);
        Assert.Equal(SongLoader.Load(Assets.Tab("exemple.tex")).Events.Count, vm.Song!.Events.Count);
        Assert.Contains("Exercice de démonstration", vm.Summary);
        Assert.Equal(Path.Combine(dir, "exemple-prof.tex"), vm.TexPath);
        Assert.Contains("\\title \"Exercice de démonstration\"", File.ReadAllText(vm.TexPath!));
    }

    // A model that takes pictures only: records the document it was given.
    private sealed class PictureTranscriber(string answer) : ITabTranscriber
    {
        public ImportDocument? Seen;
        public bool WantsPageImages => true;

        public Task<string> TranscribeAsync(ImportDocument document, IReadOnlyList<TranscriptionAttempt> rejected, CancellationToken cancellation)
        {
            Seen = document;
            return Task.FromResult(answer);
        }
    }

    [Fact]
    public async Task Convert_GivesThePagesAsPicturesToAModelThatWantsThem()
    {
        var transcriber = new PictureTranscriber($"```alphatex\n{Reference}\n```");
        string? rendered = null;
        var vm = new ImportViewModel(() => transcriber, _ => Task.FromResult<IReadOnlyList<Avalonia.Media.Imaging.Bitmap>>([]),
                                     TimeSpan.FromMilliseconds(1),
                                     path => { rendered = path; return Task.FromResult<IReadOnlyList<byte[]>>([[1], [2]]); });
        await vm.OpenAsync(pdf);
        await vm.ConvertCommand.ExecuteAsync(null);

        Assert.False(vm.HasError, vm.Status);
        Assert.Equal(pdf, rendered);
        Assert.Equal(2, transcriber.Seen!.PageImages.Count);
    }

    [Fact]
    public async Task ReopeningTheSheet_ReloadsTheSavedTranscription_WithoutCallingTheModel()
    {
        File.WriteAllText(Path.ChangeExtension(pdf, ".tex"), Reference);
        var transcriber = new ScriptedTranscriber("never used");
        var vm = Create(transcriber);

        await vm.OpenAsync(pdf);

        Assert.Empty(transcriber.Calls);
        Assert.NotNull(vm.Song);
        Assert.Contains("rechargée", vm.Status);
    }

    [Fact]
    public async Task ConvertingAgain_KeepsTheHandCorrectedText()
    {
        string corrected = Reference.Replace("\\tempo 80", "\\tempo 72"); // a correction made by hand
        File.WriteAllText(Path.ChangeExtension(pdf, ".tex"), corrected);
        var vm = Create(new ScriptedTranscriber($"```alphatex\n{Reference}\n```"));
        await vm.OpenAsync(pdf);

        await vm.ConvertCommand.ExecuteAsync(null);

        Assert.Equal(Path.Combine(dir, "exemple-prof.avant-conversion.tex"), vm.BackupPath);
        Assert.Equal(corrected, File.ReadAllText(vm.BackupPath!));
        Assert.Contains("\\tempo 80", File.ReadAllText(vm.TexPath!));
        Assert.Contains("avant-conversion", vm.Status);
    }

    [Fact]
    public async Task WithoutAModel_TheUserIsSentToTheAiScreen()
    {
        var vm = Create(null);
        await vm.OpenAsync(pdf);
        await vm.ConvertCommand.ExecuteAsync(null);

        Assert.True(vm.HasError);
        Assert.Contains("Modèle d'IA", vm.Status);
        Assert.False(File.Exists(vm.TexPath));
    }

    [Fact]
    public async Task EditingTheText_IsCheckedAgain_AndErrorsAreShown()
    {
        File.WriteAllText(Path.ChangeExtension(pdf, ".tex"), Reference);
        var vm = Create(null);
        await vm.OpenAsync(pdf);
        Assert.NotNull(vm.Song);

        vm.AlphaTex = Reference.Replace("0.6 2.6", "0.6{zz 2.6");
        await vm.CheckNowAsync();
        Assert.Null(vm.Song);
        Assert.True(vm.HasCheckError);
        Assert.DoesNotContain("Hint", vm.CheckError);
        Assert.False(vm.PlayCommand.CanExecute(null));

        vm.AlphaTex = Reference.Replace("0.6 2.6", "0.6 3.6"); // a fret corrected by hand
        await vm.CheckNowAsync();
        Assert.False(vm.HasCheckError);
        Assert.Equal(3, vm.Song!.Events[1].Notes[0].Fret);
    }

    [Fact]
    public async Task Play_SavesAndAsksToOpenTheSong()
    {
        File.WriteAllText(Path.ChangeExtension(pdf, ".tex"), Reference);
        var vm = Create(null);
        await vm.OpenAsync(pdf);
        vm.AlphaTex = Reference.Replace("\\tempo 80", "\\tempo 70");
        await vm.CheckNowAsync();

        string? opened = null;
        vm.PlayRequested += path => opened = path;
        await vm.PlayCommand.ExecuteAsync(null);

        Assert.Equal(vm.TexPath, opened);
        Assert.Equal(70, SongLoader.Load(opened!).InitialTempo);
    }
}

public sealed class RouterTabTranscriberTests
{
    // Answers every request with a canned response and keeps the request for inspection.
    private sealed class CannedHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Request;
        public string? RequestBody;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            RequestBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(body) };
        }
    }

    private static string Stream(string finish, params string[] pieces) =>
        string.Concat(pieces.Select(p => $"data: {{\"choices\":[{{\"delta\":{{\"content\":{System.Text.Json.JsonSerializer.Serialize(p)}}}}}]}}\n\n"))
        + $"data: {{\"choices\":[{{\"delta\":{{}},\"finish_reason\":\"{finish}\"}}]}}\n\ndata: [DONE]\n\n";

    private static (RouterTabTranscriber, CannedHandler) Create(HttpStatusCode status, string body)
    {
        var handler = new CannedHandler(status, body);
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://router.example.test/api/v1/") };
        return (new RouterTabTranscriber(http, "key_test", "claude-test"), handler);
    }

    private static ImportDocument TwoPagePdf => new("sheet.pdf", [1, 2, 3], "application/pdf") { PageImages = [[10, 11], [20, 21]] };

    [Fact]
    public async Task SendsThePagesAsPicturesAndAssemblesTheStream()
    {
        var (transcriber, handler) = Create(HttpStatusCode.OK, Stream("stop", "```alphatex\n", ":4 0.5 |", "\n```"));

        string answer = await transcriber.TranscribeAsync(TwoPagePdf, [], CancellationToken.None);

        Assert.Equal("```alphatex\n:4 0.5 |\n```", answer);
        Assert.Equal(HttpMethod.Post, handler.Request!.Method);
        Assert.Equal("https://router.example.test/api/v1/chat/completions", handler.Request.RequestUri!.ToString());
        Assert.Equal("Bearer key_test", handler.Request.Headers.Authorization!.ToString());

        using var json = System.Text.Json.JsonDocument.Parse(handler.RequestBody!);
        var root = json.RootElement;
        Assert.Equal("claude-test", root.GetProperty("model").GetString());
        Assert.True(root.GetProperty("stream").GetBoolean());
        var messages = root.GetProperty("messages");
        Assert.Equal("system", messages[0].GetProperty("role").GetString());
        var parts = messages[1].GetProperty("content").EnumerateArray().ToList();
        Assert.Equal(3, parts.Count); // two pages, then the instruction
        Assert.Equal("data:image/png;base64,Cgs=", parts[0].GetProperty("image_url").GetProperty("url").GetString());
        Assert.Equal("text", parts[2].GetProperty("type").GetString());
    }

    [Fact]
    public async Task APicture_IsSentAsIs()
    {
        var (transcriber, handler) = Create(HttpStatusCode.OK, Stream("stop", "x"));
        await transcriber.TranscribeAsync(new ImportDocument("photo.jpg", [1, 2], "image/jpeg"), [], CancellationToken.None);
        Assert.Contains("data:image/jpeg;base64,AQI=", handler.RequestBody);
    }

    [Fact]
    public async Task ACutAnswer_IsReported()
    {
        var (transcriber, _) = Create(HttpStatusCode.OK, Stream("length", "partial"));
        var error = await Assert.ThrowsAsync<TranscriptionException>(() => transcriber.TranscribeAsync(TwoPagePdf, [], CancellationToken.None));
        Assert.Contains("coupée", error.Message);
    }

    [Fact]
    public async Task ARefusedKey_PointsToTheVariable()
    {
        var (transcriber, _) = Create(HttpStatusCode.Unauthorized,
            "{\"error\":{\"message\":\"Invalid or missing API key\",\"type\":\"authentication_error\",\"code\":\"invalid_api_key\"}}");
        var error = await Assert.ThrowsAsync<TranscriptionException>(() => transcriber.TranscribeAsync(TwoPagePdf, [], CancellationToken.None));
        Assert.Contains("invalid_api_key", error.Message);
        Assert.Contains(RouterTabTranscriber.KeyVariable, error.Message);
    }

    [Fact]
    public async Task APdfWithoutPictures_IsRefusedBeforeAnyCall()
    {
        var (transcriber, handler) = Create(HttpStatusCode.OK, Stream("stop", "x"));
        await Assert.ThrowsAsync<TranscriptionException>(() =>
            transcriber.TranscribeAsync(new ImportDocument("sheet.pdf", [1], "application/pdf"), [], CancellationToken.None));
        Assert.Null(handler.Request);
    }
}

/// <summary>
/// Real conversion: costs an API call, so it only runs when asked (GT_LIVE_TRANSCRIPTION=1). The
/// user's router is used when GT_ROUTER_API_KEY and GT_ROUTER_URL are set, else the Anthropic API
/// (ANTHROPIC_API_KEY).
/// GT_LIVE_PDF picks another sheet.
/// </summary>
public sealed class LiveTranscriptionTests(ITestOutputHelper output)
{
    [Fact]
    public async Task TeacherSheet_IsConvertedToAPlayableSong()
    {
        ITabTranscriber? transcriber = RouterTabTranscriber.FromEnvironment()
            ?? (ITabTranscriber?)(ClaudeTabTranscriber.FindApiKey() is { } key ? new ClaudeTabTranscriber(key) : null);
        if (Environment.GetEnvironmentVariable("GT_LIVE_TRANSCRIPTION") != "1" || transcriber is null)
        {
            output.WriteLine("Ignoré : GT_LIVE_TRANSCRIPTION=1 et une clé (GT_ROUTER_API_KEY avec GT_ROUTER_URL, ou ANTHROPIC_API_KEY) sont nécessaires.");
            return;
        }
        string sheet = Environment.GetEnvironmentVariable("GT_LIVE_PDF") is { Length: > 0 } other ? other : Assets.Tab("exemple-prof.pdf");
        var document = ImportDocument.Load(sheet);
        if (document.IsPdf && transcriber.WantsPageImages)
            document = document with { PageImages = await GuitarTeacher.App.Services.PdfPages.RenderPngAsync(sheet, 2400) };
        output.WriteLine($"Modèle : {transcriber.GetType().Name}");
        var progress = new Progress<string>(output.WriteLine);
        var result = await new TabImporter(transcriber).ImportAsync(document, progress);

        output.WriteLine($"Essais : {result.Attempts}");
        output.WriteLine(result.AlphaTex);
        Assert.True(result.Check.IsValid, result.Check.Error);
        Assert.NotEmpty(result.Check.Song!.Events);

        // The repository's sheet comes from exemple.tex: exact ground truth, note by note.
        if (sheet == Assets.Tab("exemple-prof.pdf"))
        {
            var expected = SongLoader.Load(Assets.Tab("exemple.tex")).Events;
            var got = result.Check.Song.Events;
            static string Key(ExpectedEvent e) => string.Join(",", e.Notes.Select(n => $"{n.String}/{n.Fret}"));
            int same = expected.Zip(got).Count(p => Key(p.First) == Key(p.Second) && Math.Abs(p.First.TimeSeconds - p.Second.TimeSeconds) < 0.05);
            output.WriteLine($"Identiques (cases, cordes, temps) : {same}/{expected.Count} ; événements obtenus : {got.Count}");
            Assert.True(same >= expected.Count * 0.9, $"{same}/{expected.Count}");
        }
    }

    [Fact]
    public void Editor_ShowsTheOriginalPageByPage_AndRemindsTheCodes()
    {
        var vm = new ImportViewModel();
        Assert.Equal("", vm.PageText);
        Assert.Null(vm.CurrentPage);
        Assert.False(vm.HasPages);
        Assert.False(vm.PreviousPageCommand.CanExecute(null));
        Assert.False(vm.NextPageCommand.CanExecute(null));
        Assert.Equal(["3.2", "(0.1 2.2)", ":8", "r", "-.2", "|"], vm.CodeHints.Select(c => c.Code));
        Assert.All(vm.CodeHints, c => Assert.NotEmpty(c.Hint));
    }
}
