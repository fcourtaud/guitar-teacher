using GuitarTeacher.Core.History;
using Microsoft.Data.Sqlite;

namespace GuitarTeacher.Tests;

/// <summary>Lot 15: what an installed copy brings for its first start (test songs, FreePats notes).</summary>
public sealed class FirstRunSeedTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "gt-seed-" + Guid.NewGuid().ToString("N"));
    private string Seed => Path.Combine(dir, "premier-demarrage");

    public FirstRunSeedTests() => Directory.CreateDirectory(dir);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }

    [Fact]
    public void AddSongs_AddsEveryReadableSong_InFileNameOrder_AndSkipsTheOthers()
    {
        string songs = FirstRunSeed.SongsFolder(Seed);
        Directory.CreateDirectory(songs);
        File.Copy(Assets.Tab("notes-simples.tex"), Path.Combine(songs, "2-notes-simples.tex"));
        File.Copy(Assets.Tab("accords.tex"), Path.Combine(songs, "1-accords.tex"));
        File.WriteAllText(Path.Combine(songs, "3-illisible.gp"), "not a Guitar Pro file");
        File.WriteAllText(Path.Combine(songs, "lisez-moi.txt"), "not a song");
        var store = new HistoryStore(Path.Combine(dir, "history.db"));

        int added = FirstRunSeed.AddSongs(store, songs);

        Assert.Equal(2, added);
        var library = store.Library().OrderBy(s => s.Id).ToList();
        Assert.Equal(["Accords ouverts", "Notes simples"], library.Select(s => s.Title));
        Assert.All(library, s => Assert.Equal("Guitar Teacher", s.Artist));
        // Played from the library's own copy, not from the installation folder.
        Assert.All(library, s => Assert.StartsWith(store.LibraryDirectory, store.PathOf(s.Id)));
    }

    [Fact]
    public void AddSongs_DoesNothing_WithoutTheFolder()
    {
        var store = new HistoryStore(Path.Combine(dir, "history.db"));

        Assert.Equal(0, FirstRunSeed.AddSongs(store, Path.Combine(dir, "absent")));
        Assert.Empty(store.Library());
    }

    [Fact]
    public void CopySounds_FillsAnEmptyFolder_AndNeverTouchesExistingNotes()
    {
        string source = FirstRunSeed.SoundsFolder(Seed);
        Directory.CreateDirectory(source);
        File.WriteAllBytes(Path.Combine(source, "40.wav"), [1]);
        File.WriteAllBytes(Path.Combine(source, "45.wav"), [2]);
        string target = Path.Combine(dir, "sons-freepats");

        Assert.Equal(2, FirstRunSeed.CopySounds(source, target));
        Assert.Equal([1], File.ReadAllBytes(Path.Combine(target, "40.wav")));

        File.WriteAllBytes(Path.Combine(source, "40.wav"), [9]);
        Assert.Equal(0, FirstRunSeed.CopySounds(source, target));
        Assert.Equal([1], File.ReadAllBytes(Path.Combine(target, "40.wav")));
        Assert.Equal(0, FirstRunSeed.CopySounds(Path.Combine(dir, "absent"), Path.Combine(dir, "autre")));
    }
}
