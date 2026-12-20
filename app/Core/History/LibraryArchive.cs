using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using GuitarTeacher.Core.Editing;
using GuitarTeacher.Core.Music;
using GuitarTeacher.Core.Songs;

namespace GuitarTeacher.Core.History;

/// <summary>A song as the library zip describes it (manifest, format 1; tags from format 2).</summary>
public sealed record ArchiveSong
{
    /// <summary>Path inside the zip, « morceaux/name.ext ».</summary>
    [JsonPropertyName("file")] public required string File { get; init; }
    [JsonPropertyName("title")] public string Title { get; init; } = "";
    [JsonPropertyName("artist")] public string Artist { get; init; } = "";
    [JsonPropertyName("tuning")] public string? Tuning { get; init; }
    [JsonPropertyName("tempo")] public double? Tempo { get; init; }
    [JsonPropertyName("capo")] public int? Capo { get; init; }

    /// <summary>Lot 25 (format 2): its tags.</summary>
    [JsonPropertyName("tags")] public IReadOnlyList<string>? Tags { get; init; }
}

/// <summary>Lot 25 (format 2): a collection of the zip, its songs by file, with their place.</summary>
public sealed record ArchiveCollection
{
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("songs")] public IReadOnlyList<ArchivePlace> Songs { get; init; } = [];
}

/// <summary>A song's place in a collection (from 1), by its path in the zip.</summary>
public sealed record ArchivePlace
{
    [JsonPropertyName("file")] public string File { get; init; } = "";
    [JsonPropertyName("position")] public int Position { get; init; }
}

/// <summary>The manifest of a library zip: nothing personal, only what describes the songs.</summary>
public sealed record ArchiveManifest
{
    [JsonPropertyName("format")] public int Format { get; init; } = LibraryArchive.FormatVersion;
    [JsonPropertyName("app")] public string App { get; init; } = "Guitar Teacher";
    [JsonPropertyName("version")] public string Version { get; init; } = "";
    [JsonPropertyName("songs")] public IReadOnlyList<ArchiveSong> Songs { get; init; } = [];

    /// <summary>Lot 25 (format 2): the collections the exported songs belong to.</summary>
    [JsonPropertyName("collections")] public IReadOnlyList<ArchiveCollection>? Collections { get; init; }
}

/// <summary>A song to export: the file it plays from, and how the library names it.</summary>
public sealed record ExportItem(string? FilePath, string Title, string Artist)
{
    /// <summary>Lot 25: its tags.</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>Lot 25: the collections it is in, with its place (from 1).</summary>
    public IReadOnlyList<(string Collection, int Position)> Places { get; init; } = [];
}

/// <summary>Lot 25: a song's place in a collection, as a zip gives it.</summary>
public sealed record EntryPlace(string Collection, int Position);

/// <summary>What an export wrote, and the songs left out because their file is gone.</summary>
public sealed record ExportResult(int Exported, IReadOnlyList<string> Missing);

/// <summary>Why a zip cannot be read at all.</summary>
public enum ArchiveProblem { NotAZip, TooManyFiles, TooLarge, UnsafePath, NoSongs }

public sealed class LibraryArchiveException(ArchiveProblem problem, string detail = "", Exception? inner = null)
    : Exception($"{problem}: {detail}", inner)
{
    public ArchiveProblem Problem { get; } = problem;

    /// <summary>The entry or the figure concerned, to show with the problem.</summary>
    public string Detail { get; } = detail;
}

/// <summary>A tablature found in a zip, read and checked, ready to be imported or not.</summary>
public sealed record ArchiveEntry
{
    /// <summary>Its full name in the zip.</summary>
    public required string EntryName { get; init; }

    /// <summary>Its file name, made safe for the disk.</summary>
    public required string FileName { get; init; }

    public required string Title { get; init; }
    public string Artist { get; init; } = "";
    public string Tuning { get; init; } = "";

    /// <summary>« GP5 », « TEX »…</summary>
    public required string Format { get; init; }

    /// <summary>SHA-256 of its content, lower-case hex.</summary>
    public required string Hash { get; init; }

    /// <summary>Why the song loader refused it; null when it reads.</summary>
    public string? Error { get; init; }

    public bool IsReadable => Error is null;

    /// <summary>Lot 25: its tags, from the manifest (format 2).</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>Lot 25: its places in the zip's collections (format 2).</summary>
    public IReadOnlyList<EntryPlace> Places { get; init; } = [];
}

/// <summary>The songs a zip holds, read once (content kept in memory, within the limits).</summary>
public sealed class ArchiveContent
{
    private readonly Dictionary<string, byte[]> contents;

    internal ArchiveContent(IReadOnlyList<ArchiveEntry> entries, Dictionary<string, byte[]> contents, int ignored, bool hasManifest)
    {
        Entries = entries;
        this.contents = contents;
        Ignored = ignored;
        HasManifest = hasManifest;
    }

    public IReadOnlyList<ArchiveEntry> Entries { get; }

    /// <summary>Files of the zip that are not tablatures (left aside).</summary>
    public int Ignored { get; }

    public bool HasManifest { get; }

    public byte[] ContentOf(ArchiveEntry entry) => contents[entry.EntryName];
}

/// <summary>
/// Lot 23: the library zip that players exchange. It holds « morceaux/ » (the tablature files as they
/// are) and « guitar-teacher-bibliotheque.json ». Reading it is defensive: no absolute path nor « .. »,
/// tablature extensions only, at most 200 files and 100 MB once unpacked.
/// </summary>
public static class LibraryArchive
{
    /// <summary>Lot 25: 2 adds tags and collections; a zip of format 1 still reads.</summary>
    public const int FormatVersion = 2;
    public const string ManifestName = "guitar-teacher-bibliotheque.json";
    public const string SongsFolder = "morceaux/";
    public const int MaxEntries = 200;
    public const long MaxUnpackedBytes = 100L * 1024 * 1024;

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    /// <summary>Writes the zip; songs whose file is missing are left out and named in the result.</summary>
    public static ExportResult Export(string zipPath, IEnumerable<ExportItem> songs, string appVersion)
    {
        var manifest = new List<ArchiveSong>();
        var collections = new Dictionary<string, (string Name, List<ArchivePlace> Places)>(StringComparer.Ordinal);
        var missing = new List<string>();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string temp = zipPath + ".part";
        using (var stream = File.Create(temp))
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
        {
            foreach (var song in songs)
            {
                if (song.FilePath is null || !File.Exists(song.FilePath))
                {
                    missing.Add(song.Title);
                    continue;
                }
                string name = UniqueName(SafeFileName(song.Title, song.Artist, Path.GetExtension(song.FilePath)), used);
                zip.CreateEntryFromFile(song.FilePath, SongsFolder + name, CompressionLevel.Optimal);
                manifest.Add(Describe(song, SongsFolder + name) with { Tags = song.Tags.Count > 0 ? song.Tags : null });
                foreach (var (collection, position) in song.Places)
                {
                    string key = ShelfNames.Key(collection);
                    if (key.Length == 0)
                        continue;
                    if (!collections.TryGetValue(key, out var c))
                        collections[key] = c = (ShelfNames.Clean(collection), []);
                    c.Places.Add(new ArchivePlace { File = SongsFolder + name, Position = position });
                }
            }
            var entry = zip.CreateEntry(ManifestName, CompressionLevel.Optimal);
            using var writer = entry.Open();
            var described = collections.Values
                .Select(c => new ArchiveCollection { Name = c.Name, Songs = c.Places.OrderBy(p => p.Position).ToList() })
                .OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            JsonSerializer.Serialize(writer, new ArchiveManifest
            {
                Version = appVersion, Songs = manifest, Collections = described.Count > 0 ? described : null,
            }, Json);
        }
        File.Move(temp, zipPath, overwrite: true);
        return new ExportResult(manifest.Count, missing);
    }

    // Title and artist from the library; tuning, tempo and capo from the file when it reads.
    private static ArchiveSong Describe(ExportItem song, string entryName)
    {
        try
        {
            var loaded = SongLoader.Load(song.FilePath!);
            return new ArchiveSong
            {
                File = entryName, Title = song.Title, Artist = song.Artist, Tuning = TuningOf(loaded),
                Tempo = loaded.InitialTempo, Capo = loaded.Capo > 0 ? loaded.Capo : null,
            };
        }
        catch (Exception ex) when (ex is SongLoadException or IOException or UnauthorizedAccessException)
        {
            return new ArchiveSong { File = entryName, Title = song.Title, Artist = song.Artist };
        }
    }

    private static string? TuningOf(Song song)
    {
        var staff = song.Score.Tracks[song.TrackIndex].Staves[0];
        if (staff.Tuning.Count == 0)
            return null;
        var midi = staff.Tuning.Select(m => (int)m).ToList();
        return Tunings.NameOf(midi) ?? string.Join(' ', midi.AsEnumerable().Reverse().Select(NoteNames.Name));
    }

    /// <summary>« Artiste - Titre.gp5 », without the characters a file name cannot hold.</summary>
    public static string SafeFileName(string title, string artist, string extension)
    {
        string stem = artist.Trim().Length > 0 ? $"{artist.Trim()} - {title.Trim()}" : title.Trim();
        var invalid = Path.GetInvalidFileNameChars();
        stem = new string(stem.Select(c => invalid.Contains(c) || char.IsControl(c) ? '_' : c).ToArray()).Trim(' ', '.');
        if (stem.Length == 0)
            stem = "morceau";
        if (stem.Length > 80)
            stem = stem[..80].TrimEnd(' ', '.');
        return stem + extension.ToLowerInvariant();
    }

    private static string UniqueName(string name, HashSet<string> used)
    {
        string stem = Path.GetFileNameWithoutExtension(name), ext = Path.GetExtension(name);
        string candidate = name;
        for (int n = 2; !used.Add(candidate); n++)
            candidate = $"{stem} ({n}){ext}";
        return candidate;
    }

    /// <summary>
    /// Reads a zip: refuses it whole when it breaks a limit or hides a dangerous path; otherwise lists
    /// its tablatures, each checked by the song loader (from a temporary copy in <paramref name="scratch"/>).
    /// </summary>
    public static ArchiveContent Read(string zipPath, string scratch)
    {
        ZipArchive zip;
        try
        {
            zip = ZipFile.OpenRead(zipPath);
        }
        catch (InvalidDataException ex)
        {
            throw new LibraryArchiveException(ArchiveProblem.NotAZip, Path.GetFileName(zipPath), ex);
        }
        using (zip)
        {
            var files = zip.Entries.Where(e => !e.FullName.EndsWith('/')).ToList();
            if (files.Count > MaxEntries)
                throw new LibraryArchiveException(ArchiveProblem.TooManyFiles, files.Count.ToString());
            foreach (var e in files)
                if (!IsSafe(e.FullName))
                    throw new LibraryArchiveException(ArchiveProblem.UnsafePath, e.FullName);
            if (files.Sum(e => e.Length) > MaxUnpackedBytes)
                throw new LibraryArchiveException(ArchiveProblem.TooLarge, (MaxUnpackedBytes / 1024 / 1024).ToString());

            ArchiveManifest? manifest = null;
            if (zip.GetEntry(ManifestName) is { } manifestEntry && manifestEntry.Length < 1024 * 1024)
            {
                try
                {
                    using var stream = manifestEntry.Open();
                    manifest = JsonSerializer.Deserialize<ArchiveManifest>(stream, Json);
                }
                catch (JsonException)
                {
                    manifest = null; // an unreadable description: the files still speak for themselves
                }
            }

            var described = (manifest?.Songs ?? []).GroupBy(s => s.File, StringComparer.OrdinalIgnoreCase)
                                                   .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            var places = PlacesByFile(manifest);
            var tabs = files.Where(e => IsTablature(e.FullName)).ToList();
            if (tabs.Count == 0)
                throw new LibraryArchiveException(ArchiveProblem.NoSongs, Path.GetFileName(zipPath));

            Directory.CreateDirectory(scratch);
            long unpacked = 0;
            var entries = new List<ArchiveEntry>();
            var contents = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in tabs)
            {
                byte[] bytes = ReadCapped(e, MaxUnpackedBytes - unpacked);
                unpacked += bytes.Length;
                contents[e.FullName] = bytes;
                string fileName = UniqueName(SafeName(Path.GetFileName(e.FullName)), names);
                described.TryGetValue(e.FullName, out var said);
                entries.Add(Check(e.FullName, fileName, bytes, said, scratch) with
                {
                    Tags = (said?.Tags ?? []).Select(ShelfNames.Clean).Where(t => t.Length > 0).DistinctBy(ShelfNames.Key).ToList(),
                    Places = places.TryGetValue(e.FullName, out var own) ? own : [],
                });
            }
            return new ArchiveContent(entries, contents, files.Count - tabs.Count - (manifest is null ? 0 : 1), manifest is not null);
        }
    }

    // Lot 25: the collections of a manifest, read back song by song (format 1 has none).
    private static Dictionary<string, IReadOnlyList<EntryPlace>> PlacesByFile(ArchiveManifest? manifest)
    {
        var byFile = new Dictionary<string, List<EntryPlace>>(StringComparer.OrdinalIgnoreCase);
        foreach (var collection in manifest?.Collections ?? [])
        {
            string name = ShelfNames.Clean(collection.Name);
            if (name.Length == 0)
                continue;
            foreach (var place in collection.Songs ?? [])
            {
                if (string.IsNullOrEmpty(place.File))
                    continue;
                if (!byFile.TryGetValue(place.File, out var list))
                    byFile[place.File] = list = [];
                if (!list.Any(p => ShelfNames.Key(p.Collection) == ShelfNames.Key(name)))
                    list.Add(new EntryPlace(name, Math.Max(1, place.Position)));
            }
        }
        return byFile.ToDictionary(p => p.Key, p => (IReadOnlyList<EntryPlace>)p.Value, StringComparer.OrdinalIgnoreCase);
    }

    // The loader reads from a file: a temporary copy, removed at once.
    private static ArchiveEntry Check(string entryName, string fileName, byte[] bytes, ArchiveSong? said, string scratch)
    {
        string hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        string format = Path.GetExtension(fileName).TrimStart('.').ToUpperInvariant();
        string temp = Path.Combine(scratch, Guid.NewGuid().ToString("N") + Path.GetExtension(fileName));
        try
        {
            File.WriteAllBytes(temp, bytes);
            var song = SongLoader.Load(temp);
            string fallback = Path.GetFileNameWithoutExtension(fileName);
            return new ArchiveEntry
            {
                EntryName = entryName, FileName = fileName, Format = format, Hash = hash,
                Title = FirstNonEmpty(said?.Title, song.Title, fallback),
                Artist = FirstNonEmpty(said?.Artist, song.Artist, ""),
                Tuning = said?.Tuning ?? TuningOf(song) ?? "",
            };
        }
        catch (SongLoadException ex)
        {
            return new ArchiveEntry
            {
                EntryName = entryName, FileName = fileName, Format = format, Hash = hash,
                Title = FirstNonEmpty(said?.Title, Path.GetFileNameWithoutExtension(fileName), fileName),
                Artist = said?.Artist ?? "", Error = ex.Message,
            };
        }
        finally
        {
            try { File.Delete(temp); } catch (IOException) { }
        }
    }

    private static string FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim() ?? "";

    // The header's size can lie: the content is read with a hard limit.
    private static byte[] ReadCapped(ZipArchiveEntry entry, long room)
    {
        using var stream = entry.Open();
        using var copy = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            copy.Write(buffer, 0, read);
            if (copy.Length > room)
                throw new LibraryArchiveException(ArchiveProblem.TooLarge, (MaxUnpackedBytes / 1024 / 1024).ToString());
        }
        return copy.ToArray();
    }

    /// <summary>A relative path that stays inside the zip: no drive, no root, no « .. ».</summary>
    public static bool IsSafe(string entryName)
    {
        if (string.IsNullOrWhiteSpace(entryName) || entryName.Contains(':') || entryName.StartsWith('/') || entryName.StartsWith('\\'))
            return false;
        return entryName.Split('/', '\\').All(part => part != ".." && part != ".");
    }

    public static bool IsTablature(string entryName) =>
        SongLoader.Extensions.Contains(Path.GetExtension(entryName).ToLowerInvariant());

    private static string SafeName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        string clean = new string(name.Select(c => invalid.Contains(c) || char.IsControl(c) ? '_' : c).ToArray()).Trim(' ', '.');
        return clean.Length == 0 ? "morceau" + Path.GetExtension(name) : clean;
    }

    /// <summary>Writes the chosen entries into <paramref name="folder"/>; returns their paths, in order.</summary>
    public static IReadOnlyList<string> Extract(ArchiveContent content, IEnumerable<ArchiveEntry> chosen, string folder)
    {
        Directory.CreateDirectory(folder);
        var paths = new List<string>();
        foreach (var entry in chosen)
        {
            string path = Path.Combine(folder, entry.FileName);
            if (!Path.GetFullPath(path).StartsWith(Path.GetFullPath(folder), StringComparison.OrdinalIgnoreCase))
                throw new LibraryArchiveException(ArchiveProblem.UnsafePath, entry.EntryName);
            File.WriteAllBytes(path, content.ContentOf(entry));
            paths.Add(path);
        }
        return paths;
    }
}
