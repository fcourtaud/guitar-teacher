using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace GuitarTeacher.Depot;

/// <summary>
/// The contributor codes, as hashes: a line « &lt;sha256 hex&gt; &lt;name&gt; » per contributor. The file is
/// read again when it changes, so a code is added or withdrawn without restarting the service.
/// A code is 128 random bits: hashing it once is enough, and the file never holds a usable code.
/// </summary>
public sealed partial class CodeBook(string path)
{
    private readonly Lock gate = new();
    private Dictionary<string, string> names = [];
    private DateTime readAt = DateTime.MinValue;
    private long readLength = -1;

    [GeneratedRegex("^[0-9a-f]{64}$")]
    private static partial Regex HashPattern();

    /// <summary>A contributor's name becomes a folder name: lower-case letters, digits and dashes.</summary>
    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,39}$")]
    public static partial Regex NamePattern();

    public static string Hash(string code) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(code.Trim())));

    /// <summary>The contributor this code belongs to, or null.</summary>
    public string? Find(string? code)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length > 200)
            return null;
        var book = Current();
        return book.GetValueOrDefault(Hash(code));
    }

    private Dictionary<string, string> Current()
    {
        lock (gate)
        {
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists)
                    return names = [];
                if (info.LastWriteTimeUtc != readAt || info.Length != readLength)
                {
                    names = Parse(File.ReadAllLines(path));
                    readAt = info.LastWriteTimeUtc;
                    readLength = info.Length;
                }
            }
            catch (IOException)
            {
                // Being rewritten: keep the codes read last time.
            }
            return names;
        }
    }

    /// <summary>Malformed lines are ignored; comments start with #.</summary>
    public static Dictionary<string, string> Parse(IEnumerable<string> lines)
    {
        var book = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var raw in lines)
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
                continue;
            var parts = line.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 && HashPattern().IsMatch(parts[0].ToLowerInvariant()) && NamePattern().IsMatch(parts[1].Trim()))
                book[parts[0].ToLowerInvariant()] = parts[1].Trim();
        }
        return book;
    }
}
