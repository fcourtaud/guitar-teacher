using GuitarTeacher.Core.Songs;

namespace GuitarTeacher.Core.History;

/// <summary>
/// What an installed copy brings for its first start (lot 15, delivery on a USB key): the test songs
/// and the FreePats guitar notes, kept in a folder next to the executable. The songs join the
/// library only when the database is new, so songs removed later never come back; the notes are
/// copied only when none are there yet.
/// </summary>
public static class FirstRunSeed
{
    /// <summary>The folder shipped next to the executable (absent in a development build).</summary>
    public static string DefaultFolder { get; } = Path.Combine(AppContext.BaseDirectory, "premier-demarrage");

    public static string SongsFolder(string seedFolder) => Path.Combine(seedFolder, "morceaux");

    public static string SoundsFolder(string seedFolder) => Path.Combine(seedFolder, "sons-freepats");

    /// <summary>
    /// Adds every readable song of <paramref name="songsFolder"/> to the library, in file name order;
    /// a file that cannot be read is skipped. Returns the number of songs added.
    /// </summary>
    public static int AddSongs(ISongLibrary library, string songsFolder)
    {
        if (!Directory.Exists(songsFolder))
            return 0;
        int added = 0;
        var files = Directory.EnumerateFiles(songsFolder)
            .Where(f => SongLoader.Extensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            try
            {
                var song = SongLoader.Load(file);
                library.Add(file, song.Title, song.Artist);
                added++;
            }
            catch (SongLoadException)
            {
                // A song that does not load is left out; the others still come.
            }
        }
        return added;
    }

    /// <summary>
    /// Copies the WAV notes of <paramref name="sourceFolder"/> into <paramref name="targetFolder"/>
    /// when it has none. Returns the number of files copied.
    /// </summary>
    public static int CopySounds(string sourceFolder, string targetFolder)
    {
        if (!Directory.Exists(sourceFolder))
            return 0;
        if (Directory.Exists(targetFolder) && Directory.EnumerateFiles(targetFolder, "*.wav").Any())
            return 0;
        Directory.CreateDirectory(targetFolder);
        int copied = 0;
        foreach (var file in Directory.EnumerateFiles(sourceFolder, "*.wav"))
        {
            File.Copy(file, Path.Combine(targetFolder, Path.GetFileName(file)), overwrite: false);
            copied++;
        }
        return copied;
    }
}
