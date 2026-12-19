using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using GuitarTeacher.Core.Settings;

namespace GuitarTeacher.App.Mcp;

/// <summary>
/// Lot 16: <c>GuitarTeacher.App.exe --mcp-stdio</c>. Claude Desktop only starts local MCP servers as
/// command lines speaking over stdin/stdout; the server lives in the running app, over HTTP on
/// 127.0.0.1. This bridge relays each JSON-RPC line to it and writes the answers back, one per line,
/// so no Node.js bridge (mcp-remote) is needed. The server is stateless: no session to carry.
/// When the app is not running, the bridge starts it and waits for its server.
/// </summary>
public sealed class McpStdioBridge(TextReader input, TextWriter output, Uri endpoint,
                                   Func<CancellationToken, Task<bool>>? startApp = null, HttpMessageHandler? handler = null)
{
    public const string Argument = "--mcp-stdio";

    // The protocol version negotiated at initialize: over HTTP, it travels in a header.
    private string? protocolVersion;

    /// <summary>The process entry point: the address and the switch come from settings.json.</summary>
    public static int Run()
    {
        var mcp = new SettingsStore(SettingsStore.DefaultPath).Load().Mcp;
        var stdin = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
        var stdout = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = true };
        var endpoint = new Uri($"http://127.0.0.1:{mcp.Port}{McpServerHost.Path}");
        Func<CancellationToken, Task<bool>>? start = mcp.Enabled ? ct => StartAppAsync(endpoint, ct) : null;
        new McpStdioBridge(stdin, stdout, endpoint, start).RunAsync().GetAwaiter().GetResult();
        return 0;
    }

    public async Task RunAsync(CancellationToken cancellation = default)
    {
        using var http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        http.Timeout = TimeSpan.FromMinutes(10); // a long transcription call stays open
        while (await input.ReadLineAsync(cancellation) is { } line)
        {
            if (line.Trim().Length > 0)
                await ForwardAsync(http, line, cancellation);
        }
    }

    private async Task ForwardAsync(HttpClient http, string line, CancellationToken cancellation)
    {
        JsonNode? id = null;
        string? declaredVersion = null;
        var headers = new List<(string Name, string Value)>();
        try
        {
            var message = JsonNode.Parse(line);
            id = message?["id"]?.DeepClone();
            // Streamable HTTP routes by headers that repeat the body: the method, and the tool,
            // prompt or resource it names.
            if (message?["method"] is JsonValue m && m.TryGetValue(out string? method))
            {
                headers.Add(("Mcp-Method", method));
                if ((Text(message["params"]?["name"]) ?? Text(message["params"]?["uri"])) is { } name)
                    headers.Add(("Mcp-Name", name));
            }
            // A message may declare its version in params._meta ("…protocolVersion"): the header must say the same.
            if (message?["params"]?["_meta"] is JsonObject meta)
                declaredVersion = meta.Where(p => p.Key.EndsWith("protocolVersion", StringComparison.OrdinalIgnoreCase))
                                      .Select(p => p.Value?.GetValueKind() == JsonValueKind.String ? (string?)p.Value : null)
                                      .FirstOrDefault(v => v is not null);
        }
        catch (JsonException)
        {
            await WriteErrorAsync(null, -32700, "Message JSON illisible.");
            return;
        }

        string? version = declaredVersion ?? protocolVersion;
        if (version is not null)
            headers.Add(("MCP-Protocol-Version", version));
        var response = await TrySendAsync(http, line, headers, cancellation);
        if (response is null && startApp is not null && await startApp(cancellation))
            response = await TrySendAsync(http, line, headers, cancellation);
        if (response is null)
        {
            await WriteErrorAsync(id, -32000, startApp is null ? Disabled : NotRunning);
            return;
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.Accepted)
                return; // a notification: nothing comes back
            if (response.Content.Headers.ContentType?.MediaType == "text/event-stream")
            {
                await RelayEventsAsync(response, cancellation);
                return;
            }
            string body = (await response.Content.ReadAsStringAsync(cancellation)).Trim();
            if (body.StartsWith('{'))
                await WriteLineAsync(Compact(body));
            else if (id is not null)
                await WriteErrorAsync(id, -32000, $"Guitar Teacher a répondu {(int)response.StatusCode} : {body}");
        }
    }

    /// <summary>Null when nothing listens (the app is not running).</summary>
    private async Task<HttpResponseMessage?> TrySendAsync(HttpClient http, string line, List<(string Name, string Value)> headers,
                                                       CancellationToken cancellation)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(line, Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        foreach (var (name, value) in headers)
            request.Headers.TryAddWithoutValidation(name, value);
        try
        {
            return await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation);
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }

    // Server-sent events: each event's "data:" lines make one JSON-RPC message.
    private async Task RelayEventsAsync(HttpResponseMessage response, CancellationToken cancellation)
    {
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(cancellation), Encoding.UTF8);
        var data = new StringBuilder();
        while (await reader.ReadLineAsync(cancellation) is { } line)
        {
            if (line.Length == 0)
            {
                await FlushEventAsync(data);
                continue;
            }
            if (line.StartsWith("data:", StringComparison.Ordinal))
            {
                if (data.Length > 0)
                    data.Append('\n');
                data.Append(line.AsSpan(line.StartsWith("data: ", StringComparison.Ordinal) ? 6 : 5));
            }
        }
        await FlushEventAsync(data);
    }

    private async Task FlushEventAsync(StringBuilder data)
    {
        if (data.Length == 0)
            return;
        string message = data.ToString().Trim();
        data.Clear();
        if (message.StartsWith('{'))
            await WriteLineAsync(Compact(message));
    }

    private const string NotRunning = "Guitar Teacher ne répond pas : lancer l'appli, puis réessayer.";
    private const string Disabled = "Le pilotage par Claude est désactivé dans Guitar Teacher (settings.json, section Mcp, Enabled).";

    private Task WriteErrorAsync(JsonNode? id, int code, string message)
    {
        if (id is null && code != -32700)
            return Task.CompletedTask; // a notification gets no answer, even an error
        var error = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id,
            ["error"] = new JsonObject { ["code"] = code, ["message"] = message },
        };
        return WriteLineAsync(error.ToJsonString());
    }

    private async Task WriteLineAsync(string json)
    {
        try
        {
            if (JsonNode.Parse(json)?["result"]?["protocolVersion"] is JsonValue v && v.TryGetValue(out string? negotiated))
                protocolVersion = negotiated; // the answer to initialize
        }
        catch (JsonException)
        {
        }
        await output.WriteLineAsync(json);
        await output.FlushAsync();
    }

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue(out string? text) ? text : null;

    // One message per line on stdio: no line breaks inside.
    private static string Compact(string json) =>
        json.Contains('\n') ? JsonNode.Parse(json)!.ToJsonString() : json;

    /// <summary>Starts the app (this same executable, without the switch) and waits for its server.</summary>
    private static async Task<bool> StartAppAsync(Uri endpoint, CancellationToken cancellation)
    {
        if (Environment.ProcessPath is not { } exe)
            return false;
        bool running = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)).Length > 1;
        if (!running)
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true }); // no stdio handles inherited
        using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        var deadline = DateTime.UtcNow.AddSeconds(45);
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                using var response = await probe.GetAsync(endpoint, cancellation);
                return true; // any HTTP answer: the server is up
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                await Task.Delay(1000, cancellation);
            }
        }
        return false;
    }
}
