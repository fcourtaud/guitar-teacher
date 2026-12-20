using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using GuitarTeacher.App.Mcp;
using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Editing;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace GuitarTeacher.Tests;

/// <summary>Runs the tools' work inline: tests have no UI thread.</summary>
internal sealed class InlineUi : IUiInvoker
{
    public Task<T> InvokeAsync<T>(Func<Task<T>> action) => action();
}

/// <summary>Lot 12: the MCP tools act on the editor as the user does, through its undo history.</summary>
public sealed class McpTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "gt-mcp-" + Guid.NewGuid().ToString("N"));
    private int shown;

    public McpTests() => Directory.CreateDirectory(folder);

    public void Dispose()
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private ImportViewModel NewEditor() => new(() => null, checkDelay: TimeSpan.Zero, newTabDirectory: folder);

    private async Task<(ImportViewModel Editor, TabTools Tools, string Path)> OpenExampleAsync()
    {
        string path = Path.Combine(folder, "exemple.tex");
        File.Copy(Assets.Tab("exemple.tex"), path);
        var editor = NewEditor();
        await editor.OpenDraftAsync(path);
        return (editor, new TabTools(editor, new InlineUi(), () => shown++), path);
    }

    [Fact]
    public async Task Reading_GivesTheTabAndItsMeasures_NumberedAsOnScreen()
    {
        var (_, tools, path) = await OpenExampleAsync();

        var info = await tools.GetTabInfo();
        Assert.Equal("Exercice de démonstration", info.Tab.Title);
        Assert.Equal(6, info.Tab.MeasureCount);
        Assert.Equal("4/4", info.Tab.TimeSignature);
        Assert.Contains("standard", info.Tab.Tuning);
        Assert.Equal(path, info.File);
        Assert.Contains("mesure 4 : 100", info.Tab.TempoChanges);

        var measures = (await tools.GetMeasures(2, 3)).Measures;
        Assert.Equal([2, 3], measures.Select(m => m.Number));
        Assert.True(measures[0].RepeatStart);
        Assert.Equal(2, measures[1].RepeatEndCount);
        Assert.Equal(@"\ro :4 2.5 3.5 0.4 2.4", measures[0].AlphaTex);
        Assert.True(measures[1].Beats[3].Rest);
    }

    [Fact]
    public async Task SetNote_ChangesTheEditorText_ShowsTheDiff_AndUndoComesBack()
    {
        var (editor, tools, _) = await OpenExampleAsync();
        string original = editor.AlphaTex;

        string answer = await tools.SetNote(measure: 2, @string: 4, fret: 2, beat_position: 3);

        Assert.Contains(@"- \ro :4 2.5 3.5 0.4 2.4", answer);
        Assert.Contains(@"+ \ro :4 2.5 3.5 2.4 2.4", answer);
        Assert.Contains("save", answer);
        Assert.Contains(@"\ro :4 2.5 3.5 2.4 2.4", editor.AlphaTex);
        Assert.NotNull(editor.Song); // checked at once: the rendering follows
        Assert.True(editor.UndoCommand.CanExecute(null));
        Assert.Equal(1, shown);

        string undone = await tools.Undo();
        Assert.Contains(@"+ \ro :4 2.5 3.5 0.4 2.4", undone);
        Assert.Equal(original, editor.AlphaTex); // the user's own text, as it was
        Assert.True(editor.RedoCommand.CanExecute(null));

        await tools.Redo();
        Assert.Contains(@"\ro :4 2.5 3.5 2.4 2.4", editor.AlphaTex);
    }

    [Fact]
    public async Task ARefusedEdit_ChangesNothing_AndSaysWhy()
    {
        var (editor, tools, _) = await OpenExampleAsync();
        string before = editor.AlphaTex;

        var ex = await Assert.ThrowsAsync<McpException>(() => tools.ReplaceMeasures(2, 2, ":4 0.1 0.1 0.1"));

        Assert.Contains("il manque une noire", ex.Message);
        Assert.Equal(before, editor.AlphaTex);
        Assert.False(editor.UndoCommand.CanExecute(null));
        Assert.Equal(0, shown);
    }

    [Fact]
    public async Task HandTypingAndCommands_ShareOneHistory()
    {
        var (editor, tools, _) = await OpenExampleAsync();
        string original = editor.AlphaTex;
        editor.AlphaTex = original.Replace("0.6 2.6 3.6 0.5", "0.6 2.6 3.6 1.5");
        await editor.CheckNowAsync(); // typing, recorded when checked
        string typed = editor.AlphaTex;

        await tools.SetNote(measure: 1, @string: 6, fret: 5, beat_position: 1);
        await tools.Undo();
        Assert.Equal(typed, editor.AlphaTex);
        await tools.Undo();
        Assert.Equal(original, editor.AlphaTex);
        Assert.Equal("Rien à annuler.", await tools.Undo());
    }

    [Fact]
    public async Task Validate_ReportsWithoutChanging()
    {
        string path = Path.Combine(folder, "bancale.tex");
        File.WriteAllText(path, "\\title \"x\"\n:4 0.1 0.1 0.1 0.1 | :4 0.1 0.1 0.1");
        var editor = NewEditor();
        await editor.OpenDraftAsync(path);
        var tools = new TabTools(editor, new InlineUi());

        string report = await tools.Validate();

        Assert.Contains("Mesure 2 : incomplète", report);
        Assert.Equal(File.ReadAllText(path), editor.AlphaTex);
    }

    [Fact]
    public async Task NothingOpen_ToolsSaySo()
    {
        var tools = new TabTools(NewEditor(), new InlineUi());
        var ex = await Assert.ThrowsAsync<McpException>(() => tools.GetTabInfo());
        Assert.Contains("new_tab", ex.Message);
    }

    [Fact]
    public async Task NewTab_CreatesAndOpensTheFile_SaveWritesTheEdits()
    {
        var editor = NewEditor();
        var tools = new TabTools(editor, new InlineUi(), () => shown++);

        string answer = await tools.NewTab("Riff du jour", tempo: 100, time_signature: "3/4", tuning: "drop D");
        string path = Path.Combine(folder, "Riff du jour.tex");
        Assert.Contains(path, answer);
        Assert.True(File.Exists(path));
        Assert.Equal(path, editor.TexPath);
        Assert.True(editor.IsDraft);

        await tools.ReplaceMeasures(1, 1, ":4 0.6 3.6 5.6 | :2 (0.6 0.5) :4 r");
        Assert.DoesNotContain("5.6", File.ReadAllText(path)); // not saved yet
        Assert.Contains($"Enregistré : {path}", await tools.Save());
        var saved = TabDocument.Load(File.ReadAllText(path));
        Assert.Equal(2, saved.MeasureCount);
        Assert.Equal("3/4", TabDocument.Signature(saved.Score.MasterBars[1]));

        // Unsaved edits are never thrown away by a new tablature.
        await tools.SetNote(measure: 1, @string: 6, fret: 7, beat_position: 1);
        var refused = await Assert.ThrowsAsync<McpException>(() => tools.NewTab("Autre"));
        Assert.Contains("non enregistrées", refused.Message);
        await tools.Save();

        // A second tablature with the same title gets a file of its own.
        await tools.NewTab("Riff du jour");
        Assert.Equal(Path.Combine(folder, "Riff du jour (2).tex"), editor.TexPath);
    }

    [Fact]
    public async Task RenderMeasures_GivesAPicture()
    {
        var (_, tools, _) = await OpenExampleAsync();
        var blocks = (await tools.RenderMeasures(1, 2, 800)).ToList();
        var image = Assert.IsType<ImageContentBlock>(blocks[1]);
        Assert.Equal("image/png", image.MimeType);
        Assert.Equal([0x89, 0x50, 0x4E, 0x47], image.DecodedData.ToArray().Take(4));
    }

    [Fact]
    public void Conventions_Examples_AreValidAlphaTex()
    {
        // Every construction the conventions teach, read back without a problem.
        string bars = ":4 5.3{h} 7.3 5.3{sl} 7.3 | :4 7.3{b (0 4)} 0.6{pm} x.6 5.2{v} | "
                    + ":8 0.1{tu 3} 1.1{tu 3} 3.1{tu 3} r :4 5.3{d} :8 3.2 -.2 | "
                    + "\\ts 3 4 :4 (0.6 2.5 2.4) r r | \\ts 4 4 \\ro \\section \"A\" \"Couplet\" \\tempo 100 :1 0.6 | \\rc 2 :1 0.5";
        var document = TabDocument.Load(TabEditor.NewTab("Conventions", null, 90, "4/4", "standard", bars));
        Assert.Empty(TabValidator.Check(document));
        Assert.Contains("hammer-on", TabGuide.ConventionsText);
    }

    [Fact]
    public async Task OverHttp_DescribingAFourBarScore_GivesBackExactlyThoseBars()
    {
        int port = FreePort();
        var editor = NewEditor();
        await using var host = await McpServerHost.StartAsync(port, new TabTools(editor, new InlineUi()),
                                                              new PracticeTools(new SongViewModel(null, () => true), new InlineUi()));
        await using var client = await McpClient.CreateAsync(new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(host.Address),
            TransportMode = HttpTransportMode.StreamableHttp,
        }));

        var names = (await client.ListToolsAsync()).Select(t => t.Name).ToHashSet();
        string[] expected = ["get_tab_info", "get_measures", "render_measures", "set_note", "replace_measures",
                             "undo", "redo", "validate", "new_tab", "save", "set_chord", "set_metadata",
                             "get_practice_state", "set_practice_loop", "clear_practice_loop"];
        Assert.Superset(expected.ToHashSet(), names);
        var conventions = await client.ReadResourceAsync(TabGuide.ConventionsUri);
        Assert.Contains("corde de sol", Assert.IsType<TextResourceContents>(conventions.Contents[0]).Text, StringComparison.OrdinalIgnoreCase);
        var prompt = await client.GetPromptAsync("corriger_tablature", new Dictionary<string, object?> { ["correction"] = "mesure 2" });
        Assert.Contains("get_measures", Assert.IsType<TextContentBlock>(prompt.Messages[0].Content).Text);

        // « 4/4, 90 bpm, accordage standard. Mesure 1 : power chord de mi à vide en noires. Mesure 2 :
        // croches sur la corde de la, cases 0 0 3 3 5 5 3 3. Mesure 3 : accord de sol en blanches.
        // Mesure 4 : mi grave à vide, une ronde. »
        await Call(client, "new_tab", new() { ["title"] = "Dictée", ["tempo"] = 90, ["time_signature"] = "4/4", ["tuning"] = "standard" });
        await Call(client, "replace_measures", new()
        {
            ["from"] = 1,
            ["to"] = 1,
            ["alphatex"] = ":4 (0.6 2.5 2.4) (0.6 2.5 2.4) (0.6 2.5 2.4) (0.6 2.5 2.4) | :8 0.5 0.5 3.5 3.5 5.5 5.5 3.5 3.5 | "
                         + ":2 (3.6 2.5 0.4 0.3 0.2 3.1) (3.6 2.5 0.4 0.3 0.2 3.1) | :1 0.6",
        });
        string json = await Call(client, "get_measures", new() { ["from"] = 1, ["to"] = 4 });

        using var parsed = JsonDocument.Parse(json);
        var measures = parsed.RootElement.GetProperty("measures").EnumerateArray().ToList();
        string Described(JsonElement m) => string.Join(" ", m.GetProperty("beats").EnumerateArray().Select(b =>
            b.GetProperty("position").GetDouble().ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + b.GetProperty("duration").GetString() + ":"
            + string.Join(",", b.GetProperty("notes").EnumerateArray().Select(n => $"{n.GetProperty("string").GetInt32()}/{n.GetProperty("fret").GetInt32()}"))));
        Assert.Equal(4, measures.Count);
        Assert.Equal("1:noire:4/2,5/2,6/0 2:noire:4/2,5/2,6/0 3:noire:4/2,5/2,6/0 4:noire:4/2,5/2,6/0", Described(measures[0]));
        Assert.Equal("1:croche:5/0 1.5:croche:5/0 2:croche:5/3 2.5:croche:5/3 3:croche:5/5 3.5:croche:5/5 4:croche:5/3 4.5:croche:5/3", Described(measures[1]));
        Assert.Equal("1:blanche:1/3,2/0,3/0,4/0,5/2,6/3 3:blanche:1/3,2/0,3/0,4/0,5/2,6/3", Described(measures[2]));
        Assert.Equal("1:ronde:6/0", Described(measures[3]));
        Assert.Equal(90, TabDocument.Load(editor.AlphaTex).Score.Tempo);

        // A refused edit comes back as a tool error the model can read.
        var refused = await client.CallToolAsync("set_note", new Dictionary<string, object?> { ["measure"] = 9, ["string"] = 1, ["fret"] = 0, ["beat_position"] = 1 });
        Assert.True(refused.IsError);
        Assert.Contains("4 mesure(s)", Assert.IsType<TextContentBlock>(refused.Content[0]).Text);
    }

    [Fact]
    public async Task OverHttp_AClassicalSheetReadAsNotes_GetsItsFingeringFromTheApp()
    {
        int port = FreePort();
        var editor = NewEditor();
        await using var host = await McpServerHost.StartAsync(port, new TabTools(editor, new InlineUi()),
                                                              new PracticeTools(new SongViewModel(null, () => true), new InlineUi()));
        await using var client = await McpClient.CreateAsync(new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(host.Address),
            TransportMode = HttpTransportMode.StreamableHttp,
        }));
        Assert.Contains("write_measures_from_notes", (await client.ListToolsAsync()).Select(t => t.Name));
        var conventions = await client.ReadResourceAsync(TabGuide.ConventionsUri);
        Assert.Contains("format « notes »", Assert.IsType<TextResourceContents>(conventions.Contents[0]).Text);
        var prompt = await client.GetPromptAsync("importer_pdf", new Dictionary<string, object?> { ["path"] = "C:\\partition.pdf" });
        Assert.Contains("write_measures_from_notes", Assert.IsType<TextContentBlock>(prompt.Messages[0].Content).Text);

        // An invented waltz in 3/4: a held bass under a melody, then a chord.
        await Call(client, "new_tab", new() { ["title"] = "Valse", ["tempo"] = 100, ["time_signature"] = "3/4", ["tuning"] = "standard" });
        string diff = await Call(client, "write_measures_from_notes", new()
        {
            ["from"] = 1,
            ["to"] = 1,
            ["notes"] = ":4 (C4{lr s5 f3} G4) A4{f2} B4 | :2 (E3 B3 G4){d}",
        });
        Assert.Contains("3.5", diff);
        string json = await Call(client, "get_measures", new() { ["from"] = 1, ["to"] = 2 });
        using var parsed = JsonDocument.Parse(json);
        var measures = parsed.RootElement.GetProperty("measures").EnumerateArray().ToList();
        Assert.Equal(":4 (3.5{lr} 0.3) 2.3 0.2", measures[0].GetProperty("alphaTex").GetString()!.Replace("\\ts (3 4) \\tempo 100 ", ""));
        Assert.Equal(":2 (0.6 2.5 0.3){d}", measures[1].GetProperty("alphaTex").GetString());

        // A note out of the neck: refused with the bar and the note, nothing changes.
        string before = editor.AlphaTex;
        var refused = await client.CallToolAsync("write_measures_from_notes", new Dictionary<string, object?> { ["from"] = 2, ["to"] = 2, ["notes"] = ":2 C3{d}" });
        Assert.True(refused.IsError);
        Assert.Contains("C3", Assert.IsType<TextContentBlock>(refused.Content[0]).Text);
        Assert.Equal(before, editor.AlphaTex);
    }

    private PracticeTools OpenSong(out SongViewModel song)
    {
        song = new SongViewModel(null, () => true);
        Assert.True(song.Open(Assets.Tab("exemple.tex")), song.Error);
        return new PracticeTools(song, new InlineUi(), () => shown++);
    }

    [Fact]
    public async Task PracticeLoop_OnWholeBars_UsesTheBarLoop()
    {
        var tools = OpenSong(out var song);

        string answer = await tools.SetPracticeLoop(from_measure: 2, to_measure: 3, tempo_percent: 70);

        Assert.Contains("mesures 2 à 3", answer);
        Assert.True(song.LoopEnabled);
        Assert.True(song.HasBarLoop);
        Assert.Equal((2, 3), (song.LoopFromBar, song.LoopToBar));
        Assert.Equal(song.Song!.LoopSpan(2, 3), song.ActiveLoop);
        Assert.Equal(70, song.TempoPercent);
        Assert.Equal(1, shown);
        Assert.Equal("mesures 2 à 3", (await tools.GetPracticeState()).Loop);
    }

    [Fact]
    public async Task PracticeLoop_TheSecondBarAndItsWayIntoTheThird_EndsOnTheFirstNoteOfTheThird()
    {
        // « Je souhaite travailler la deuxième mesure et l'enchaînement avec la troisième. »
        var tools = OpenSong(out var song);

        await tools.SetPracticeLoop(from_measure: 2, to_measure: 3, to_beat: 1);

        Assert.True(song.HasPointLoop);
        Assert.Equal("mesure 2, temps 1 → mesure 3, temps 1", song.LoopPointsText);
        var s = song.Song!;
        var bar2 = s.Bars.First(b => b.BarIndex == 1);
        var bar3 = s.Bars.First(b => b.BarIndex == 2);
        var (start, end) = song.ActiveLoop!.Value;
        Assert.Equal(bar2.StartSeconds, start, 3);
        Assert.True(end > bar3.StartSeconds && end < bar3.EndSeconds, $"{end} hors du début de la mesure 3");
        // The chord on beat 1 of bar 3 is in the loop, the note on beat 2 is not.
        var inLoop = s.Events.Where(e => e.TimeSeconds >= start - 1e-6 && e.TimeSeconds < end - 1e-6).ToList();
        Assert.Equal(5, inLoop.Count);
        Assert.Equal(2, inLoop[^1].Notes.Count);

        Assert.Contains("en entier", await tools.ClearPracticeLoop());
        Assert.False(song.LoopEnabled);
    }

    [Fact]
    public async Task PracticeLoop_Refuses_WithTheReason()
    {
        var tools = OpenSong(out var songVm);
        var ex = await Assert.ThrowsAsync<McpException>(() => tools.SetPracticeLoop(from_measure: 5, to_measure: 9));
        Assert.Contains("6 mesures", ex.Message);
        ex = await Assert.ThrowsAsync<McpException>(() => tools.SetPracticeLoop(from_measure: 1, to_measure: 1, to_beat: 5));
        Assert.Contains("4 temps", ex.Message);

        // A refused loop changes nothing, not even the tempo asked with it.
        ex = await Assert.ThrowsAsync<McpException>(() => tools.SetPracticeLoop(from_measure: 1, to_measure: 2, to_beat: 9, tempo_percent: 60));
        Assert.Contains("temps", ex.Message);
        Assert.Equal(100, songVm.TempoPercent);
        Assert.False(songVm.LoopEnabled);

        var empty = new PracticeTools(new SongViewModel(null, () => true), new InlineUi());
        ex = await Assert.ThrowsAsync<McpException>(() => empty.SetPracticeLoop(from_measure: 1, to_measure: 2));
        Assert.Contains("Aucun morceau", ex.Message);
    }

    [Fact]
    public async Task ReadPdf_GivesOnePageAsAnImage_WithThePageCount()
    {
        var (_, tools, _) = await OpenExampleAsync();

        var blocks = (await tools.ReadPdf(Assets.Tab("exemple-prof.pdf"), page: 1, width: 900)).ToList();

        Assert.Contains("page 1 sur 1", Assert.IsType<TextContentBlock>(blocks[0]).Text);
        var image = Assert.IsType<ImageContentBlock>(blocks[1]);
        Assert.Equal("image/png", image.MimeType);
        Assert.Equal([0x89, 0x50, 0x4E, 0x47], image.DecodedData.ToArray().Take(4));
    }

    [Fact]
    public async Task ReadPdf_RefusesAMissingFile_AnotherFormat_AndAPageOutOfTheFile()
    {
        var (_, tools, path) = await OpenExampleAsync();

        var ex = await Assert.ThrowsAsync<McpException>(() => tools.ReadPdf(Path.Combine(folder, "absent.pdf")));
        Assert.Contains("introuvable", ex.Message);
        ex = await Assert.ThrowsAsync<McpException>(() => tools.ReadPdf(path));
        Assert.Contains("non pris en charge", ex.Message);
        ex = await Assert.ThrowsAsync<McpException>(() => tools.ReadPdf(Assets.Tab("exemple-prof.pdf"), page: 3));
        Assert.Contains("Page 3", ex.Message);
    }

    [Fact]
    public async Task AddToLibrary_SavesAndHandsTheTabToTheSongScreen_ButRefusesAnUnreadableOne()
    {
        var (editor, tools, path) = await OpenExampleAsync();
        string? played = null;
        editor.PlayRequested += p => played = p;

        await tools.ReplaceMeasures(1, 1, ":4 0.6 2.6 3.6 0.5");
        string answer = await tools.AddToLibrary();

        Assert.Equal(path, played);
        Assert.Contains("Exercice de démonstration", answer);
        Assert.Contains("bibliothèque", answer);
        Assert.Contains(":4 0.6 2.6 3.6 0.5", File.ReadAllText(path)); // saved before

        played = null;
        editor.AlphaTex = "\\title \"Cassé\" . :4 0.6 (";
        await Assert.ThrowsAsync<McpException>(() => tools.AddToLibrary());
        Assert.Null(played);
    }

    [Fact]
    public async Task OverHttp_AWebPageIsTurnedAway()
    {
        int port = FreePort();
        await using var host = await McpServerHost.StartAsync(port, new TabTools(NewEditor(), new InlineUi()));
        using var http = new HttpClient();
        var request = new HttpRequestMessage(HttpMethod.Post, host.Address) { Content = new StringContent("{}") };
        request.Headers.Add("Origin", "https://example.com");
        var response = await http.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static async Task<string> Call(McpClient client, string tool, Dictionary<string, object?> arguments)
    {
        var result = await client.CallToolAsync(tool, arguments);
        string text = string.Join("\n", result.Content.OfType<TextContentBlock>().Select(c => c.Text));
        Assert.True(result.IsError is null or false, text);
        return text;
    }

    private static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
