using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;
using ModelContextProtocol;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GuitarTeacher.App.Mcp;

/// <summary>
/// Lot 12: the MCP server inside the app (Streamable HTTP, on 127.0.0.1 only), through which Claude
/// reads and edits the tablature open in the editor.
/// </summary>
public sealed class McpServerHost : IAsyncDisposable
{
    public const string Path = "/mcp";

    private readonly WebApplication app;

    private McpServerHost(WebApplication app, string address)
    {
        this.app = app;
        Address = address;
    }

    /// <summary>"http://127.0.0.1:7337/mcp".</summary>
    public string Address { get; }

    /// <summary>Starts listening; throws <see cref="IOException"/> when the port is taken.</summary>
    public static async Task<McpServerHost> StartAsync(int port, TabTools tools, PracticeTools? practice = null,
                                                       CancellationToken cancellation = default, LibraryTools? library = null)
    {
        // Accents written as such in the JSON answers (French titles and messages), not é.
        var json = new JsonSerializerOptions(McpJsonUtilities.DefaultOptions) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrel(o => o.Listen(IPAddress.Loopback, port));
        var server = builder.Services
            .AddMcpServer(o =>
            {
                o.ServerInfo = new() { Name = "guitar-teacher", Title = "Guitar Teacher", Version = "1.0" };
                o.ServerInstructions =
                    "Pilote l'éditeur de tablatures de Guitar Teacher (appli de guitare de l'utilisateur) : lire, corriger ou écrire " +
                    "la tablature ouverte, en alphaTex. Lire la resource « " + TabGuide.ConventionsUri + " » (cordes, temps, durées, syntaxe) " +
                    "et get_measures avant de modifier ; chaque modification rend son diff et s'annule avec undo ; save enregistre. " +
                    "set_practice_loop place la boucle de travail sur le passage que l'utilisateur veut travailler, dans l'écran Morceau. " +
                    "Pour une partition PDF ou une photo : read_pdf en lit les pages, la tablature s'écrit avec new_tab et replace_measures, " +
                    "puis add_to_library l'ajoute à la bibliothèque (méthode : prompt importer_pdf).";
            })
            .WithHttpTransport(o => o.Stateless = true)
            .WithTools(tools, json)
            .WithResources<TabGuide>()
            .WithPrompts<TabGuide>();
        if (practice is not null)
            server.WithTools(practice, json);
        if (library is not null)
            server.WithTools(library, json); // lot 25: tags and collections of the library
        var app = builder.Build();
        app.Use(LocalOnly);
        app.MapMcp(Path);
        try
        {
            await app.StartAsync(cancellation);
        }
        catch (Exception ex) when (ex is IOException or Microsoft.AspNetCore.Connections.AddressInUseException)
        {
            await app.DisposeAsync();
            throw new IOException($"le port {port} est déjà utilisé", ex);
        }
        return new McpServerHost(app, $"http://127.0.0.1:{port}{Path}");
    }

    // 127.0.0.1 alone does not stop a web page in a browser from calling the server: requests must
    // name this machine (no DNS rebinding) and come from no web page, or from a local one.
    private static async Task LocalOnly(HttpContext context, Func<Task> next)
    {
        string host = context.Request.Host.Host;
        bool localHost = host is "127.0.0.1" or "localhost" or "[::1]" or "::1";
        string origin = context.Request.Headers.Origin.ToString();
        bool localOrigin = origin.Length == 0
            || (Uri.TryCreate(origin, UriKind.Absolute, out var uri) && uri.Host is "127.0.0.1" or "localhost");
        if (!localHost || !localOrigin)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        await next();
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            await app.StopAsync(timeout.Token);
        }
        finally
        {
            await app.DisposeAsync();
        }
    }
}
