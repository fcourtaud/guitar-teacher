using GuitarTeacher.Core.Audio;

namespace GuitarTeacher.Tests;

/// <summary>The score played with the notes of a sampled guitar bank (FreePats, SFZ).</summary>
public class GuitarSamplesTests
{
    private const int Rate = 48000;

    [Fact]
    public void ImportSfz_TakesTheLoudLayer_OnePerPitch_FromTheAttack()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"gt-sfz-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "samples"));
            // 0.5 s of silence, then 5 s of a note: the import starts at the attack and keeps 3 s.
            float[] Note(double hz) => Enumerable.Range(0, (int)(5.5 * Rate))
                .Select(i => i < Rate / 2 ? 0f : (float)(0.4 * Math.Sin(2 * Math.PI * hz * (i - Rate / 2) / Rate))).ToArray();
            Wav.WriteMono16(Path.Combine(folder, "samples", "E2_soft.wav"), Note(82.4), Rate);
            Wav.WriteMono16(Path.Combine(folder, "samples", "E2_01.wav"), Note(82.4), Rate);
            Wav.WriteMono16(Path.Combine(folder, "samples", "E2_02.wav"), Note(82.4), Rate);
            Wav.WriteMono16(Path.Combine(folder, "samples", "A2.wav"), Note(110), Rate);
            var sfz = Path.Combine(folder, "bank.sfz");
            File.WriteAllText(sfz, """
                <global>
                 ampeg_release=0.2
                <group>
                 lokey=39 hikey=41 hivel=92
                 pitch_keycenter=40
                <region> sample=samples/E2_soft.wav
                <group>
                 // loud layer
                 lokey=39 hikey=41 lovel=93
                 pitch_keycenter=40
                <region>
                 lorand=0 hirand=0.5
                 sample=samples/E2_01.wav
                <region>
                 lorand=0.5 hirand=1
                 sample=samples/E2_02.wav
                <group>
                 lokey=42 hikey=46 pitch_keycenter=45
                <region> sample=samples/A2.wav
                """);

            var samples = GuitarSamples.ImportSfz(sfz);

            Assert.Equal([40, 45], samples.Select(s => s.Midi));
            Assert.Equal(GuitarSamples.MaxSeconds, samples[0].Data.Length / (double)Rate, precision: 2);
            Assert.InRange(samples[0].Data.Take((int)(0.004 * Rate)).Max(Math.Abs), 0f, 0.05f); // 5 ms before the attack

            var notes = Path.Combine(folder, "notes");
            Assert.True(GuitarSamples.ImportIfMissing(folder, notes));
            Assert.False(GuitarSamples.ImportIfMissing(folder, notes)); // already there
            Assert.Equal(2, GuitarSamples.Load(notes).Count);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Saved_Notes_LoadBack_ByPitch()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"gt-sons-{Guid.NewGuid():N}");
        try
        {
            var data = Enumerable.Range(0, Rate).Select(i => (float)(0.3 * Math.Sin(i * 0.01))).ToArray();
            GuitarSamples.Save(folder, [new GuitarSample(45, Rate, data), new GuitarSample(64, Rate, data)]);
            File.WriteAllText(Path.Combine(folder, "notes.txt"), "pas un son");

            var loaded = GuitarSamples.Load(folder);
            Assert.Equal([45, 64], loaded.Select(s => s.Midi));
            Assert.Equal(Rate, loaded[0].Data.Length);
            Assert.Equal(0.9, loaded[0].Data.Max(), precision: 2); // peak brought to 0.9
            Assert.Contains("2 notes de guitare FreePats (A2 à E4)", GuitarSamples.Describe(loaded));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Without_Notes_TheSynthesizedStringPlays() =>
        Assert.Contains("corde synthétique", GuitarSamples.Describe([]));
}
