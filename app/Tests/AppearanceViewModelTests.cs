using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Settings;

namespace GuitarTeacher.Tests;

/// <summary>Lot 18: the appearance picker (swatches, free colour, kept in the settings).</summary>
public sealed class AppearanceViewModelTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "gt-appearance-" + Guid.NewGuid().ToString("N"));
    private readonly SettingsStore store;

    public AppearanceViewModelTests()
    {
        Directory.CreateDirectory(folder);
        store = new SettingsStore(Path.Combine(folder, "settings.json"));
    }

    public void Dispose() => Directory.Delete(folder, true);

    [Fact]
    public void Starts_OnTheAmber_WithItsSwatchSelected()
    {
        var vm = new AppearanceViewModel(store);
        Assert.Equal(8, vm.Swatches.Count);
        Assert.Equal("Ambre", Assert.Single(vm.Swatches, s => s.IsSelected).Name);
        Assert.Equal(12, vm.Derived.Count);
    }

    [Fact]
    public void PickingASwatch_SelectsIt_AndKeepsIt()
    {
        var vm = new AppearanceViewModel(store);
        vm.Swatches.Single(s => s.Name == "Bleu").PickCommand.Execute(null);
        Assert.Equal("Bleu", Assert.Single(vm.Swatches, s => s.IsSelected).Name);
        Assert.Equal("#5EA8F2", store.Load().Appearance.BaseColor);
        Assert.Equal("Bleu", Assert.Single(new AppearanceViewModel(store).Swatches, s => s.IsSelected).Name);
    }

    [Fact]
    public void AFreeColour_IsApplied_AndNoSwatchIsSelected()
    {
        var vm = new AppearanceViewModel(store) { CustomHex = "#123abc" };
        vm.ApplyCustomCommand.Execute(null);
        Assert.Null(vm.Error);
        Assert.Equal("#123ABC", vm.CustomHex);
        Assert.DoesNotContain(vm.Swatches, s => s.IsSelected);
        Assert.Equal("#123ABC", store.Load().Appearance.BaseColor);
    }

    [Fact]
    public void AnUnreadableColour_IsRefused_AndNothingIsKept()
    {
        var vm = new AppearanceViewModel(store) { CustomHex = "bleu" };
        vm.ApplyCustomCommand.Execute(null);
        Assert.NotNull(vm.Error);
        Assert.Equal(ThemePalette.DefaultBase, store.Load().Appearance.BaseColor);
    }

    [Fact]
    public void KeepingTheColour_LeavesTheOtherSettingsAlone()
    {
        store.Save(store.Load() with { Tuner = new TunerSettings { Tuning = "drop D" } });
        new AppearanceViewModel(store).Choose("#A98BF0");
        Assert.Equal("drop D", store.Load().Tuner.Tuning);
    }

    [Fact]
    public void TheMode_IsChosenFromSegments_AndKept()
    {
        var vm = new AppearanceViewModel(store);
        Assert.True(vm.IsDark);
        vm.SetModeCommand.Execute("Light");
        Assert.True(vm.IsLight);
        Assert.Equal(ThemeMode.Light, store.Load().Appearance.Mode);
        Assert.Contains("\"Light\"", File.ReadAllText(Path.Combine(folder, "settings.json")));
        Assert.True(new AppearanceViewModel(store).IsLight);
        vm.SetModeCommand.Execute("System");
        Assert.Equal(ThemeMode.System, store.Load().Appearance.Mode);
    }
}
