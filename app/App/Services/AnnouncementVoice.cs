namespace GuitarTeacher.App.Services;

/// <summary>Lot 27: says a short phrase into samples the engine plays in the headphones.</summary>
public interface IAnnouncementVoice
{
    /// <summary>The phrase spoken in <paramref name="language"/> (« fr », « en »…): mono samples and their rate; null without a voice for it.</summary>
    Task<(int Rate, float[] Data)?> SpeakAsync(string text, string language);
}

/// <summary>
/// Lot 27: Windows' own speech synthesis (WinRT <c>Windows.Media.SpeechSynthesis</c>, part of Windows
/// 10 and 11, reached through the app's Windows target: no package). The phrase is synthesized to a
/// WAV in memory, never played by Windows: with an ASIO interface, Windows' sound does not reach the
/// headphones, so the engine plays it.
/// </summary>
public sealed class WindowsAnnouncementVoice : IAnnouncementVoice
{
    private readonly Dictionary<string, (int Rate, float[] Data)?> cache = [];

    public async Task<(int Rate, float[] Data)?> SpeakAsync(string text, string language)
    {
        string key = language + "|" + text;
        lock (cache)
            if (cache.TryGetValue(key, out var known))
                return known;
        (int, float[])? result = null;
        try
        {
            var voice = Windows.Media.SpeechSynthesis.SpeechSynthesizer.AllVoices
                .FirstOrDefault(v => v.Language.StartsWith(language, StringComparison.OrdinalIgnoreCase));
            if (voice is not null)
            {
                using var synthesizer = new Windows.Media.SpeechSynthesis.SpeechSynthesizer { Voice = voice };
                using var stream = await synthesizer.SynthesizeTextToStreamAsync(text);
                var bytes = new byte[stream.Size];
                using (var reader = new Windows.Storage.Streams.DataReader(stream.GetInputStreamAt(0)))
                {
                    await reader.LoadAsync((uint)stream.Size);
                    reader.ReadBytes(bytes);
                }
                result = Wave.Read(bytes) is { } wave ? (wave.Rate, Wave.TrimSilence(wave.Data, wave.Rate)) : null;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            result = null; // no speech on this Windows: the chime says it
        }
        lock (cache)
            cache[key] = result;
        return result;
    }
}

/// <summary>Reads the PCM WAV a speech synthesizer gives (16-bit or 32-bit float, any channels) into mono samples.</summary>
public static class Wave
{
    /// <summary>Without the silence the synthesizer puts around the phrase (20 ms kept each side): the voice starts at once.</summary>
    public static float[] TrimSilence(float[] data, int rate, float threshold = 0.01f)
    {
        int first = Array.FindIndex(data, v => Math.Abs(v) > threshold);
        if (first < 0)
            return data;
        int last = Array.FindLastIndex(data, v => Math.Abs(v) > threshold);
        int margin = rate / 50;
        int from = Math.Max(0, first - margin), to = Math.Min(data.Length, last + 1 + margin);
        return data[from..to];
    }

    public static (int Rate, float[] Data)? Read(byte[] wav)
    {
        if (wav.Length < 44 || System.Text.Encoding.ASCII.GetString(wav, 0, 4) != "RIFF" || System.Text.Encoding.ASCII.GetString(wav, 8, 4) != "WAVE")
            return null;
        int channels = 0, rate = 0, bits = 0, format = 0;
        int at = 12;
        while (at + 8 <= wav.Length)
        {
            string id = System.Text.Encoding.ASCII.GetString(wav, at, 4);
            int size = BitConverter.ToInt32(wav, at + 4);
            int body = at + 8;
            if (id == "fmt " && body + 16 <= wav.Length)
            {
                format = BitConverter.ToInt16(wav, body);
                channels = BitConverter.ToInt16(wav, body + 2);
                rate = BitConverter.ToInt32(wav, body + 4);
                bits = BitConverter.ToInt16(wav, body + 14);
            }
            else if (id == "data" && channels > 0 && rate > 0)
            {
                int length = Math.Min(size, wav.Length - body);
                int bytesPerSample = bits / 8;
                if (bytesPerSample == 0)
                    return null;
                int frames = length / (bytesPerSample * channels);
                var data = new float[frames];
                for (int f = 0; f < frames; f++)
                {
                    float sum = 0;
                    for (int c = 0; c < channels; c++)
                    {
                        int o = body + (f * channels + c) * bytesPerSample;
                        sum += format == 3 && bits == 32 ? BitConverter.ToSingle(wav, o)
                             : bits == 16 ? BitConverter.ToInt16(wav, o) / 32768f
                             : 0f;
                    }
                    data[f] = sum / channels;
                }
                return (rate, data);
            }
            at = body + size + (size & 1);
        }
        return null;
    }
}

/// <summary>Lot 27: the announcement when no voice can say it: two soft rising tones, unlike the metronome's click.</summary>
public static class Chime
{
    public const int Rate = 48000;

    public static (int SampleRate, float[] Data) Make()
    {
        var data = new float[(int)(0.42 * Rate)];
        void Tone(double from, double seconds, double hz)
        {
            int start = (int)(from * Rate), length = (int)(seconds * Rate);
            for (int i = 0; i < length && start + i < data.Length; i++)
            {
                double t = (double)i / Rate;
                double envelope = Math.Min(1, t / 0.01) * Math.Exp(-t * 9);
                data[start + i] += (float)(0.5 * envelope * Math.Sin(2 * Math.PI * hz * t));
            }
        }
        Tone(0, 0.2, 880);    // A5
        Tone(0.14, 0.28, 1319); // E6: a rising fifth
        return (Rate, data);
    }
}
