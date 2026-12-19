using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace GuitarTeacher.Core.Audio;

/// <summary>
/// Puts a Guitar Rig rack preset (a factory <c>.ngrr</c> file) into the plugin's state, so the app
/// can switch sounds without the user opening Guitar Rig (lot 14).
/// <para>
/// The state the engine reads and writes is JUCE's VST3 state: <c>VC2!</c>, a 32-bit length, then
/// an XML whose <c>&lt;IComponent&gt;</c> holds the plugin's own state in JUCE's base64 (size, a
/// dot, 6 bits per character, low bits first). Guitar Rig's state is a header followed by chunks:
/// <c>atad</c>, a version, a 4-byte tag, <c>bilz</c>, the compressed and raw sizes, then the
/// zlib data. The <c>tsrp</c> chunk is the rack (an <c> LMX</c> block: version, length, XML), the
/// same block a <c>.ngrr</c> file stores uncompressed; <c>ofni</c> is the preset's name and tags.
/// </para>
/// The format is not documented: it was read from the installed Guitar Rig 7 (docs/lots/LOT-14.md).
/// Everything else in the state (window, browser) is kept as it is.
/// </summary>
public static class GuitarRigState
{
    private const string Base64Alphabet = ".ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+";
    private static readonly Regex ComponentXml = new("<IComponent>(.*?)</IComponent>", RegexOptions.Singleline);

    /// <summary>The state with the rack and the name of <paramref name="ngrr"/>, the rest unchanged.</summary>
    /// <exception cref="FormatException">The state or the preset file is not in the expected format.</exception>
    public static byte[] WithRackPreset(byte[] state, byte[] ngrr)
    {
        var blocks = LmxBlocks(ngrr);
        if (blocks.Count < 2)
            throw new FormatException("Préréglage Guitar Rig illisible (blocs XML absents).");
        byte[] info = blocks[0], rack = blocks[1];

        string xml = VstXml(state);
        var component = ComponentXml.Match(xml);
        if (!component.Success)
            throw new FormatException("État Guitar Rig illisible (pas de composant).");
        var (header, chunks) = ParseChunks(Base64Decode(component.Groups[1].Value));

        Replace(chunks, "tsrp", rack);
        var soundInfo = Regex.Match(Encoding.UTF8.GetString(info, 12, info.Length - 12), "<soundinfo.*?</soundinfo>", RegexOptions.Singleline);
        if (soundInfo.Success)
            Replace(chunks, "ofni", Encoding.UTF8.GetBytes(
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"no\" ?>\n" + soundInfo.Value + "\n"));

        string encoded = Base64Encode(BuildChunks(header, chunks));
        return VstState(xml[..component.Groups[1].Index] + encoded + xml[(component.Groups[1].Index + component.Groups[1].Length)..]);
    }

    /// <summary>The preset name stored in the state (its <c>ofni</c> chunk), or null.</summary>
    public static string? PresetName(byte[] state)
    {
        try
        {
            var component = ComponentXml.Match(VstXml(state));
            if (!component.Success)
                return null;
            var (_, chunks) = ParseChunks(Base64Decode(component.Groups[1].Value));
            var info = chunks.FirstOrDefault(c => c.Tag == "ofni");
            if (info is null)
                return null;
            var name = Regex.Match(Encoding.UTF8.GetString(Inflate(info.Data)), "<name>(.*?)</name>");
            return name.Success ? name.Groups[1].Value.Trim('[', ']') : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    // --- JUCE's VST3 state ------------------------------------------------------------------------

    /// <summary>The XML of a JUCE VST3 state.</summary>
    public static string VstXml(byte[] state)
    {
        if (state.Length < 8 || Encoding.ASCII.GetString(state, 0, 4) != "VC2!")
            throw new FormatException("État VST3 inattendu (en-tête VC2! absent).");
        int length = BitConverter.ToInt32(state, 4);
        if (length < 0 || 8 + length > state.Length)
            throw new FormatException("État VST3 tronqué.");
        return Encoding.UTF8.GetString(state, 8, length);
    }

    /// <summary>A JUCE VST3 state from its XML.</summary>
    public static byte[] VstState(string xml)
    {
        byte[] text = Encoding.UTF8.GetBytes(xml);
        var state = new byte[8 + text.Length + 1]; // JUCE ends the text with a zero
        Encoding.ASCII.GetBytes("VC2!").CopyTo(state, 0);
        BitConverter.GetBytes(text.Length).CopyTo(state, 4);
        text.CopyTo(state, 8);
        return state;
    }

    /// <summary>JUCE's <c>MemoryBlock::fromBase64Encoding</c>.</summary>
    public static byte[] Base64Decode(string text)
    {
        int dot = text.IndexOf('.');
        if (dot <= 0 || !int.TryParse(text.AsSpan(0, dot), out int size) || size < 0)
            throw new FormatException("Base64 JUCE invalide.");
        var data = new byte[size];
        long bit = 0, bits = (long)size * 8;
        for (int i = dot + 1; i < text.Length && bit < bits; i++)
        {
            int value = Base64Alphabet.IndexOf(text[i]);
            if (value < 0)
                throw new FormatException("Base64 JUCE invalide.");
            for (int b = 0; b < 6 && bit < bits; b++, bit++)
                if ((value >> b & 1) != 0)
                    data[bit / 8] |= (byte)(1 << (int)(bit % 8));
        }
        return data;
    }

    /// <summary>JUCE's <c>MemoryBlock::toBase64Encoding</c>.</summary>
    public static string Base64Encode(byte[] data)
    {
        long bits = (long)data.Length * 8;
        var text = new StringBuilder(data.Length.ToString()).Append('.');
        for (long bit = 0; bit < bits; bit += 6)
        {
            int value = 0;
            for (int b = 0; b < 6 && bit + b < bits; b++)
                if ((data[(bit + b) / 8] >> (int)((bit + b) % 8) & 1) != 0)
                    value |= 1 << b;
            text.Append(Base64Alphabet[value]);
        }
        return text.ToString();
    }

    // --- Guitar Rig's chunks ----------------------------------------------------------------------

    internal sealed class Chunk(string tag, byte[] version, byte[] data, int rawLength)
    {
        public string Tag { get; } = tag;
        public byte[] Version { get; } = version;
        public byte[] Data { get; set; } = data;
        public int RawLength { get; set; } = rawLength;
    }

    internal static (byte[] Header, List<Chunk> Chunks) ParseChunks(byte[] state)
    {
        int at = IndexOf(state, "atad"u8, 0);
        if (at < 0)
            throw new FormatException("État Guitar Rig sans bloc de données.");
        var header = state[..at];
        var chunks = new List<Chunk>();
        while (at < state.Length)
        {
            if (at + 24 > state.Length || !state.AsSpan(at, 4).SequenceEqual("atad"u8) || !state.AsSpan(at + 12, 4).SequenceEqual("bilz"u8))
                throw new FormatException($"Bloc Guitar Rig inattendu à l'octet {at}.");
            int compressed = BitConverter.ToInt32(state, at + 16), raw = BitConverter.ToInt32(state, at + 20);
            if (compressed < 0 || at + 24 + compressed > state.Length)
                throw new FormatException("Bloc Guitar Rig tronqué.");
            chunks.Add(new Chunk(Encoding.ASCII.GetString(state, at + 8, 4), state[(at + 4)..(at + 8)],
                                 state[(at + 24)..(at + 24 + compressed)], raw));
            at += 24 + compressed;
        }
        return (header, chunks);
    }

    internal static byte[] BuildChunks(byte[] header, IEnumerable<Chunk> chunks)
    {
        using var output = new MemoryStream();
        output.Write(header);
        foreach (var chunk in chunks)
        {
            output.Write("atad"u8);
            output.Write(chunk.Version);
            output.Write(Encoding.ASCII.GetBytes(chunk.Tag));
            output.Write("bilz"u8);
            output.Write(BitConverter.GetBytes(chunk.Data.Length));
            output.Write(BitConverter.GetBytes(chunk.RawLength));
            output.Write(chunk.Data);
        }
        return output.ToArray();
    }

    private static void Replace(List<Chunk> chunks, string tag, byte[] raw)
    {
        var chunk = chunks.FirstOrDefault(c => c.Tag == tag)
            ?? throw new FormatException($"État Guitar Rig sans bloc « {tag} ».");
        chunk.Data = Deflate(raw);
        chunk.RawLength = raw.Length;
    }

    internal static byte[] Deflate(byte[] raw)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.SmallestSize, leaveOpen: true))
            zlib.Write(raw);
        return output.ToArray();
    }

    internal static byte[] Inflate(byte[] data)
    {
        try
        {
            using var zlib = new ZLibStream(new MemoryStream(data), CompressionMode.Decompress);
            using var output = new MemoryStream();
            zlib.CopyTo(output);
            return output.ToArray();
        }
        catch (InvalidDataException ex)
        {
            throw new FormatException("Bloc Guitar Rig illisible.", ex);
        }
    }

    // --- .ngrr preset files -----------------------------------------------------------------------

    /// <summary>The <c> LMX</c> blocks of a preset file, whole (12-byte head, then the XML).</summary>
    internal static List<byte[]> LmxBlocks(byte[] file)
    {
        var blocks = new List<byte[]>();
        for (int at = IndexOf(file, " LMX"u8, 0); at >= 0; at = IndexOf(file, " LMX"u8, at + 4))
        {
            if (at + 12 > file.Length)
                break;
            int length = BitConverter.ToInt32(file, at + 8);
            if (length < 0 || at + 12 + length > file.Length)
                continue;
            blocks.Add(file[at..(at + 12 + length)]);
            at += 12 + length - 4;
        }
        return blocks;
    }

    private static int IndexOf(byte[] data, ReadOnlySpan<byte> pattern, int from)
    {
        int found = data.AsSpan(from).IndexOf(pattern);
        return found < 0 ? -1 : from + found;
    }
}
