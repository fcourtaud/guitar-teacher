using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.History;
using GuitarTeacher.Core.Settings;
using GuitarTeacher.Interop;

namespace GuitarTeacher.Tests;

public sealed class EffectViewModelTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "gt-tests-" + Guid.NewGuid().ToString("N"));
    private readonly FakePluginHost host = new();
    private SettingsStore Store => new(Path.Combine(dir, "settings.json"));
    private HistoryStore History => new(Path.Combine(dir, "history.db"));

    public void Dispose()
    {
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }

    [Fact]
    public async Task Load_UsesThePathAndRemembersToLoadAtStartup()
    {
        var vm = new EffectViewModel(host, Store, History);
        Assert.Equal(EffectSettings.GuitarRigPath, vm.PluginPath);

        await vm.LoadCommand.ExecuteAsync(null);

        Assert.True(vm.IsLoaded);
        Assert.Equal(EffectSettings.GuitarRigPath, host.LoadedPath);
        Assert.Contains("Guitar Rig 7 chargé", vm.Status);
        Assert.True(Store.Load().Effect.LoadAtStartup);

        // Next start: loaded again on its own.
        var next = new EffectViewModel(new FakePluginHost(), Store, History);
        await next.StartAsync();
        Assert.True(next.IsLoaded);
    }

    [Fact]
    public async Task LoadFailure_IsShown()
    {
        host.LoadError = "No VST3 plugin found";
        var vm = new EffectViewModel(host, Store, History);
        await vm.LoadCommand.ExecuteAsync(null);

        Assert.False(vm.IsLoaded);
        Assert.True(vm.HasError);
        Assert.Contains("No VST3 plugin found", vm.Status);
    }

    [Fact]
    public async Task Unload_TurnsLoadAtStartupOff_ButClosingTheAppKeepsIt()
    {
        var vm = new EffectViewModel(host, Store, History);
        await vm.LoadCommand.ExecuteAsync(null);
        await vm.ReleaseForExitAsync();
        Assert.True(Store.Load().Effect.LoadAtStartup);

        await vm.LoadCommand.ExecuteAsync(null);
        await vm.UnloadCommand.ExecuteAsync(null);
        Assert.False(Store.Load().Effect.LoadAtStartup);
        Assert.Equal(2, host.Unloads);
    }

    [Fact]
    public async Task SongSound_IsKeptAndRestoredPerSong()
    {
        var vm = new EffectViewModel(host, Store, History);
        Assert.False(await vm.SavePresetAsync("a.gp", "A")); // no effect loaded yet

        await vm.LoadCommand.ExecuteAsync(null);
        host.State = [1, 2, 3];
        Assert.True(await vm.SavePresetAsync("a.gp", "A"));
        Assert.True(vm.HasPreset("a.gp"));

        host.State = [9];
        Assert.True(await vm.ApplyPresetAsync("a.gp"));
        Assert.Equal([1, 2, 3], host.AppliedState);
        Assert.False(await vm.ApplyPresetAsync("b.gp"));
    }

    [Fact]
    public async Task Bypass_IsSentToTheEngine()
    {
        var vm = new EffectViewModel(host, Store, History);
        await vm.LoadCommand.ExecuteAsync(null);
        vm.Bypass = true;
        Assert.True(host.Bypassed);
    }

    [Fact]
    public async Task GuitarRigButton_LoadsAppliesTheSongSoundThenShowsTheWindow()
    {
        var effect = new EffectViewModel(host, Store, History);
        var song = new SongViewModel { Effect = effect };
        string path = Assets.Tab("exemple.tex");
        Assert.True(song.Open(path), song.Error);

        // A sound kept for this song earlier.
        await effect.LoadCommand.ExecuteAsync(null);
        host.State = [4, 2];
        Assert.True(await effect.SavePresetAsync(song.Song!.SourcePath, "exemple"));
        await effect.UnloadCommand.ExecuteAsync(null);
        host.Calls.Clear();

        await song.OpenEffectCommand.ExecuteAsync(null);

        Assert.True(effect.IsLoaded);
        Assert.Equal(["load", "set-state", "show"], host.Calls);
        Assert.Equal([4, 2], host.AppliedState);
        Assert.Equal("Son mémorisé pour ce morceau.", song.SoundText);

        // Already loaded: the window only.
        host.Calls.Clear();
        await song.OpenEffectCommand.ExecuteAsync(null);
        Assert.Equal(["show"], host.Calls);
    }

    [Fact]
    public async Task GuitarRigButton_SaysWhyWhenTheEffectCannotLoad()
    {
        host.LoadError = "No VST3 plugin found";
        var song = new SongViewModel { Effect = new EffectViewModel(host, Store, History) };

        await song.OpenEffectCommand.ExecuteAsync(null);

        Assert.Contains("No VST3 plugin found", song.SoundText);
        Assert.Contains("Audio", song.SoundText);
        Assert.DoesNotContain("show", host.Calls);
    }

    private sealed class FakePluginHost : IPluginHost
    {
        public List<string> Calls { get; } = [];
        public string? LoadedPath, LoadError;
        public byte[] State = [];
        public byte[]? AppliedState;
        public bool Bypassed;
        public int Unloads;

        public Task LoadAsync(string vst3Path)
        {
            if (LoadError is not null)
                throw new EngineException(LoadError);
            LoadedPath = vst3Path;
            Calls.Add("load");
            return Task.CompletedTask;
        }

        public Task UnloadAsync() { Unloads++; return Task.CompletedTask; }
        public Task<byte[]> GetStateAsync() => Task.FromResult(State);
        public Task SetStateAsync(byte[] state) { AppliedState = state; Calls.Add("set-state"); return Task.CompletedTask; }
        public Task ShowEditorAsync(bool show) { Calls.Add("show"); return Task.CompletedTask; }
        public void SetBypass(bool bypass) => Bypassed = bypass;
    }
}
