using System.Globalization;
using GuitarTeacher.Core.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.Core.Audio;

/// <summary>A recorded guitar note, raw (before the effect): mono, from its attack.</summary>
public sealed record GuitarSample(int Midi, int SampleRate, float[] Data);

/// <summary>
/// The sounds the app plays the score with ("Entendre la partition"): the notes of the FreePats
/// "Electric Guitar FSBS (direct)" bank (CC0, a Fender recorded straight from its output, no amp:
/// Guitar Rig is the amp), kept as WAV files named by their MIDI note. The engine reads each one
/// faster or slower for the notes up to 7 semitones away; the others keep the synthesized string.
/// </summary>
public static class GuitarSamples
{
    public static string DefaultFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GuitarTeacher", "sons-freepats");

    /// <summary>Where the downloaded bank is unpacked (see docs/lots/LOT-08.md).</summary>
    public static string BankFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GuitarTeacher", "banque-freepats", "extrait");

    /// <summary>A guide note lasts up to a whole note at slow tempo; the bank's notes ring up to 30 s.</summary>
    public const double MaxSeconds = 3.0;

    /// <summary>
    /// One note per pitch of an SFZ bank: for each <c>pitch_keycenter</c>, the first sample of the
    /// loudest velocity layer, from its attack, cut to <see cref="MaxSeconds"/>.
    /// </summary>
    public static IReadOnlyList<GuitarSample> ImportSfz(string sfzPath)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(sfzPath))!;
        var chosen = new Dictionary<int, (int LoVel, string Sample)>();
        var group = new Dictionary<string, string>();
        Dictionary<string, string>? region = null;

        void Close()
        {
            if (region is null)
                return;
            string Get(string key) => region.TryGetValue(key, out var v) ? v : group.TryGetValue(key, out var g) ? g : "";
            if (int.TryParse(Get("pitch_keycenter"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int midi)
                && Get("sample") is { Length: > 0 } sample)
            {
                int loVel = int.TryParse(Get("lovel"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;
                if (!chosen.TryGetValue(midi, out var kept) || loVel > kept.LoVel)
                    chosen[midi] = (loVel, sample);
            }
            region = null;
        }

        foreach (var raw in File.ReadLines(sfzPath))
        {
            var line = raw.Split("//")[0];
            foreach (var token in line.Split((char[])[' ', '\t'], StringSplitOptions.RemoveEmptyEntries))
            {
                if (token is "<group>" or "<global>")
                {
                    Close();
                    group = [];
                }
                else if (token == "<region>")
                {
                    Close();
                    region = [];
                }
                else if (token.IndexOf('=') is > 0 and var at)
                    (region ?? group)[token[..at]] = token[(at + 1)..];
            }
        }
        Close();

        var samples = new List<GuitarSample>();
        foreach (var (midi, (_, sample)) in chosen.OrderBy(c => c.Key))
        {
            var (audio, rate) = Wav.ReadMono(Path.Combine(folder, sample.Replace('\\', Path.DirectorySeparatorChar)));
            var data = FromAttack(audio, rate);
            if (data.Length > 0)
                samples.Add(new GuitarSample(midi, rate, data));
        }
        return samples;
    }

    /// <summary>Fills <paramref name="folder"/> from the first SFZ bank found under <paramref name="bankFolder"/>,
    /// when it holds no note yet. False when there is nothing to import.</summary>
    public static bool ImportIfMissing(string bankFolder, string folder)
    {
        if (Directory.Exists(folder) && Directory.EnumerateFiles(folder, "*.wav").Any())
            return false;
        var sfz = Directory.Exists(bankFolder)
            ? Directory.EnumerateFiles(bankFolder, "*.sfz", SearchOption.AllDirectories).FirstOrDefault()
            : null;
        if (sfz is null)
            return false;
        Save(folder, ImportSfz(sfz));
        return true;
    }

    // From 5 ms before the attack (the first sample over 1/20 of the peak), MaxSeconds long, faded.
    private static float[] FromAttack(float[] audio, int sampleRate)
    {
        float peak = audio.Length == 0 ? 0 : audio.Max(Math.Abs);
        if (peak <= 0)
            return [];
        int attack = Array.FindIndex(audio, s => Math.Abs(s) >= peak / 20);
        int start = Math.Max(0, attack - (int)(0.005 * sampleRate));
        int count = Math.Min(audio.Length - start, (int)(MaxSeconds * sampleRate));
        var data = new float[count];
        Array.Copy(audio, start, data, 0, count);
        Fade(data, sampleRate);
        return data;
    }

    private static void Fade(float[] data, int sampleRate)
    {
        int fadeIn = Math.Min(data.Length / 4, (int)(0.003 * sampleRate));
        int fadeOut = Math.Min(data.Length / 4, (int)(0.08 * sampleRate));
        for (int i = 0; i < fadeIn; i++)
            data[i] *= (float)i / fadeIn;
        for (int i = 0; i < fadeOut; i++)
            data[data.Length - 1 - i] *= (float)i / fadeOut;
    }

    /// <summary>Keeps the notes in <paramref name="folder"/> (one WAV per pitch; a pitch recorded again is replaced).</summary>
    public static void Save(string folder, IEnumerable<GuitarSample> samples)
    {
        Directory.CreateDirectory(folder);
        foreach (var s in samples)
            Wav.WriteMono16(Path.Combine(folder, s.Midi.ToString(CultureInfo.InvariantCulture) + ".wav"), s.Data, s.SampleRate);
    }

    /// <summary>The notes kept in <paramref name="folder"/>; unreadable files are skipped.</summary>
    public static IReadOnlyList<GuitarSample> Load(string folder)
    {
        if (!Directory.Exists(folder))
            return [];
        var samples = new List<GuitarSample>();
        foreach (var file in Directory.EnumerateFiles(folder, "*.wav"))
        {
            if (!int.TryParse(Path.GetFileNameWithoutExtension(file), NumberStyles.Integer, CultureInfo.InvariantCulture, out int midi)
                || midi is < 20 or > 108)
                continue;
            try
            {
                var (data, rate) = Wav.ReadMono(file);
                if (data.Length > 0)
                    samples.Add(new GuitarSample(midi, rate, data));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                // A damaged file: that note keeps the synthesized string.
            }
        }
        return samples.OrderBy(s => s.Midi).ToList();
    }

    /// <summary>« 18 notes de guitare FreePats (C2 à C#6) », or that the synthesized string plays.</summary>
    public static string Describe(IReadOnlyList<GuitarSample> samples) => samples.Count switch
    {
        0 => CoreText.GuitarSamples_PartitionJoueeCordeSynthetiqueBanque,
        _ => Lang.F(CoreText.GuitarSamples_PartitionJoueeAvec, samples.Count, Music.NoteNames.Name(samples.Min(s => s.Midi)),
                    Music.NoteNames.Name(samples.Max(s => s.Midi))),
    };
}

/// <summary>Minimal WAV reading (PCM 16/24/32 bits, float 32, any channel count, mixed to mono) and writing (mono 16 bits).</summary>
public static class Wav
{
    public static (float[] Samples, int SampleRate) ReadMono(string path)
    {
        using var reader = new BinaryReader(File.OpenRead(path));
        if (new string(reader.ReadChars(4)) != "RIFF")
            throw new InvalidDataException(CoreText.GuitarSamples_PasFichierWav);
        reader.ReadInt32();
        if (new string(reader.ReadChars(4)) != "WAVE")
            throw new InvalidDataException(CoreText.GuitarSamples_PasFichierWav);
        int channels = 0, rate = 0, bits = 0, format = 0;
        while (reader.BaseStream.Position + 8 <= reader.BaseStream.Length)
        {
            string id = new(reader.ReadChars(4));
            int size = reader.ReadInt32();
            long next = reader.BaseStream.Position + size + (size & 1);
            if (id == "fmt ")
            {
                format = reader.ReadInt16();
                channels = reader.ReadInt16();
                rate = reader.ReadInt32();
                reader.ReadInt32();
                reader.ReadInt16();
                bits = reader.ReadInt16();
                if (format == unchecked((short)0xFFFE) && size >= 26)
                {
                    reader.ReadInt16();
                    reader.ReadInt16();
                    reader.ReadInt32();
                    format = reader.ReadInt16(); // sub-format GUID starts with the format code
                }
            }
            else if (id == "data")
            {
                if (channels <= 0 || rate <= 0)
                    throw new InvalidDataException(CoreText.GuitarSamples_WavSansFormat);
                int bytesPerSample = bits / 8;
                long frames = Math.Min(size, reader.BaseStream.Length - reader.BaseStream.Position) / (bytesPerSample * channels);
                var samples = new float[frames];
                for (long f = 0; f < frames; f++)
                {
                    double sum = 0;
                    for (int c = 0; c < channels; c++)
                        sum += ReadSample(reader, format, bits);
                    samples[f] = (float)(sum / channels);
                }
                return (samples, rate);
            }
            reader.BaseStream.Position = Math.Min(next, reader.BaseStream.Length);
        }
        throw new InvalidDataException(CoreText.GuitarSamples_WavSansDonnees);
    }

    private static double ReadSample(BinaryReader reader, int format, int bits) => (format, bits) switch
    {
        (3, 32) => reader.ReadSingle(),
        (1, 16) => reader.ReadInt16() / 32768.0,
        (1, 24) => ((reader.ReadByte() | (reader.ReadByte() << 8) | (reader.ReadByte() << 16)) << 8 >> 8) / 8388608.0,
        (1, 32) => reader.ReadInt32() / 2147483648.0,
        _ => throw new InvalidDataException(Lang.F(CoreText.GuitarSamples_FormatWavNonLuBits, format, bits)),
    };

    public static void WriteMono16(string path, float[] samples, int rate)
    {
        // Peak brought to 0.9: the engine normalises anyway, this keeps the 16 bits used.
        float peak = samples.Length == 0 ? 0 : samples.Max(Math.Abs);
        float scale = peak > 0 ? 0.9f / peak : 1f;
        var temp = path + ".tmp";
        using (var writer = new BinaryWriter(File.Create(temp)))
        {
            int bytes = samples.Length * 2;
            writer.Write("RIFF".ToCharArray());
            writer.Write(36 + bytes);
            writer.Write("WAVE".ToCharArray());
            writer.Write("fmt ".ToCharArray());
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(rate);
            writer.Write(rate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write("data".ToCharArray());
            writer.Write(bytes);
            foreach (float s in samples)
                writer.Write((short)Math.Clamp(Math.Round(s * scale * 32767.0), -32768, 32767));
        }
        File.Move(temp, path, overwrite: true);
    }
}
