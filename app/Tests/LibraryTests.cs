using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.History;
using Microsoft.Data.Sqlite;

namespace GuitarTeacher.Tests;

/// <summary>The song library: files kept in the local database, one identity shared with the history.</summary>
public sealed class LibraryTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "gt-tests-" + Guid.NewGuid().ToString("N"));
    private string DbPath => Path.Combine(dir, "history.db");

    public LibraryTests() => Directory.CreateDirectory(dir);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }

    // A copy of a repository song, as a file of the user's that may move or disappear.
    private string UserFile(string name = "exemple.tex")
    {
        string path = Path.Combine(dir, "mes-morceaux", name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.Copy(Assets.Tab("exemple.tex"), path, overwrite: true);
        return path;
    }

    private static SessionRecord Session(double score) => new() { StartedAt = DateTime.Now, DurationSeconds = 30, Score = score, Correct = 5 };

    [Fact]
    public void AddedSong_IsKeptInTheDatabase_AndWrittenBackWhenItsFilesAreGone()
    {
        var store = new HistoryStore(DbPath);
        string original = UserFile();
        string kept = store.Add(original, "Exercice", "Le prof");

        Assert.StartsWith(store.LibraryDirectory, kept);
        var song = Assert.Single(store.Library());
        Assert.Equal(("Exercice", "Le prof", "exemple.tex", "tex"), (song.Title, song.Artist, song.FileName, song.Format));
        Assert.Equal(0, song.Sessions);

        File.Delete(original);
        File.Delete(kept);
        string? again = store.PathOf(song.Id);
        Assert.Equal(kept, again);
        Assert.Equal(File.ReadAllBytes(Assets.Tab("exemple.tex")), File.ReadAllBytes(again!));
    }

    [Fact]
    public void ASongAlreadyPlayed_KeepsItsHistory_AndItsFileStaysTheSameSong()
    {
        var store = new HistoryStore(DbPath);
        string original = UserFile();
        long id = store.EnsureSong(original, "Exercice", "tex");
        store.SaveSession(id, Session(72));

        string kept = store.Add(original, "Exercice", "");
        var song = Assert.Single(store.Library());
        Assert.Equal(id, song.Id);
        Assert.Equal(1, song.Sessions);
        Assert.Equal(72, song.BestScore);

        // Played again from the library copy or from the original file: still the same song.
        Assert.Equal(id, store.EnsureSong(kept, "Exercice", "tex"));
        Assert.Equal(id, store.EnsureSong(original, "Exercice", "tex"));
    }

    [Fact]
    public void AddingTheSameFileAgain_UpdatesTheSong_WithoutADuplicate()
    {
        var store = new HistoryStore(DbPath);
        string original = UserFile();
        string first = store.Add(original, "Exercice", "");
        File.AppendAllText(original, "\n// corrigé\n");
        string second = store.Add(original, "Exercice corrigé", "");

        Assert.Equal(first, second);
        var song = Assert.Single(store.Library());
        Assert.Equal("Exercice corrigé", song.Title);
        Assert.Contains("// corrigé", File.ReadAllText(second));

        // Adding the library copy itself changes nothing either.
        Assert.Equal(first, store.Add(second, "Exercice corrigé", ""));
        Assert.Single(store.Library());
    }

    [Fact]
    public void RemovedSong_LeavesTheLibrary_AndComesBackWithItsHistory()
    {
        var store = new HistoryStore(DbPath);
        string original = UserFile();
        string kept = store.Add(original, "Exercice", "");
        long id = store.EnsureSong(kept, "Exercice", "tex");
        store.SaveSession(id, Session(50));

        store.Remove(id);
        Assert.Empty(store.Library());
        Assert.Single(store.Songs()); // the history still knows it

        store.Add(original, "Exercice", "");
        Assert.Equal(1, Assert.Single(store.Library()).Sessions);
    }

    [Fact]
    public void PlayedSongs_JoinTheLibraryOnce_WhenTheirFileStillExists()
    {
        var store = new HistoryStore(DbPath);
        string present = UserFile("present.tex");
        string gone = Path.Combine(dir, "parti.tex");
        store.SaveSession(store.EnsureSong(present, "Présent", "tex"), Session(40));
        store.SaveSession(store.EnsureSong(gone, "Parti", "tex"), Session(40));
        store.EnsureSong(UserFile("jamais.tex"), "Jamais joué", "tex");

        Assert.Equal(1, store.AdoptPlayedSongs());
        Assert.Equal("Présent", Assert.Single(store.Library()).Title);
        Assert.Equal(0, store.AdoptPlayedSongs());
    }

    [Fact]
    public void ADatabaseMadeBeforeTheLibrary_IsCopiedBeforeItChanges()
    {
        using (var db = new SqliteConnection($"Data Source={DbPath};Pooling=False"))
        {
            db.Open();
            using var create = db.CreateCommand();
            create.CommandText = """
                CREATE TABLE songs (id INTEGER PRIMARY KEY, title TEXT NOT NULL, source TEXT NOT NULL, path TEXT NOT NULL UNIQUE, guitar_rig_preset BLOB);
                INSERT INTO songs(title, source, path) VALUES ('Ancien', 'gp', 'C:\ancien.gp');
                """;
            create.ExecuteNonQuery();
        }

        var store = new HistoryStore(DbPath);

        Assert.True(File.Exists(Path.Combine(dir, "history.avant-bibliotheque.db")));
        Assert.Equal(1, store.EnsureSong("C:\\ancien.gp", "Ancien", "gp")); // the old songs are still there
        Assert.Empty(store.Library());
    }

    [Fact]
    public void SongOpenedFromAFile_JoinsTheLibrary_AndPlaysFromIt()
    {
        var store = new HistoryStore(DbPath);
        var song = new SongViewModel { History = store, Library = store };
        int changes = 0;
        song.LibraryChanged += () => changes++;

        Assert.True(song.OpenAndKeep(UserFile()), song.Error);

        Assert.Equal(1, changes);
        Assert.StartsWith(store.LibraryDirectory, song.Song!.SourcePath);
        Assert.Single(store.Library());
    }

    [Fact]
    public void LibraryScreen_FiltersAndOpensASong()
    {
        var store = new HistoryStore(DbPath);
        store.Add(UserFile("a.tex"), "Gamme de La", "Prof");
        store.Add(UserFile("b.tex"), "Arpèges", "Autre");
        var vm = new LibraryViewModel(store);
        Assert.Equal("2 morceaux", vm.CountText);

        vm.Filter = "prof";
        var line = Assert.Single(vm.Songs);
        Assert.Equal("1 sur 2 morceaux", vm.CountText);

        string? opened = null;
        vm.PlayRequested += path => opened = path;
        vm.PlayCommand.Execute(line);
        Assert.Equal(store.PathOf(line.Id), opened);

        vm.DeleteCommand.Execute(line);
        vm.ConfirmDeleteCommand.Execute(null);
        Assert.Empty(vm.Songs);
        Assert.Contains("supprimé", vm.Status);
    }

    [Fact]
    public void Menu_HasTheLibraryScreen()
    {
        var main = new MainWindowViewModel();
        main.SelectScreenCommand.Execute("5");
        Assert.Equal("Bibliothèque", main.CurrentScreenName);
        Assert.True(main.IsLibraryScreen);
        Assert.Equal("library", MainWindowViewModel.TabNames[5]);
    }
}
