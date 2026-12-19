using System.IO.Pipelines;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using GuitarTeacher.App.Mcp;
using GuitarTeacher.App.ViewModels;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace GuitarTeacher.Tests;

/// <summary>Lot 16: "--mcp-stdio", the bridge Claude Desktop starts, relayed to the app's HTTP server.</summary>
public sealed class McpStdioBridgeTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "gt-bridge-" + Guid.NewGuid().ToString("N"));

    public McpStdioBridgeTests() => Directory.CreateDirectory(folder);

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

    [Fact]
    public async Task AClaudeClientOverStdio_ListsAndCallsTheAppTools_ThroughTheBridge()
    {
        int port = FreePort();
        var editor = new ImportViewModel(() => null, checkDelay: TimeSpan.Zero, newTabDirectory: folder);
        await using var host = await McpServerHost.StartAsync(port, new TabTools(editor, new InlineUi()));

        // Claude's side writes into toBridge and reads fromBridge, as over a process's stdin/stdout.
        var toBridge = new Pipe();
        var fromBridge = new Pipe();
        var bridge = new McpStdioBridge(new StreamReader(toBridge.Reader.AsStream(), Encoding.UTF8),
                                        new StreamWriter(fromBridge.Writer.AsStream(), new UTF8Encoding(false)) { NewLine = "\n" },
                                        new Uri(host.Address));
        var running = bridge.RunAsync();
        await using (var client = await McpClient.CreateAsync(
                         new StreamClientTransport(toBridge.Writer.AsStream(), fromBridge.Reader.AsStream())))
        {
            var names = (await client.ListToolsAsync()).Select(t => t.Name).ToHashSet();
            Assert.Contains("read_pdf", names);
            Assert.Contains("add_to_library", names);
            Assert.Contains("new_tab", names);

            var created = await client.CallToolAsync("new_tab", new Dictionary<string, object?> { ["title"] = "Par le pont" });
            Assert.True(created.IsError is null or false);
            Assert.Contains("Par le pont", string.Join("\n", created.Content.OfType<TextContentBlock>().Select(c => c.Text)));

            var prompt = await client.GetPromptAsync("importer_pdf", new Dictionary<string, object?> { ["path"] = @"C:\partition.pdf" });
            Assert.Contains("read_pdf", Assert.IsType<TextContentBlock>(prompt.Messages[0].Content).Text);
        }
        toBridge.Writer.Complete(); // Claude closes stdin: the bridge stops
        await running.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task WithoutTheApp_ARequestGetsAClearError_AndANotificationNothing()
    {
        var output = new StringWriter { NewLine = "\n" };
        bool startAsked = false;
        var input = new StringReader(
            """{"jsonrpc":"2.0","method":"notifications/initialized"}""" + "\n" +
            """{"jsonrpc":"2.0","id":7,"method":"tools/list"}""" + "\n");
        var bridge = new McpStdioBridge(input, output, new Uri($"http://127.0.0.1:{FreePort()}/mcp"),
                                        _ => { startAsked = true; return Task.FromResult(false); });

        await bridge.RunAsync();

        Assert.True(startAsked);
        var line = Assert.Single(output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries));
        var answer = JsonNode.Parse(line)!;
        Assert.Equal(7, (int)answer["id"]!);
        Assert.Contains("lancer l'appli", (string)answer["error"]!["message"]!);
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
