using GuitarTeacher.Interop;

namespace GuitarTeacher.Tests;

// Loads the real gt_engine.dll: proves the C# <-> C++ bridge works end to end.
// Lists the real drivers but never opens a device.
[Collection(nameof(NativeEngineCollection))]
public class EngineInteropTests
{
    [Fact]
    public void Version_ComesFromTheNativeEngine()
    {
        Assert.Matches(@"^\d+\.\d+\.\d+ \(JUCE v8\.", Engine.Version);
    }

    [Fact]
    public void ListDevices_ReturnsTheWindowsDriverTypes()
    {
        Engine.Init();
        try
        {
            var types = Engine.ListDevices();
            Assert.Contains(types, t => t.Type == "Windows Audio (Exclusive Mode)" && t.SeparateInputsAndOutputs);
            Assert.All(types, t => Assert.True(t.Type == "ASIO" || t.Type.StartsWith("Windows Audio")));
            Assert.False(Engine.GetAudioState().Open);
        }
        finally
        {
            Engine.Shutdown();
        }
    }

    [Fact]
    public void Errors_AreReportedAsEngineExceptions()
    {
        Engine.Init();
        try
        {
            var ex = Assert.Throws<EngineException>(() => Engine.OpenAudio("DirectSound", "x", "y"));
            Assert.Contains("Unsupported", ex.Message);
        }
        finally
        {
            Engine.Shutdown();
        }
    }
}

// The native engine is a process-wide singleton: its tests must not run in parallel.
[CollectionDefinition(nameof(NativeEngineCollection), DisableParallelization = true)]
public class NativeEngineCollection;
