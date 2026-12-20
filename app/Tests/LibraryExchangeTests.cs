using System.IO.Compression;
using System.Text.Json;
using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Evaluation;
using GuitarTeacher.Core.History;
using Microsoft.Data.Sqlite;

namespace GuitarTeacher.Tests;

/// <summary>Lot 23: deleting songs with their history, exporting and importing the library as a zip.</summary>
public sealed class LibraryExchangeTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "gt-tests-" + Guid.NewGuid().ToString("N"));

    public LibraryExchangeTests() => Directory.CreateDirectory(dir);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }

    private HistoryStore Store(string name = "a") => new(Path.Combine(dir, name, "history.db"));

    private string UserFile(string asset, string? name = null)
    {
        string path = Path.Combine(dir, "mes-morceaux", name ?? asset);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.Copy(Assets.Tab(asset), path, overwrite: true);
        return path;
    }

    private static SessionRecord Session(double score) => new()
    {
        StartedAt = DateTime.Now, DurationSeconds = 30, Score = score, Correct = 5, LastBar = 3,
        Faults = [new FaultRecord(1, 2, FaultKind.WrongNote, 0, 60, 1.5), new FaultRecord(2, 2, FaultKind.Late, 80, -1, 2)],
    };

    private static long Count(HistoryStore store, string sql)
    {
        string db = Path.Combine(Path.GetDirectoryName(store.LibraryDirectory)!, "history.db");
        using var connection = new SqliteConnection($"Data Source={db};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return (long)command.ExecuteScalar()!;
    }

    private string ImportRoot => Path.Combine(dir, "importes");

    // --- Delete -----------------------------------------------------------------------------------

    [Fact]
    public void Delete_ErasesTheSongItsSessionsFaultsAndSound_ButNoFile()
    {
        var store = Store();
        string original = UserFile("exemple.tex");
        string kept = store.Add(original, "Exercice", "Le prof");
        long id = store.EnsureSong(kept, "Exercice", "tex");
        store.SaveSession(id, Session(50));
        store.SaveSession(id, Session(70));
        store.SetPreset(kept, "Exercice", [1, 2, 3]);
        string other = store.Add(UserFile("accords.tex"), "Accords", "");
        store.SaveSession(store.EnsureSong(other, "Accords", "tex"), Session(40));

        var paths = store.Delete(id);

        Assert.Equal((kept, (string?)original), paths);
        Assert.Equal("Accords", Assert.Single(store.Library()).Title);
        Assert.Equal(1, Count(store, "SELECT COUNT(*) FROM sessions;"));
        Assert.Equal(2, Count(store, "SELECT COUNT(*) FROM faults;"));
        Assert.Equal(1, Count(store, "SELECT COUNT(*) FROM songs;"));
        Assert.Null(store.GetPreset(kept));
        Assert.True(File.Exists(original));
        Assert.True(File.Exists(kept));
        Assert.Null(store.Delete(id));
    }

    [Fact]
    public void ADeletedSong_AddedAgain_StartsWithoutHistory()
    {
        var store = Store();
        string original = UserFile("exemple.tex");
        string kept = store.Add(original, "Exercice", "");
        long id = store.EnsureSong(kept, "Exercice", "tex");
        store.SaveSession(id, Session(50));

        store.Delete(id);
        store.Add(original, "Exercice", "");

        var song = Assert.Single(store.Library());
        Assert.Equal(0, song.Sessions);
        Assert.Empty(store.Songs());
    }

    [Fact]
    public void Deleting_AsksFirst_WithTheSessionCount_ThenTellsTheSongScreen()
    {
        var store = Store();
        string kept = store.Add(UserFile("exemple.tex"), "Exercice", "");
        long id = store.EnsureSong(kept, "Exercice", "tex");
        for (int i = 0; i < 5; i++)
            store.SaveSession(id, Session(50 + i));
        var vm = new LibraryViewModel(store, importRoot: ImportRoot);
        (string Path, string? Origin)? told = null;
        vm.SongDeleted += (path, origin) => told = (path, origin);

        vm.DeleteCommand.Execute(vm.Songs[0]);
        Assert.True(vm.IsConfirmingDelete);
        Assert.Equal("Supprimer « Exercice » de la bibliothèque ? Ses 5 séances et son historique seront effacés. Le fichier reste sur ton disque.",
                     vm.ConfirmDeleteText);

        vm.CancelDeleteCommand.Execute(null);
        Assert.Single(store.Library());

        vm.DeleteCommand.Execute(vm.Songs[0]);
        vm.ConfirmDeleteCommand.Execute(null);
        Assert.Empty(store.Library());
        Assert.True(vm.IsEmpty);
        Assert.Equal(kept, told?.Path);
        Assert.False(vm.HasError);
    }

    [Fact]
    public void SelectMode_TicksCards_AndDeletesThemTogether()
    {
        var store = Store();
        store.Add(UserFile("exemple.tex"), "Exercice", "");
        store.Add(UserFile("accords.tex"), "Accords", "");
        store.Add(UserFile("notes-simples.tex"), "Notes", "");
        var vm = new LibraryViewModel(store, importRoot: ImportRoot);

        vm.StartSelectingCommand.Execute(null);
        vm.PlayCommand.Execute(vm.Songs.Single(s => s.Title == "Exercice")); // a click ticks, does not open
        vm.Songs.Single(s => s.Title == "Accords").Mark.IsChecked = true;
        Assert.Equal(2, vm.CheckedCount);
        Assert.Equal("Supprimer (2)", vm.DeleteCheckedText);

        vm.DeleteCheckedCommand.Execute(null);
        Assert.StartsWith("Supprimer 2 morceaux de la bibliothèque ?", vm.ConfirmDeleteText);
        vm.ConfirmDeleteCommand.Execute(null);

        Assert.Equal("Notes", Assert.Single(store.Library()).Title);
        Assert.False(vm.IsSelecting);
        Assert.Equal(0, vm.CheckedCount);
    }

    // --- Export and import ------------------------------------------------------------------------

    [Fact]
    public async Task ExportThenImport_BringsTheSongsIntoAnotherLibrary()
    {
        var mine = Store("a");
        string kept = mine.Add(UserFile("exemple.tex"), "Exercice", "Le prof");
        mine.SaveSession(mine.EnsureSong(kept, "Exercice", "tex"), Session(50));
        mine.Add(UserFile("exemple.gp"), "Exemple GP", "");
        string zip = Path.Combine(dir, "export.zip");
        var vm = new LibraryViewModel(mine, importRoot: ImportRoot) { PickExportPath = _ => Task.FromResult<string?>(zip) };

        vm.StartSelectingCommand.Execute(null);
        vm.CheckPageCommand.Execute(null);
        await vm.ExportCheckedCommand.ExecuteAsync(null);
        Assert.False(vm.HasError, vm.Status);
        Assert.StartsWith("2 morceaux exportés", vm.Status);

        using (var archive = ZipFile.OpenRead(zip))
        {
            Assert.Equal(["guitar-teacher-bibliotheque.json", "morceaux/Exemple GP.gp", "morceaux/Le prof - Exercice.tex"],
                         archive.Entries.Select(e => e.FullName).Order().ToArray());
            using var reader = new StreamReader(archive.GetEntry(LibraryArchive.ManifestName)!.Open());
            string json = reader.ReadToEnd();
            var manifest = JsonSerializer.Deserialize<ArchiveManifest>(json)!;
            Assert.Equal(LibraryArchive.FormatVersion, manifest.Format);
            var exercice = manifest.Songs.Single(s => s.Title == "Exercice");
            Assert.Equal(("Le prof", 80.0), (exercice.Artist, exercice.Tempo));
            Assert.False(string.IsNullOrEmpty(exercice.Tuning));
            // Nothing personal: no path of this PC, no history.
            Assert.DoesNotContain(dir.Replace("\\", "\\\\"), json);
            Assert.DoesNotContain("score", json, StringComparison.OrdinalIgnoreCase);
        }

        var theirs = Store("b");
        var other = new LibraryViewModel(theirs, importRoot: ImportRoot);
        await other.OpenImportAsync(zip);
        Assert.True(other.IsImporting);
        Assert.Equal(2, other.ImportCheckedCount);
        other.ConfirmImportCommand.Execute(null);

        Assert.Equal("2 morceaux importés dans la bibliothèque.", other.Status);
        var songs = theirs.Library();
        Assert.Equal(["Exemple GP", "Exercice"], songs.Select(s => s.Title).Order().ToArray());
        Assert.Equal("Le prof", songs.Single(s => s.Title == "Exercice").Artist);
        Assert.All(songs, s => Assert.Equal(0, s.Sessions));
        Assert.Single(Directory.GetDirectories(ImportRoot));
        Assert.Equal(2, Directory.GetFiles(Directory.GetDirectories(ImportRoot)[0]).Length);
        Assert.False(other.IsImporting);
    }

    [Fact]
    public void Export_LeavesOutASongWithoutFile_AndSaysSo()
    {
        string zip = Path.Combine(dir, "export.zip");
        var result = LibraryArchive.Export(zip,
            [new ExportItem(UserFile("exemple.tex"), "Exercice", ""), new ExportItem(Path.Combine(dir, "parti.gp"), "Parti", "")], "1.2.3");

        Assert.Equal(1, result.Exported);
        Assert.Equal(["Parti"], result.Missing);
        Assert.Contains("Sans fichier, donc pas exporté : « Parti »", LibraryMessages.ExportedMissing(result.Missing));
    }

    [Fact]
    public async Task SongsAlreadyThere_AreFlaggedAndUnticked()
    {
        var store = Store();
        store.Add(UserFile("exemple.tex"), "Exercice de démonstration", "Guitar Teacher");
        string zip = Path.Combine(dir, "z.zip");
        LibraryArchive.Export(zip,
        [
            new ExportItem(UserFile("exemple.tex", "copie.tex"), "Exercice de démonstration", "Guitar Teacher"), // same content
            new ExportItem(UserFile("accords.tex"), "Accords ouverts", "Guitar Teacher"),
        ], "1");
        var vm = new LibraryViewModel(store, importRoot: ImportRoot);

        await vm.OpenImportAsync(zip);

        var same = vm.ImportCandidates.Single(c => c.Title == "Exercice de démonstration");
        Assert.True(same.AlreadyThere);
        Assert.False(same.IsChecked);
        Assert.Equal("déjà dans ta bibliothèque", same.Note);
        Assert.True(vm.ImportCandidates.Single(c => c.Title == "Accords ouverts").IsChecked);

        vm.UncheckAllImportCommand.Execute(null);
        Assert.False(vm.CanConfirmImport);
        vm.CheckAllImportCommand.Execute(null);
        Assert.Equal("Importer (2)", vm.ImportButtonText);
    }

    [Fact]
    public async Task ASongWhoseArtistIsUnknownHere_IsStillFoundByItsTitle()
    {
        var store = Store();
        string kept = store.Add(UserFile("accords.tex"), "Accords ouverts", "");
        File.AppendAllText(kept, "\n"); // not the same bytes any more
        string zip = Path.Combine(dir, "z.zip");
        LibraryArchive.Export(zip, [new ExportItem(UserFile("accords.tex", "autre.tex"), "Accords ouverts", "Guitar Teacher"),
                                    new ExportItem(UserFile("notes-simples.tex"), "Accords ouverts", "Quelqu'un d'autre")], "1");
        var vm = new LibraryViewModel(store, importRoot: ImportRoot);

        await vm.OpenImportAsync(zip);

        // The library's artist is unknown: both match on the title.
        Assert.All(vm.ImportCandidates, c => Assert.True(c.AlreadyThere));

        Assert.False(LibraryViewModel.SameSong(
            new LibrarySong(1, "Accords ouverts", "Moi", "", "tex", DateTime.MinValue, 0, 0, null),
            vm.ImportCandidates.Single(c => c.Artist == "Quelqu'un d'autre").Entry));
    }

    [Fact]
    public async Task AZipWithoutManifest_StillImports_WithTitleAndArtistFromTheFiles()
    {
        string zip = Path.Combine(dir, "brut.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            archive.CreateEntryFromFile(Assets.Tab("accords.tex"), "tabs/accords.tex");
            archive.CreateEntryFromFile(Assets.Tab("exemple.gp"), "exemple.gp");
            archive.CreateEntry("lisez-moi.txt");
        }
        var store = Store();
        var vm = new LibraryViewModel(store, importRoot: ImportRoot);

        await vm.OpenImportAsync(zip);

        Assert.True(vm.IsImporting, vm.Status);
        var accords = vm.ImportCandidates.Single(c => c.Entry.FileName == "accords.tex");
        Assert.Equal(("Accords ouverts", "Guitar Teacher", "TEX"), (accords.Title, accords.Artist, accords.Entry.Format));
        Assert.Contains("1 autre fichier laissé de côté", vm.ImportSummary);
        vm.ConfirmImportCommand.Execute(null);
        Assert.Equal(2, store.Library().Count);
    }

    [Fact]
    public async Task AnUnreadableFile_IsShownWithItsReason_AndCannotBeTicked()
    {
        string zip = Path.Combine(dir, "abime.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            using (var writer = new StreamWriter(archive.CreateEntry("morceaux/abime.gp5").Open()))
                writer.Write("ceci n'est pas une tablature");
            archive.CreateEntryFromFile(Assets.Tab("accords.tex"), "morceaux/accords.tex");
        }
        var store = Store();
        var vm = new LibraryViewModel(store, importRoot: ImportRoot);

        await vm.OpenImportAsync(zip);

        var broken = vm.ImportCandidates.Single(c => c.Entry.FileName == "abime.gp5");
        Assert.False(broken.CanImport);
        Assert.False(broken.IsChecked);
        Assert.StartsWith("Fichier illisible : ", broken.Note);
        Assert.DoesNotContain("illisible : Fichier", broken.Note);
        broken.IsChecked = true;
        Assert.False(broken.IsChecked);
        vm.CheckAllImportCommand.Execute(null);
        Assert.Equal(1, vm.ImportCheckedCount);
        vm.ConfirmImportCommand.Execute(null);
        Assert.Equal("Accords ouverts", Assert.Single(store.Library()).Title);
    }

    [Theory]
    [InlineData("../evil.tex")]
    [InlineData("morceaux/../../evil.tex")]
    [InlineData("/absolu.tex")]
    [InlineData("C:/Windows/evil.tex")]
    [InlineData("morceaux\\..\\evil.tex")]
    public async Task ATrappedZip_IsRefusedWhole(string entry)
    {
        string zip = Path.Combine(dir, "piege.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            archive.CreateEntryFromFile(Assets.Tab("accords.tex"), "morceaux/accords.tex");
            archive.CreateEntryFromFile(Assets.Tab("exemple.tex"), entry);
        }
        var store = Store();
        var vm = new LibraryViewModel(store, importRoot: ImportRoot);

        await vm.OpenImportAsync(zip);

        Assert.False(vm.IsImporting);
        Assert.True(vm.HasError);
        Assert.Contains("chemin dangereux", vm.Status);
        Assert.Empty(store.Library());
        Assert.False(Directory.Exists(ImportRoot));
        Assert.False(File.Exists(Path.Combine(dir, "evil.tex")));
    }

    [Fact]
    public void TooManyFiles_OrNotAZip_OrNoSongs_AreSaidInWords()
    {
        string many = Path.Combine(dir, "beaucoup.zip");
        using (var archive = ZipFile.Open(many, ZipArchiveMode.Create))
            for (int i = 0; i <= LibraryArchive.MaxEntries; i++)
                archive.CreateEntry($"morceaux/{i}.tex");
        var ex = Assert.Throws<LibraryArchiveException>(() => LibraryArchive.Read(many, Path.Combine(dir, "tmp")));
        Assert.Equal("ce zip contient 201 fichiers ; 200 au plus.", LibraryMessages.Problem(ex));

        string fake = Path.Combine(dir, "faux.zip");
        File.WriteAllText(fake, "pas un zip");
        ex = Assert.Throws<LibraryArchiveException>(() => LibraryArchive.Read(fake, Path.Combine(dir, "tmp")));
        Assert.Equal(ArchiveProblem.NotAZip, ex.Problem);

        string empty = Path.Combine(dir, "vide.zip");
        using (var archive = ZipFile.Open(empty, ZipArchiveMode.Create))
            archive.CreateEntry("photo.jpg");
        ex = Assert.Throws<LibraryArchiveException>(() => LibraryArchive.Read(empty, Path.Combine(dir, "tmp")));
        Assert.Equal(ArchiveProblem.NoSongs, ex.Problem);
    }

    [Fact]
    public void AZipTooLargeOnceUnpacked_IsRefused()
    {
        string big = Path.Combine(dir, "gros.zip");
        using (var archive = ZipFile.Open(big, ZipArchiveMode.Create))
        {
            using var stream = archive.CreateEntry("morceaux/gros.gp", CompressionLevel.Fastest).Open();
            var zeros = new byte[1024 * 1024];
            for (int i = 0; i <= LibraryArchive.MaxUnpackedBytes / zeros.Length; i++)
                stream.Write(zeros);
        }
        var ex = Assert.Throws<LibraryArchiveException>(() => LibraryArchive.Read(big, Path.Combine(dir, "tmp")));
        Assert.Equal(ArchiveProblem.TooLarge, ex.Problem);
    }

    [Theory]
    [InlineData("Titre", "", ".GP5", "Titre.gp5")]
    [InlineData("A/B: C?", "Moi", ".tex", "Moi - A_B_ C_.tex")]
    [InlineData("  ", "", ".gp", "morceau.gp")]
    public void SafeFileNames(string title, string artist, string ext, string expected) =>
        Assert.Equal(expected, LibraryArchive.SafeFileName(title, artist, ext));
}
