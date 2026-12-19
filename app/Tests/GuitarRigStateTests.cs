using System.IO.Compression;
using System.Text;
using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Audio;
using GuitarTeacher.Core.History;
using GuitarTeacher.Core.Settings;
using GuitarTeacher.Interop;

namespace GuitarTeacher.Tests;

/// <summary>
/// Guitar Rig states and rack presets built here in the same layout as the real ones (no Native
/// Instruments file is committed): see <see cref="GuitarRigState"/>.
/// </summary>
internal static class GuitarRigFixture
{
    public const string Gui = "<user_state/>";

    public static byte[] State(string presetName = "Old Sound", string rack = "<gr-instrument-chunk>old rack</gr-instrument-chunk>")
    {
        using var inner = new MemoryStream();
        inner.Write("-in-\u0002\0\0\0#NI#CS#Document##NI#SoundShell#Sound#\0\0\0"u8);
        Chunk(inner, "dnss", [2, 0, 0, 0]);
        Chunk(inner, "ofni", Encoding.UTF8.GetBytes($"<?xml version=\"1.0\"?>\n<soundinfo version=\"400\"><properties><name>{presetName}</name></properties></soundinfo>"));
        Chunk(inner, "tsrp", Lmx(rack));
        Chunk(inner, "siug", Encoding.UTF8.GetBytes(Gui));
        Chunk(inner, "DNSS", [2, 0, 0, 0]);
        return GuitarRigState.VstState("<?xml version=\"1.0\" encoding=\"UTF-8\"?> <VST3PluginState><IComponent>"
            + GuitarRigState.Base64Encode(inner.ToArray()) + "</IComponent><IEditController>0.</IEditController></VST3PluginState>");
    }

    /// <summary>A .ngrr file: a binary head, the preset's info block, more binary, the rack block.</summary>
    public static byte[] Preset(string name, string rack)
    {
        using var file = new MemoryStream();
        file.Write("WÊ\0\0hsinDSIN"u8);
        file.Write(Lmx($"<?xml version=\"1.0\"?>\n<guitarrig7-database-info>\n  <soundinfo version=\"400\">\n    <properties>\n      <name>{name}</name>\n    </properties>\n  </soundinfo>\n</guitarrig7-database-info>"));
        file.Write("DSINhsin\u0001\0\0\0"u8);
        file.Write(Lmx(rack));
        file.Write("DSIN"u8);
        return file.ToArray();
    }

    public static byte[] Lmx(string xml)
    {
        byte[] text = Encoding.UTF8.GetBytes(xml);
        return [.. " LMX"u8, .. BitConverter.GetBytes(1), .. BitConverter.GetBytes(text.Length), .. text];
    }

    /// <summary>The raw content of each chunk of a state, by tag.</summary>
    public static Dictionary<string, byte[]> Chunks(byte[] state)
    {
        string xml = GuitarRigState.VstXml(state);
        int start = xml.IndexOf("<IComponent>", StringComparison.Ordinal) + "<IComponent>".Length;
        byte[] inner = GuitarRigState.Base64Decode(xml[start..xml.IndexOf("</IComponent>", StringComparison.Ordinal)]);
        var chunks = new Dictionary<string, byte[]>();
        for (int at = inner.AsSpan().IndexOf("atad"u8); at >= 0 && at < inner.Length;)
        {
            int compressed = BitConverter.ToInt32(inner, at + 16), raw = BitConverter.ToInt32(inner, at + 20);
            using var zlib = new ZLibStream(new MemoryStream(inner, at + 24, compressed), CompressionMode.Decompress);
            using var output = new MemoryStream();
            zlib.CopyTo(output);
            Assert.Equal(raw, (int)output.Length);
            chunks[Encoding.ASCII.GetString(inner, at + 8, 4)] = output.ToArray();
            at += 24 + compressed;
        }
        return chunks;
    }

    private static void Chunk(Stream output, string tag, byte[] raw)
    {
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
            zlib.Write(raw);
        output.Write("atad"u8);
        output.Write(BitConverter.GetBytes(2));
        output.Write(Encoding.ASCII.GetBytes(tag));
        output.Write("bilz"u8);
        output.Write(BitConverter.GetBytes((int)compressed.Length));
        output.Write(BitConverter.GetBytes(raw.Length));
        output.Write(compressed.ToArray());
    }
}

public sealed class GuitarRigStateTests
{
    [Fact]
    public void Base64_IsJucesLowBitsFirstEncoding()
    {
        // The start of a real Guitar Rig 7 state ("5484.sjlasH....vHNkzH...").
        byte[] head = "-in-\u0002\0\0\0#NI#"u8.ToArray();
        Assert.Equal("12.sjlasH....vHNkzH", GuitarRigState.Base64Encode(head));
        Assert.Equal(head, GuitarRigState.Base64Decode("12.sjlasH....vHNkzH"));

        var random = new byte[1001];
        new Random(7).NextBytes(random);
        Assert.Equal(random, GuitarRigState.Base64Decode(GuitarRigState.Base64Encode(random)));
    }

    [Fact]
    public void WithRackPreset_ReplacesTheRackAndTheNameOnly()
    {
        byte[] state = GuitarRigFixture.State();
        const string rack = "<?xml version=\"1.0\"?>\n<gr-instrument-chunk><gr-rack>Jump, Matched Cabinet</gr-rack></gr-instrument-chunk>";

        byte[] result = GuitarRigState.WithRackPreset(state, GuitarRigFixture.Preset("Clean Break", rack));

        Assert.Equal("Old Sound", GuitarRigState.PresetName(state));
        Assert.Equal("Clean Break", GuitarRigState.PresetName(result));
        var chunks = GuitarRigFixture.Chunks(result);
        Assert.Equal(GuitarRigFixture.Lmx(rack), chunks["tsrp"]);
        Assert.Equal(GuitarRigFixture.Gui, Encoding.UTF8.GetString(chunks["siug"]));
        Assert.Equal(["dnss", "ofni", "tsrp", "siug", "DNSS"], chunks.Keys);
        Assert.EndsWith("<IEditController>0.</IEditController></VST3PluginState>", GuitarRigState.VstXml(result));
        Assert.Equal(0, result[^1]); // JUCE's text ends with a zero
    }

    [Fact]
    public void WithRackPreset_RefusesWhatIsNotGuitarRig()
    {
        byte[] preset = GuitarRigFixture.Preset("Clean Break", "<gr-instrument-chunk/>");
        Assert.Throws<FormatException>(() => GuitarRigState.WithRackPreset([1, 2, 3], preset));
        Assert.Throws<FormatException>(() => GuitarRigState.WithRackPreset(GuitarRigFixture.State(), [0, 1, 2]));
        Assert.Null(GuitarRigState.PresetName([1, 2, 3]));
    }

    [Theory]
    [InlineData(30, "Distortion Guitar", GuitarSound.Distortion)]
    [InlineData(30, "Lead guitar", GuitarSound.Lead)]
    [InlineData(29, "Rhythm", GuitarSound.Crunch)]
    [InlineData(29, "Solo", GuitarSound.Lead)]
    [InlineData(27, "Clean Guitar", GuitarSound.Clean)]
    [InlineData(25, "Steel Guitar", GuitarSound.Clean)]
    [InlineData(25, "Heavy riff", GuitarSound.Distortion)]
    [InlineData(0, null, GuitarSound.Clean)]
    public void ForTrack_FollowsTheInstrumentOfTheScore(int program, string? name, GuitarSound expected) =>
        Assert.Equal(expected, GuitarSounds.ForTrack(program, name));

    [Fact]
    public void EverySound_HasItsPresetInTheInstalledGuitarRig()
    {
        if (!Directory.Exists(GuitarSounds.PresetFolder))
            return; // Guitar Rig 7 not installed on this machine
        foreach (var sound in GuitarSounds.All)
            Assert.True(File.Exists(GuitarSounds.PresetPath(sound)), GuitarSounds.PresetPath(sound));
    }
}

public sealed class GuitarSoundChoiceTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "gt-tests-" + Guid.NewGuid().ToString("N"));
    private readonly FakeHost host = new() { State = GuitarRigFixture.State() };

    public GuitarSoundChoiceTests()
    {
        Directory.CreateDirectory(dir);
        foreach (var sound in GuitarSounds.All)
            File.WriteAllBytes(GuitarSounds.PresetPath(sound, dir),
                               GuitarRigFixture.Preset(GuitarSounds.PresetName(sound), $"<gr-instrument-chunk>{sound}</gr-instrument-chunk>"));
    }

    public void Dispose()
    {
        // A scanner can still hold the new database for a moment: retry, then leave the temp folder.
        for (int attempt = 0; attempt < 10 && Directory.Exists(dir); attempt++)
        {
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch (IOException)
            {
                Thread.Sleep(100);
            }
        }
    }

    private EffectViewModel Effect() =>
        new(host, new SettingsStore(Path.Combine(dir, "settings.json")), new HistoryStore(Path.Combine(dir, "history.db")), dir);

    [Fact]
    public async Task ApplySound_PutsThePresetInGuitarRig()
    {
        var effect = Effect();
        Assert.False(await effect.ApplySoundAsync(GuitarSound.Crunch)); // not loaded
        await effect.LoadCommand.ExecuteAsync(null);

        Assert.True(await effect.ApplySoundAsync(GuitarSound.Crunch));

        Assert.Equal(GuitarSounds.PresetName(GuitarSound.Crunch), GuitarRigState.PresetName(host.AppliedState!));
    }

    [Fact]
    public async Task OpeningASong_AppliesTheSoundOfItsScore_AndTheListChangesIt()
    {
        var effect = Effect();
        await effect.LoadCommand.ExecuteAsync(null);
        var song = new SongViewModel { Effect = effect };

        Assert.True(song.Open(Assets.Tab("exemple.tex")), song.Error);
        await host.WaitForState(GuitarSounds.PresetName(GuitarSound.Clean));

        Assert.Equal("Clair", song.SelectedSound?.Label);
        Assert.Equal(GuitarSounds.All.Count, song.SoundChoices.Count); // no sound kept with this song

        // Chosen in the list: applied and kept with the song, so it comes back next time.
        song.SelectedSound = song.SoundChoices.First(c => c.Sound == GuitarSound.Distortion);
        await host.WaitForState(GuitarSounds.PresetName(GuitarSound.Distortion));
        for (int i = 0; i < 200 && !song.SoundText.Contains("gardé"); i++)
            await Task.Delay(10);
        Assert.Contains("Massive Wall Of Rock", song.SoundText);
        Assert.Contains("gardé pour ce morceau", song.SoundText);

        Assert.True(song.Open(Assets.Tab("exemple.tex")), song.Error);
        Assert.Equal("Saturé", song.SelectedSound?.Label);
        Assert.Equal(GuitarSounds.All.Count, song.SoundChoices.Count);

        // A sound tuned in Guitar Rig and kept: "Son mémorisé" joins the list.
        host.State = GuitarRigFixture.State("Mon réglage");
        await song.SaveSongSoundCommand.ExecuteAsync(null);
        Assert.Equal("Son mémorisé", song.SelectedSound?.Label);
        Assert.Equal(GuitarSounds.All.Count + 1, song.SoundChoices.Count);
        Assert.True(song.Open(Assets.Tab("exemple.tex")), song.Error);
        Assert.Equal("Son mémorisé", song.SelectedSound?.Label);

        // Trying a ready-made sound does not lose the tuned one: only "Mémoriser" replaces it.
        song.SelectedSound = song.SoundChoices.First(c => c.Sound == GuitarSound.Lead);
        await host.WaitForState(GuitarSounds.PresetName(GuitarSound.Lead));
        Assert.Contains("Son mémorisé", song.SoundText);
        Assert.Equal(GuitarSounds.All.Count + 1, song.SoundChoices.Count);
        Assert.True(song.Open(Assets.Tab("exemple.tex")), song.Error);
        Assert.Equal("Son mémorisé", song.SelectedSound?.Label);
        Assert.Equal("Mon réglage", GuitarRigState.PresetName(host.AppliedState!));
    }

    [Fact]
    public async Task ASongOpenedWhileGuitarRigLoads_GetsItsSoundOnceLoaded()
    {
        var effect = Effect();
        var song = new SongViewModel { Effect = effect };
        Assert.True(song.Open(Assets.Tab("exemple.tex")), song.Error);
        Assert.Equal("Clair", song.SelectedSound?.Label);
        Assert.Null(host.AppliedState); // shown only

        await effect.LoadCommand.ExecuteAsync(null); // start-up loading finishing

        await host.WaitForState(GuitarSounds.PresetName(GuitarSound.Clean));
        Assert.Equal(1, host.SetStates);
    }

    private sealed class FakeHost : IPluginHost
    {
        public byte[] State = [];
        public byte[]? AppliedState;

        public Task LoadAsync(string vst3Path) => Task.CompletedTask;
        public Task UnloadAsync() => Task.CompletedTask;
        public Task<byte[]> GetStateAsync() => Task.FromResult(State);

        public int SetStates;

        public Task SetStateAsync(byte[] state)
        {
            SetStates++;
            AppliedState = State = state;
            return Task.CompletedTask;
        }

        public Task ShowEditorAsync(bool show) => Task.CompletedTask;
        public void SetBypass(bool bypass) { }

        public async Task WaitForState(string presetName)
        {
            for (int i = 0; i < 200 && (AppliedState is null || GuitarRigState.PresetName(AppliedState) != presetName); i++)
                await Task.Delay(10);
            Assert.Equal(presetName, AppliedState is null ? null : GuitarRigState.PresetName(AppliedState));
        }
    }
}
