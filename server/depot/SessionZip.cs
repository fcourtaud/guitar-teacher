using System.IO.Compression;
using System.Text.RegularExpressions;

namespace GuitarTeacher.Depot;

/// <summary>
/// Checks that a file is the zip of one contributor session (lot 17): only the files the app writes,
/// at the root of the archive, seance.json among them, and a reasonable uncompressed size.
/// </summary>
public static partial class SessionZip
{
    [GeneratedRegex(@"^(prise\.wav|attendus\.csv|evenements\.csv|rejeu\.txt|seance\.json|morceau\.[A-Za-z0-9]{1,5})$")]
    private static partial Regex AllowedName();

    /// <summary>Null when the zip is acceptable, else the reason in words.</summary>
    public static string? Check(string path, long maxUncompressedBytes)
    {
        try
        {
            using var archive = ZipFile.OpenRead(path);
            if (archive.Entries.Count is 0 or > 6)
                return "a session has 1 to 6 files";
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long total = 0;
            foreach (var entry in archive.Entries)
            {
                if (!AllowedName().IsMatch(entry.FullName))
                    return "unexpected file in the zip";
                if (!seen.Add(entry.FullName))
                    return "file twice in the zip";
                total += entry.Length;
                if (entry.Length < 0 || total > maxUncompressedBytes)
                    return "too large once unpacked";
            }
            return seen.Contains("seance.json") ? null : "seance.json missing";
        }
        catch (InvalidDataException)
        {
            return "not a zip";
        }
    }
}
