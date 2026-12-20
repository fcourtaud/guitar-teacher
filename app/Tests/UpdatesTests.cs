using GuitarTeacher.App.Services;
using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Settings;

namespace GuitarTeacher.Tests;

/// <summary>Lot 20: updates at start-up and in session, the setting that turns them off, the privacy notice.</summary>
public class UpdatesTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("gt-updates-").FullName;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private SettingsStore Store(UpdateSettings? updates = null)
    {
        var store = new SettingsStore(Path.Combine(folder, "settings.json"));
        if (updates is not null)
            store.Save(new AppSettings { Updates = updates });
        return store;
    }

    private sealed class FakeUpdates(bool installed, UpdateCheck answer, TimeSpan? delay = null, string version = "0.20.0") : IUpdateService
    {
        public int Checks, Downloads, Restarts;
        public bool IsInstalled => installed;
        public string CurrentVersion => version;

        public async Task<UpdateCheck> CheckAsync(CancellationToken cancellation = default)
        {
            Checks++;
            if (delay is { } wait)
                await Task.Delay(wait, cancellation);
            return answer;
        }

        public Task DownloadAsync(Action<int>? progress, CancellationToken cancellation = default)
        {
            Downloads++;
            progress?.Invoke(100);
            return Task.CompletedTask;
        }

        public void ApplyAndRestart() => Restarts++;
    }

    private static readonly UpdateCheck Newer = new(UpdateState.Available, "0.21.0");

    [Theory]
    [InlineData(new string[0], false, true, true, true, true)]
    [InlineData(new[] { "--mcp-stdio" }, false, true, true, true, false)] // started by Claude: never an update
    [InlineData(new string[0], true, true, true, true, false)]            // just restarted by an update
    [InlineData(new string[0], false, false, true, true, false)]          // development build
    [InlineData(new string[0], false, true, false, true, false)]          // turned off
    [InlineData(new string[0], false, true, true, false, false)]          // privacy notice not answered yet
    public void TheStartUpCheck_OnlyRunsForAPlainStartOfAnInstalledCopy(string[] args, bool restarted, bool installed, bool on, bool noticeSeen, bool expected) =>
        Assert.Equal(expected, StartupUpdate.ShouldCheck(args, restarted, installed, new UpdateSettings { CheckForUpdates = on, NoticeSeen = noticeSeen }));

    [Fact]
    public async Task ASlowServer_NeverHoldsTheStartUpLongerThanTheLimit()
    {
        var slow = new FakeUpdates(true, Newer, TimeSpan.FromSeconds(30));
        var watch = System.Diagnostics.Stopwatch.StartNew();

        var check = await StartupUpdate.CheckAsync(slow, TimeSpan.FromMilliseconds(100));

        Assert.Equal(UpdateState.Failed, check.State);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task NothingIsAsked_BeforeThePrivacyNoticeIsAnswered()
    {
        var service = new FakeUpdates(true, Newer);
        var vm = new UpdatesViewModel(service, Store());

        Assert.True(vm.NoticeVisible);
        await vm.CheckNowAsync();
        Assert.Equal(0, service.Checks);

        await vm.AcceptNoticeCommand.ExecuteAsync(null);

        Assert.False(vm.NoticeVisible);
        Assert.Equal(1, service.Checks);
        Assert.True(vm.IsAvailable);
        Assert.Equal("Mise à jour 0.21.0", vm.UpdateText);
        Assert.True(new SettingsStore(Path.Combine(folder, "settings.json")).Load().Updates.NoticeSeen);
    }

    [Fact]
    public async Task AnUpdate_IsOnlyInstalledWhenThePlayerClicks()
    {
        var service = new FakeUpdates(true, Newer);
        var vm = new UpdatesViewModel(service, Store(new UpdateSettings { NoticeSeen = true }));

        await vm.CheckNowAsync();
        Assert.True(vm.IsAvailable);
        Assert.Equal(0, service.Downloads + service.Restarts);

        await vm.InstallCommand.ExecuteAsync(null);
        Assert.Equal(1, service.Downloads);
        Assert.Equal(1, service.Restarts);
    }

    [Fact]
    public async Task Declining_TurnsTheChecksOff_AndKeepsIt()
    {
        var service = new FakeUpdates(true, Newer);
        var store = Store();
        var vm = new UpdatesViewModel(service, store);

        vm.DeclineUpdatesCommand.Execute(null);
        await vm.CheckNowAsync();

        Assert.Equal(0, service.Checks);
        Assert.False(vm.NoticeVisible);
        var saved = store.Load().Updates;
        Assert.False(saved.CheckForUpdates);
        Assert.True(saved.NoticeSeen);
        Assert.False(new UpdatesViewModel(service, store).CheckForUpdates);
    }

    [Fact]
    public async Task ADevelopmentBuild_ShowsNoNoticeAndNeverChecks()
    {
        var service = new FakeUpdates(false, Newer);
        var vm = new UpdatesViewModel(service, Store());

        await vm.CheckNowAsync();

        Assert.False(vm.NoticeVisible);
        Assert.Equal(0, service.Checks);
        Assert.Equal("Version 0.20.0", vm.VersionText);
    }

    [Fact]
    public async Task ANetworkFailure_LeavesNoButton()
    {
        var vm = new UpdatesViewModel(new FakeUpdates(true, new UpdateCheck(UpdateState.Failed, Error: "hors ligne")),
                                      Store(new UpdateSettings { NoticeSeen = true }));
        await vm.CheckNowAsync();
        Assert.False(vm.IsAvailable);
        Assert.Equal("hors ligne", vm.Error);
    }

    [Theory]
    [InlineData("0.19.0", true)]   // updated since the last start
    [InlineData(null, true)]       // updated from a version that did not keep the last one
    [InlineData("0.20.0", false)]  // the same version again
    public void WhatsNew_IsOfferedOnceAfterAnUpdate(string? lastVersion, bool expected)
    {
        var vm = new UpdatesViewModel(new FakeUpdates(true, Newer), Store(new UpdateSettings { NoticeSeen = true, LastVersion = lastVersion }));

        Assert.Equal(expected, vm.WhatsNewVisible);
        Assert.Equal("0.20.0", Store().Load().Updates.LastVersion);
        Assert.False(new UpdatesViewModel(new FakeUpdates(true, Newer), Store()).WhatsNewVisible); // once only
    }

    [Fact]
    public void WhatsNew_IsNotOfferedAtTheFirstStart_NorForADevelopmentBuild()
    {
        var first = new UpdatesViewModel(new FakeUpdates(true, Newer), Store());
        Assert.False(first.WhatsNewVisible);
        Assert.Equal("0.20.0", Store().Load().Updates.LastVersion);

        File.Delete(Path.Combine(folder, "settings.json"));
        var dev = new UpdatesViewModel(new FakeUpdates(false, Newer), Store(new UpdateSettings { NoticeSeen = true, LastVersion = "0.19.0" }));
        Assert.False(dev.WhatsNewVisible);
        Assert.Equal("0.19.0", Store().Load().Updates.LastVersion);
    }

    [Fact]
    public void WhatsNew_OpensTheNewsPage_AndGoesAway()
    {
        var vm = new UpdatesViewModel(new FakeUpdates(true, Newer, version: "0.23.0"), Store(new UpdateSettings { NoticeSeen = true, LastVersion = "0.22.0" }));
        var opened = new List<string>();
        vm.OpenUrl = opened.Add;

        Assert.Equal("Guitar Teacher est passé à la version 0.23.0. Découvre ce qui change.", vm.WhatsNewText);
        vm.OpenWhatsNewCommand.Execute(null);

        Assert.False(vm.WhatsNewVisible);
        Assert.Equal(["https://guitar-teacher.cheapbutsmart.com/aide/nouveautes.html"], opened);
    }
}
