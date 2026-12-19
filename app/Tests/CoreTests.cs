using System.Runtime.InteropServices;
using GuitarTeacher.Core.Audio;
using GuitarTeacher.Core.Settings;
using GuitarTeacher.Interop;

namespace GuitarTeacher.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "gt-tests-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(dir, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }

    [Fact]
    public void MissingFile_GivesDefaults()
    {
        var settings = new SettingsStore(FilePath).Load();
        Assert.False(settings.Audio.HasDevice);
        Assert.True(settings.Audio.Monitoring);
    }

    [Fact]
    public void SavedSettings_AreReloaded()
    {
        var store = new SettingsStore(FilePath);
        var saved = new AppSettings
        {
            Audio = new AudioSettings
            {
                DeviceType = "ASIO", InputDevice = "ASIO4ALL v2", OutputDevice = "ASIO4ALL v2",
                InputChannel = 1, SampleRate = 48000, BufferSize = 128, Monitoring = false,
                LatencyMs = new() { ["ASIO|ASIO4ALL v2|ASIO4ALL v2|48000|128"] = 23.5 },
            },
        };
        store.Save(saved);

        var loaded = new SettingsStore(FilePath).Load().Audio;
        Assert.Equal(saved.Audio with { LatencyMs = loaded.LatencyMs }, loaded);
        Assert.Equal(saved.Audio.LatencyMs, loaded.LatencyMs);
    }

    [Fact]
    public void CorruptFile_GivesDefaults()
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(FilePath, "{ not json");
        Assert.False(new SettingsStore(FilePath).Load().Audio.HasDevice);
    }
}

public class LevelDisplayTests
{
    [Theory]
    [InlineData(1.0f, 0.0)]
    [InlineData(0.1f, -20.0)]
    [InlineData(0.0f, LevelDisplay.FloorDb)]
    [InlineData(1e-9f, LevelDisplay.FloorDb)]
    public void ToDb_IsClampedToTheMeterRange(float linear, double expected) =>
        Assert.Equal(expected, LevelDisplay.ToDb(linear), precision: 6);

    [Fact]
    public void Display_RisesAtOnceAndFallsSlowly()
    {
        var display = new LevelDisplay();
        display.Update(1.0f);
        Assert.Equal(1.0, display.Fraction, precision: 6);

        display.Update(0.0f, fallDbPerUpdate: 6);
        Assert.Equal(-6.0, display.Db, precision: 6);
    }
}

public class InteropLayoutTests
{
    [Fact]
    public void GtEvent_MatchesTheNativeLayout() => Assert.Equal(64, Marshal.SizeOf<GtEvent>());

    [Fact]
    public void GtExpectedEvent_MatchesTheNativeLayout() => Assert.Equal(56, Marshal.SizeOf<GtExpectedEvent>());
}
