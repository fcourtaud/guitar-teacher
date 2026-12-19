using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using GuitarTeacher.Depot;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GuitarTeacher.Tests;

/// <summary>Lot 21: the depot of the contributor sessions, run on a local port.</summary>
public sealed class DepotTests : IAsyncLifetime
{
    private const string Code = "0a1b2c3d-4e5f6071-8293a4b5-c6d7e8f9";
    private readonly string folder = Directory.CreateTempSubdirectory("gt-depot-").FullName;
    private WebApplication? app;
    private HttpClient? http;
    private DepotOptions options = null!;
    private readonly ManualClock clock = new();

    private sealed class ManualClock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private string Received => Path.Combine(folder, "recus");

    public async Task InitializeAsync() => await StartAsync(new DepotOptions());

    private async Task StartAsync(DepotOptions limits)
    {
        string codes = Path.Combine(folder, "codes.txt");
        File.WriteAllLines(codes, ["# contributors", $"{CodeBook.Hash(Code)} prof", "not-a-hash someone"]);
        options = limits with { CodesFile = codes, Folder = Received };
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        app = builder.Build();
        DepotEndpoints.Map(app, options, clock);
        await app.StartAsync();
        string address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        http = new HttpClient { BaseAddress = new Uri(address) };
    }

    public async Task DisposeAsync()
    {
        http?.Dispose();
        if (app is not null)
            await app.DisposeAsync();
        Directory.Delete(folder, recursive: true);
    }

    private static byte[] SessionZip(params (string Name, int Bytes)[] files)
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (name, bytes) in files)
            {
                using var entry = archive.CreateEntry(name).Open();
                entry.Write(new byte[bytes]);
            }
        return memory.ToArray();
    }

    private static readonly byte[] Valid = SessionZip(("seance.json", 10), ("attendus.csv", 10), ("prise.wav", 1000), ("morceau.gp5", 10));

    private Task<HttpResponseMessage> UploadAsync(byte[] body, string? code = Code, string type = "application/zip")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/contrib/upload") { Content = new ByteArrayContent(body) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(type);
        if (code is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", code);
        return http!.SendAsync(request);
    }

    [Fact]
    public async Task Ping_KnowsTheCode()
    {
        var good = new HttpRequestMessage(HttpMethod.Get, "/contrib/ping");
        good.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Code);
        Assert.Equal(HttpStatusCode.NoContent, (await http!.SendAsync(good)).StatusCode);

        var bad = new HttpRequestMessage(HttpMethod.Get, "/contrib/ping");
        bad.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "wrong");
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.SendAsync(bad)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/contrib/ping")).StatusCode);
    }

    [Fact]
    public async Task ASession_IsKeptUnderItsContributor_WithNoPartLeft()
    {
        var response = await UploadAsync(Valid);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var files = Directory.GetFiles(Path.Combine(Received, "prof"));
        Assert.Equal("20261220-100000-1.zip", Path.GetFileName(Assert.Single(files)));
        Assert.Equal(Valid, File.ReadAllBytes(files[0]));

        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(Valid)).StatusCode);
        Assert.Contains(Directory.GetFiles(Path.Combine(Received, "prof")), f => f.EndsWith("20261220-100000-2.zip"));
    }

    [Fact]
    public async Task AnUnknownCode_IsRefused_AndNothingIsWritten()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await UploadAsync(Valid, "0000")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await UploadAsync(Valid, null)).StatusCode);
        Assert.False(Directory.Exists(Received));
    }

    [Theory]
    [InlineData("../seance.json")]
    [InlineData("dossier/seance.json")]
    [InlineData("autre.exe")]
    public async Task AZipWithOtherFiles_IsRefused(string name)
    {
        var response = await UploadAsync(SessionZip(("seance.json", 10), (name, 10)));
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.Empty(Directory.GetFiles(Path.Combine(Received, "prof"), "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task NotAZip_OrNotAZipType_IsRefused()
    {
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await UploadAsync([1, 2, 3, 4])).StatusCode);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await UploadAsync(Valid, type: "text/plain")).StatusCode);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await UploadAsync(SessionZip(("prise.wav", 10)))).StatusCode);
    }

    [Fact]
    public async Task TooLarge_IsRefused()
    {
        await DisposeAppAsync();
        await StartAsync(new DepotOptions { MaxUploadBytes = 500 });
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await UploadAsync(new byte[2000])).StatusCode);
    }

    [Fact]
    public async Task AFullQuota_IsSaid()
    {
        await DisposeAppAsync();
        await StartAsync(new DepotOptions { QuotaBytes = Valid.Length + 10 });
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(Valid)).StatusCode);
        Assert.Equal(HttpStatusCode.InsufficientStorage, (await UploadAsync(Valid)).StatusCode);
    }

    [Fact]
    public async Task TooManyUploads_WaitForTheHour()
    {
        await DisposeAppAsync();
        await StartAsync(new DepotOptions { UploadsPerHour = 2 });
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(Valid)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(Valid)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await UploadAsync(Valid)).StatusCode);
        clock.Now = clock.Now.AddMinutes(61);
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(Valid)).StatusCode);
    }

    [Fact]
    public void Codes_IgnoreBadLines_AndNamesMustBeFolderSafe()
    {
        var book = CodeBook.Parse([
            $"{CodeBook.Hash("a")} prof",
            $"{CodeBook.Hash("b")} ../etc",
            $"{CodeBook.Hash("c")} Avec Espace",
            "1234 court",
        ]);
        Assert.Equal("prof", Assert.Single(book).Value);
    }

    private async Task DisposeAppAsync()
    {
        http?.Dispose();
        if (app is not null)
            await app.DisposeAsync();
    }
}
