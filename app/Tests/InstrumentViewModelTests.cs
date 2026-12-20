using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Settings;
using GuitarTeacher.Interop;

namespace GuitarTeacher.Tests;

/// <summary>Lot 13: the VST3 instrument (Kontakt) that plays the song.</summary>
public sealed class InstrumentViewModelTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), $"gt-instrument-{Guid.NewGuid():N}");
    private string SettingsPath => Path.Combine(folder, "settings.json");
    private string StatePath => Path.Combine(folder, "instrument.state");
    private string PluginPath => Path.Combine(folder, "Kontakt 8.vst3");

    public InstrumentViewModelTests()
    {
        Directory.CreateDirectory(PluginPath); // a VST3 is a folder
    }

    public void Dispose() => Directory.Delete(folder, true);

    private sealed class FakeHost : IInstrumentHost
    {
        public List<string> Calls { get; } = [];
        public byte[] State { get; set; } = [1, 2, 3];
        public int VisibleChecks { get; set; }

        public Task LoadAsync(string vst3Path) { Calls.Add($"load {Path.GetFileName(vst3Path)}"); return Task.CompletedTask; }
        public Task UnloadAsync() { Calls.Add("unload"); return Task.CompletedTask; }
        public Task<byte[]> GetStateAsync() => Task.FromResult(State);
        public Task SetStateAsync(byte[] state) { Calls.Add($"state {state.Length}"); return Task.CompletedTask; }
        public Task ShowEditorAsync(bool show) { Calls.Add($"editor {show}"); return Task.CompletedTask; }
        public Task<bool> IsEditorVisibleAsync() => Task.FromResult(VisibleChecks-- > 0);
    }

    private (InstrumentViewModel ViewModel, FakeHost Host, SettingsStore Store) Create()
    {
        var store = new SettingsStore(SettingsPath);
        store.Save(new AppSettings { Instrument = new InstrumentSettings { PluginPath = PluginPath } });
        var host = new FakeHost();
        return (new InstrumentViewModel(host, store, StatePath), host, store);
    }

    [Fact]
    public async Task Start_LoadsTheInstrument_WithItsKeptSound()
    {
        File.WriteAllBytes(StatePath, [9, 9, 9, 9]);
        var (vm, host, _) = Create();

        await vm.StartAsync();

        Assert.True(vm.IsLoaded);
        Assert.Equal(["load Kontakt 8.vst3", "state 4"], host.Calls);
        Assert.Equal("Accompagnement : Kontakt 8", vm.SourceText);
    }

    [Fact]
    public async Task Start_DoesNothing_WhenTheInstrumentIsNotInstalled()
    {
        var (vm, host, store) = Create();
        store.Save(store.Load() with { Instrument = new InstrumentSettings { PluginPath = Path.Combine(folder, "absent.vst3") } });
        vm = new InstrumentViewModel(host, store, StatePath);

        await vm.StartAsync();

        Assert.False(vm.IsLoaded);
        Assert.Empty(host.Calls);
        Assert.Equal("Accompagnement : notes FreePats", vm.SourceText);
    }

    [Fact]
    public async Task Start_DoesNothing_WithoutAKeptSound()
    {
        var (vm, host, _) = Create();

        await vm.StartAsync();

        Assert.False(vm.IsLoaded);
        Assert.Empty(host.Calls);
        Assert.Equal("Accompagnement : notes FreePats", vm.SourceText);
    }

    [Fact]
    public async Task ChooseSound_KeepsTheSound_WhenItsWindowCloses()
    {
        var (vm, host, _) = Create();
        await vm.LoadCommand.ExecuteAsync(null);
        host.State = [5, 6, 7];
        host.VisibleChecks = 2;

        await vm.ChooseSoundCommand.ExecuteAsync(null);

        Assert.Contains("editor True", host.Calls);
        Assert.Equal([5, 6, 7], File.ReadAllBytes(StatePath));
    }

    [Fact]
    public async Task Unload_IsRemembered_ForTheNextStart()
    {
        File.WriteAllBytes(StatePath, [9, 9, 9, 9]);
        var (vm, host, store) = Create();
        await vm.StartAsync();

        await vm.UnloadCommand.ExecuteAsync(null);

        Assert.False(vm.IsLoaded);
        Assert.False(store.Load().Instrument.Enabled);
        var next = new InstrumentViewModel(host, store, StatePath);
        await next.StartAsync();
        Assert.False(next.IsLoaded);
    }
}
