using System.IO.Compression;
using System.Net;
using GuitarTeacher.App.Services;
using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Import;
using GuitarTeacher.Core.Settings;

namespace GuitarTeacher.Tests;

/// <summary>Lot 21: the contributor sessions sent to the developer's depot.</summary>
public sealed class ContributorUploadTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("gt-upload-").FullName;
    private readonly MemoryCredentialStore credentials = new();

    public void Dispose() => Directory.Delete(root, recursive: true);

    private string Folder => Path.Combine(root, "contributeur");

    /// <summary>Answers each request with the next status, and keeps what was sent.</summary>
    private sealed class Depot(params HttpStatusCode[] answers) : HttpMessageHandler
    {
        private int next;
        public readonly List<(HttpMethod Method, string Url, string? Auth, string? Type, byte[] Body)> Requests = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            byte[] body = request.Content is null ? [] : await request.Content.ReadAsByteArrayAsync(cancellationToken);
            Requests.Add((request.Method, request.RequestUri!.ToString(), request.Headers.Authorization?.ToString(),
                          request.Content?.Headers.ContentType?.MediaType, body));
            var status = answers[Math.Min(next++, answers.Length - 1)];
            return new HttpResponseMessage(status);
        }
    }

    private void Session(string name, bool withTake = true)
    {
        string path = Path.Combine(Folder, name);
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, "seance.json"), "{}");
        File.WriteAllText(Path.Combine(path, "attendus.csv"), "0;1");
        if (withTake)
            File.WriteAllBytes(Path.Combine(path, "prise.wav"), new byte[100]);
    }

    private ContributorViewModel Create(Depot depot, bool playing = false)
    {
        var store = new SettingsStore(Path.Combine(root, "settings.json"));
        return new ContributorViewModel(store, new AudioSetupViewModelTests.FakeAudioEngine(), () => true, () => null, () => 70, Folder,
                                        installedCopy: true, credentials: credentials, handler: depot, isPlaying: () => playing);
    }

    [Fact]
    public async Task EachSession_GoesAsAFlatZip_WithTheCode_ThenToSent()
    {
        Session("20261220-100000");
        Session("20261220-110000", withTake: false);
        credentials.Write(ContributorUploader.CodeTarget, "code-prof");
        var depot = new Depot(HttpStatusCode.Created);
        var vm = Create(depot);
        vm.AutoUpload = true;

        await vm.TrySendAsync();

        Assert.Equal(2, depot.Requests.Count);
        var first = depot.Requests[0];
        Assert.Equal("https://guitar-teacher.cheapbutsmart.com/contrib/upload", first.Url);
        Assert.Equal("Bearer code-prof", first.Auth);
        Assert.Equal("application/zip", first.Type);
        using (var zip = new ZipArchive(new MemoryStream(first.Body)))
            Assert.Equal(["attendus.csv", "prise.wav", "seance.json"], zip.Entries.Select(e => e.FullName).Order());
        Assert.Equal(2, Directory.GetDirectories(Path.Combine(Folder, "envoye")).Length);
        Assert.Equal(0, vm.PendingCount);
        Assert.Contains("2 séances envoyées, 0 en attente", vm.PendingText);
        Assert.Equal(2, new SettingsStore(Path.Combine(root, "settings.json")).Load().Contributor!.Uploaded);
    }

    [Fact]
    public async Task NothingLeaves_WithoutTheOption_WithoutACode_OrWhileASongPlays()
    {
        Session("20261220-100000");
        var depot = new Depot(HttpStatusCode.Created);

        var off = Create(depot);
        credentials.Write(ContributorUploader.CodeTarget, "c");
        await off.TrySendAsync(); // option off
        var playing = Create(depot, playing: true);
        playing.AutoUpload = true;
        await playing.TrySendAsync(); // a song plays
        credentials.Delete(ContributorUploader.CodeTarget);
        var noCode = Create(depot);
        await noCode.TrySendAsync(); // option saved on, but no code

        Assert.Empty(depot.Requests);
        Assert.Equal(1, noCode.PendingCount);
    }

    [Fact]
    public async Task ARefusedCode_StopsAndSaysSo_ANetworkError_RetriesLater()
    {
        Session("20261220-100000");
        Session("20261220-110000");
        credentials.Write(ContributorUploader.CodeTarget, "c");

        var refused = Create(new Depot(HttpStatusCode.Unauthorized));
        refused.AutoUpload = true;
        await refused.TrySendAsync();
        Assert.True(refused.UploadError);
        Assert.Contains("Code refusé", refused.UploadText);
        Assert.False(refused.RetryLater);
        Assert.Equal(2, refused.PendingCount);

        var busy = Create(new Depot(HttpStatusCode.Created, HttpStatusCode.ServiceUnavailable));
        await busy.TrySendAsync();
        Assert.True(busy.RetryLater);
        Assert.Equal(1, busy.PendingCount);
    }

    [Fact]
    public async Task ASessionTheDepotRefuses_StaysForTheManualExport_AndTheOthersGo()
    {
        Session("20261220-100000");
        Session("20261220-110000");
        credentials.Write(ContributorUploader.CodeTarget, "c");
        var depot = new Depot(HttpStatusCode.UnsupportedMediaType, HttpStatusCode.Created);
        var vm = Create(depot);
        vm.AutoUpload = true;

        await vm.TrySendAsync();

        Assert.Equal(1, vm.PendingCount);
        Assert.True(vm.ExportCommand.CanExecute(null));
        Assert.Contains("Exporter pour le développeur", vm.UploadText);
        await vm.TrySendAsync();
        Assert.Equal(2, depot.Requests.Count); // the refused one is not sent again
    }

    [Fact]
    public async Task TheCode_IsKeptInTheCredentialStore_NeverInTheSettings_AndTested()
    {
        var depot = new Depot(HttpStatusCode.NoContent, HttpStatusCode.Unauthorized);
        var vm = Create(depot);
        vm.NewCode = "secret-code-42";
        vm.SaveCodeCommand.Execute(null);

        Assert.Equal("secret-code-42", credentials.Read(ContributorUploader.CodeTarget));
        Assert.True(vm.HasCode);
        Assert.Equal("", vm.NewCode);
        vm.AutoUpload = true;
        Assert.DoesNotContain("secret-code-42", File.ReadAllText(Path.Combine(root, "settings.json")));

        await vm.TestCodeCommand.ExecuteAsync(null);
        Assert.Equal("Code reconnu par le serveur.", vm.UploadText);
        Assert.Equal("https://guitar-teacher.cheapbutsmart.com/contrib/ping", depot.Requests[0].Url);
        await vm.TestCodeCommand.ExecuteAsync(null);
        Assert.True(vm.UploadError);

        vm.ForgetCodeCommand.Execute(null);
        Assert.Null(credentials.Read(ContributorUploader.CodeTarget));
        Assert.False(vm.AutoUpload);
    }
}
