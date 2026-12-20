using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using GuitarTeacher.App.Mcp;
using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Evaluation;
using GuitarTeacher.Core.History;
using GuitarTeacher.Core.Settings;
using Microsoft.Data.Sqlite;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace GuitarTeacher.Tests;

/// <summary>Lot 25: the library organised with tags and ordered collections.</summary>
public sealed class LibraryShelvesTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "gt-shelves-" + Guid.NewGuid().ToString("N"));

    public LibraryShelvesTests() => Directory.CreateDirectory(dir);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }

    private HistoryStore Store(string name = "a") => new(Path.Combine(dir, name, "history.db"));

    private string ImportRoot => Path.Combine(dir, "importes");

    private string UserFile(string asset, string? name = null)
    {
        string path = Path.Combine(dir, "mes-morceaux", name ?? asset);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.Copy(Assets.Tab(asset), path, overwrite: true);
        return path;
    }

    // Three songs: Exercice, Accords, Notes (ids in this order).
    private (HistoryStore Store, long Exercice, long Accords, long Notes) ThreeSongs(string name = "a")
    {
        var store = Store(name);
        long Add(string asset, string title) => store.LibrarySongId(store.Add(UserFile(asset), title, ""))!.Value;
        return (store, Add("exemple.tex", "Exercice"), Add("accords.tex", "Accords"), Add("notes-simples.tex", "Notes"));
    }

    private static SessionRecord Session(double score) => new() { StartedAt = DateTime.Now, DurationSeconds = 30, Score = score, Correct = 5 };

    // --- Store ------------------------------------------------------------------------------------

    [Fact]
    public void ADatabaseOfBefore_KeepsItsSongsAndSessions_AndGainsTagsAndCollections()
    {
        // A database as the lots 9 to 24 left it, without the new tables.
        string path = Path.Combine(dir, "ancienne", "history.db");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using (var db = new SqliteConnection($"Data Source={path};Pooling=False"))
        {
            db.Open();
            using var command = db.CreateCommand();
            command.CommandText = """
                CREATE TABLE songs (id INTEGER PRIMARY KEY, title TEXT NOT NULL, source TEXT NOT NULL, path TEXT NOT NULL UNIQUE,
                    guitar_rig_preset BLOB, artist TEXT, file_name TEXT, origin TEXT, content BLOB, added_at TEXT,
                    in_library INTEGER NOT NULL DEFAULT 0);
                CREATE TABLE sessions (id INTEGER PRIMARY KEY, song_id INTEGER NOT NULL REFERENCES songs(id), started_at TEXT NOT NULL,
                    duration_s REAL NOT NULL, tempo_percent INTEGER NOT NULL, tolerance TEXT NOT NULL, wait_mode INTEGER NOT NULL,
                    loop_from INTEGER, loop_to INTEGER, score REAL NOT NULL, correct INTEGER NOT NULL, wrong INTEGER NOT NULL,
                    timing INTEGER NOT NULL, missed INTEGER NOT NULL, extra INTEGER NOT NULL, incomplete INTEGER NOT NULL, last_bar INTEGER);
                CREATE TABLE faults (id INTEGER PRIMARY KEY, session_id INTEGER NOT NULL REFERENCES sessions(id), expected_id INTEGER NOT NULL,
                    bar INTEGER NOT NULL, kind TEXT NOT NULL, offset_ms REAL NOT NULL, played_midi INTEGER NOT NULL, position_s REAL NOT NULL);
                INSERT INTO songs(id, title, source, path, artist, file_name, content, added_at, in_library)
                    VALUES (1, 'Ancien', 'tex', 'C:\absent\1-ancien.tex', 'Moi', 'ancien.tex', x'00', '2026-12-01T10:00:00', 1);
                INSERT INTO sessions(song_id, started_at, duration_s, tempo_percent, tolerance, wait_mode, score, correct, wrong, timing, missed, extra, incomplete)
                    VALUES (1, '2026-12-02T10:00:00', 60, 100, 'Normal', 0, 72, 10, 1, 0, 0, 0, 0);
                """;
            command.ExecuteNonQuery();
        }

        var store = new HistoryStore(path);

        var song = Assert.Single(store.Library());
        Assert.Equal(("Ancien", "Moi", 1, 72.0), (song.Title, song.Artist, song.Sessions, song.BestScore));
        Assert.Empty(song.Tags);
        store.AddTags([1], ["blues"]);
        long collection = store.EnsureCollection("Méthode")!.Value;
        store.AddToCollection(collection, [1]);
        Assert.Equal(["blues"], store.Library()[0].Tags);
        Assert.Equal([1L], store.CollectionSongs(collection));
        Assert.Single(store.Sessions(1));
    }

    [Fact]
    public void ATag_IsTheSameWhateverItsCaseAndSpaces_AndKeepsItsFirstSpelling()
    {
        var (store, exercice, accords, notes) = ThreeSongs();

        store.AddTags([exercice], ["Blues"]);
        store.AddTags([accords, notes], ["  blues ", "BLUES", "à   travailler", " "]);

        Assert.Equal([new TagInfo("à travailler", 2), new TagInfo("Blues", 3)], store.Tags());
        Assert.All(store.Library(), s => Assert.Contains("Blues", s.Tags));
        Assert.Equal("Blues", ShelfNames.Clean("\tBlues\n"));
        Assert.Equal(ShelfNames.MaxLength, ShelfNames.Clean(new string('x', 60)).Length);
    }

    [Fact]
    public void RenamingATag_ChangesItEverywhere_AndIntoAnotherMergesThem()
    {
        var (store, exercice, accords, notes) = ThreeSongs();
        store.AddTags([exercice, accords], ["prof"]);
        store.AddTags([notes], ["Prof du mardi"]);
        store.AddTags([accords], ["blues"]);

        Assert.True(store.RenameTag("PROF", "Professeur"));
        Assert.Equal(["blues", "Professeur"], store.Library().Single(s => s.Id == accords).Tags);

        Assert.True(store.RenameTag("prof du mardi", "professeur")); // merges into the existing one
        Assert.Equal(new TagInfo("Professeur", 3), store.Tags().Single(t => t.Name == "Professeur"));
        Assert.Equal(2, store.Tags().Count);

        Assert.False(store.RenameTag("inconnue", "x"));
        Assert.False(store.RenameTag("blues", "   "));
    }

    [Fact]
    public void RemovingOrDeletingATag_ForgetsIt_WhenNoSongCarriesItAnyMore()
    {
        var (store, exercice, accords, _) = ThreeSongs();
        store.AddTags([exercice, accords], ["blues", "prof"]);

        store.RemoveTag([exercice], "Blues");
        Assert.Equal(new TagInfo("blues", 1), store.Tags().Single(t => t.Name == "blues"));
        store.RemoveTag([accords], "blues");
        Assert.DoesNotContain(store.Tags(), t => t.Name == "blues");

        store.DeleteTag("PROF");
        Assert.Empty(store.Tags());
        Assert.All(store.Library(), s => Assert.Empty(s.Tags));
        Assert.Equal(3, store.Library().Count);

        store.SetTags(exercice, ["a", "B", "a"]);
        Assert.Equal(["a", "B"], store.Library().Single(s => s.Id == exercice).Tags);
        store.SetTags(exercice, []);
        Assert.Empty(store.Tags());
    }

    [Fact]
    public void ACollection_KeepsItsOrder_InsertsAtAPlace_AndMovesASong()
    {
        var (store, exercice, accords, notes) = ThreeSongs();
        long method = store.EnsureCollection("Méthode")!.Value;
        Assert.Equal(method, store.EnsureCollection("  méthode "));
        Assert.Null(store.EnsureCollection(" "));

        store.AddToCollection(method, [exercice, notes]);
        store.AddToCollection(method, [accords], position: 2);
        Assert.Equal([exercice, accords, notes], store.CollectionSongs(method));

        store.AddToCollection(method, [notes], position: 1); // already there: keeps its place
        Assert.Equal([exercice, accords, notes], store.CollectionSongs(method));
        store.AddToCollection(method, [notes], position: 1, move: true);
        Assert.Equal([notes, exercice, accords], store.CollectionSongs(method));
        store.AddToCollection(method, [exercice], position: 99, move: true);
        Assert.Equal([notes, accords, exercice], store.CollectionSongs(method));

        store.RemoveFromCollection(method, [accords]);
        Assert.Equal([new CollectionPlace(method, "Méthode", 2)], store.PlacesOf(exercice));
        Assert.Equal(new CollectionInfo(method, "Méthode", 2), Assert.Single(store.Collections()));

        store.SetCollectionSongs(method, [accords, exercice, accords]);
        Assert.Equal([accords, exercice], store.CollectionSongs(method));
    }

    [Fact]
    public void ASongInSeveralCollections_AndRenamingOrDeletingACollection_KeepsTheSongs()
    {
        var (store, exercice, accords, _) = ThreeSongs();
        long a = store.EnsureCollection("Méthode A")!.Value;
        long b = store.EnsureCollection("Méthode B")!.Value;
        store.AddToCollection(a, [exercice, accords]);
        store.AddToCollection(b, [accords]);
        Assert.Equal(["Méthode A", "Méthode B"], store.PlacesOf(accords).Select(p => p.Collection));

        Assert.False(store.RenameCollection(b, "méthode a")); // taken by another
        Assert.True(store.RenameCollection(b, "Duo"));
        Assert.True(store.RenameCollection(b, "DUO")); // its own name, another case
        store.DeleteCollection(a);

        Assert.Equal(["DUO"], store.Collections().Select(c => c.Name));
        Assert.Equal(3, store.Library().Count);
        Assert.Empty(store.PlacesOf(exercice));
    }

    [Fact]
    public void DeletingASong_TakesOffItsTagsAndPlaces_TheOthersCloseTheGap()
    {
        var (store, exercice, accords, notes) = ThreeSongs();
        long method = store.EnsureCollection("Méthode")!.Value;
        store.AddToCollection(method, [exercice, accords, notes]);
        store.AddTags([accords], ["seul"]);
        store.AddTags([accords, notes], ["prof"]);

        store.Delete(accords);

        Assert.Equal([exercice, notes], store.CollectionSongs(method));
        Assert.Equal([new CollectionPlace(method, "Méthode", 2)], store.PlacesOf(notes));
        Assert.Equal([new TagInfo("prof", 1)], store.Tags()); // « seul » is forgotten
    }

    // --- Screen -----------------------------------------------------------------------------------

    [Fact]
    public void TagPills_ShowSongsCarryingEveryTagChosen_AndTheSearchFindsTags()
    {
        var (store, exercice, accords, notes) = ThreeSongs();
        store.AddTags([exercice, accords], ["prof"]);
        store.AddTags([accords, notes], ["blues"]);
        var vm = new LibraryViewModel(store, importRoot: ImportRoot);

        Assert.True(vm.HasTagChips);
        Assert.Equal([("blues", 2), ("prof", 2)], vm.TagChips.Select(c => (c.Name, c.Count)));
        Assert.True(vm.NoTagChosen);

        vm.ToggleTagCommand.Execute("prof");
        Assert.Equal(["Accords", "Exercice"], vm.Songs.Select(s => s.Title).Order());
        vm.ToggleTagCommand.Execute("BLUES"); // both: only the songs carrying them all
        Assert.Equal(["Accords"], vm.Songs.Select(s => s.Title));
        Assert.True(vm.TagChips.All(c => c.IsSelected));
        Assert.Equal("blues · prof", vm.Songs[0].TagsText);

        vm.ClearTagsCommand.Execute(null);
        Assert.Equal(3, vm.Songs.Count);
        vm.Filter = "blu";
        Assert.Equal(["Accords", "Notes"], vm.Songs.Select(s => s.Title).Order());
    }

    [Fact]
    public void ACollectionShown_ListsItsSongsInOrder_Numbered_WithHowManyAreMastered()
    {
        var (store, exercice, accords, notes) = ThreeSongs();
        store.SaveSession(store.EnsureSong(store.PathOf(notes)!, "Notes", "tex"), Session(90));
        long method = store.EnsureCollection("Méthode")!.Value;
        store.AddToCollection(method, [notes, exercice]);
        var vm = new LibraryViewModel(store, importRoot: ImportRoot);

        Assert.Equal(["Tous les morceaux", "Méthode (2)"], vm.CollectionChoices.Select(c => c.Label));
        vm.SelectedCollection = vm.CollectionChoices[1];

        Assert.True(vm.IsCollectionShown);
        Assert.Equal(["1. Notes", "2. Exercice"], vm.Songs.Select(s => s.DisplayTitle));
        Assert.Equal("1 sur 2 maîtrisés", vm.CollectionText);
        Assert.Equal("Dans l'ordre du recueil", vm.SortText);

        vm.MoveDownCommand.Execute(vm.Songs[0]);
        Assert.Equal(["1. Exercice", "2. Notes"], vm.Songs.Select(s => s.DisplayTitle));
        vm.MoveDownCommand.Execute(vm.Songs[1]); // already last
        vm.MoveUpCommand.Execute(vm.Songs[1]);
        Assert.Equal([notes, exercice], store.CollectionSongs(method));

        vm.RemoveFromCollectionCommand.Execute(vm.Songs[0]);
        Assert.Equal(["1. Exercice"], vm.Songs.Select(s => s.DisplayTitle));
        Assert.Equal("« Notes » est retiré de « Méthode » ; il reste dans la bibliothèque.", vm.Status);
        Assert.Equal(3, store.Library().Count);

        vm.SelectedCollection = vm.CollectionChoices[0];
        Assert.Equal(3, vm.Songs.Count);
        Assert.All(vm.Songs, s => Assert.Equal(s.Title, s.DisplayTitle));
    }

    [Fact]
    public void UntaggedChip_ShowsOnlySongsWithoutTags_AndLetsTagsGo()
    {
        var (store, exercice, accords, _) = ThreeSongs();
        store.AddTags([exercice], ["prof"]);
        var settings = new SettingsStore(Path.Combine(dir, "settings.json"));
        var vm = new LibraryViewModel(store, importRoot: ImportRoot) { FilterStore = settings };

        Assert.True(vm.HasUntaggedChip);
        Assert.Equal(2, vm.UntaggedCount);

        vm.ToggleTagCommand.Execute("prof");
        vm.ToggleUntaggedCommand.Execute(null); // replaces the tags chosen
        Assert.True(vm.UntaggedChosen);
        Assert.False(vm.NoTagChosen);
        Assert.Equal(["Accords", "Notes"], vm.Songs.Select(s => s.Title).Order());
        Assert.DoesNotContain(vm.TagChips, c => c.IsSelected);

        var next = new LibraryViewModel(store, importRoot: ImportRoot) { FilterStore = settings };
        Assert.True(next.UntaggedChosen);
        Assert.Equal(2, next.Songs.Count);

        next.ToggleTagCommand.Execute("prof"); // a tag lets « Sans étiquette » go
        Assert.False(next.UntaggedChosen);
        Assert.Equal(["Exercice"], next.Songs.Select(s => s.Title));

        next.ToggleUntaggedCommand.Execute(null);
        next.ClearTagsCommand.Execute(null); // « Tout »
        Assert.True(next.NoTagChosen);
        Assert.Equal(3, next.Songs.Count);
    }

    [Fact]
    public void TheFilter_IsKeptFromOneStartToTheNext()
    {
        var (store, exercice, accords, _) = ThreeSongs();
        store.AddTags([exercice, accords], ["prof"]);
        long method = store.EnsureCollection("Méthode")!.Value;
        store.AddToCollection(method, [accords]);
        var settings = new SettingsStore(Path.Combine(dir, "settings.json"));

        var first = new LibraryViewModel(store, importRoot: ImportRoot) { FilterStore = settings };
        first.ToggleTagCommand.Execute("prof");
        first.SelectedCollection = first.CollectionChoices.Single(c => c.Name == "Méthode");
        Assert.Equal(new[] { "prof" }, settings.Load().Library.Tags);
        Assert.Equal("Méthode", settings.Load().Library.Collection);

        var next = new LibraryViewModel(store, importRoot: ImportRoot) { FilterStore = settings };
        Assert.Equal("Méthode", next.SelectedCollection?.Name);
        Assert.Equal(["1. Accords"], next.Songs.Select(s => s.DisplayTitle));
        Assert.False(next.NoTagChosen);
    }

    [Fact]
    public void TheTagDialog_AddsAndRemovesTags_OnOneSongOrOnTheSongsTicked()
    {
        var (store, _, _, _) = ThreeSongs();
        var vm = new LibraryViewModel(store, importRoot: ImportRoot);

        vm.EditTagsCommand.Execute(vm.Songs.Single(s => s.Title == "Exercice"));
        Assert.True(vm.IsEditingTags);
        Assert.Equal("Étiquettes de « Exercice »", vm.TagsDialogTitle);
        vm.NewTag = " Blues ";
        vm.AddTagCommand.Execute(null);
        Assert.Equal(["Blues"], vm.DialogTags.Select(t => t.Name));
        Assert.Equal("", vm.NewTag);
        vm.CloseTagsCommand.Execute(null);

        vm.StartSelectingCommand.Execute(null);
        vm.CheckPageCommand.Execute(null);
        Assert.Equal("Étiqueter (3)", vm.TagCheckedText);
        vm.TagCheckedCommand.Execute(null);
        Assert.Equal("Étiquettes de 3 morceaux", vm.TagsDialogTitle);
        Assert.Equal("1 sur 3", vm.DialogTags.Single().Note);
        vm.AddTagCommand.Execute("blues"); // the known spelling is kept
        Assert.Equal("", vm.DialogTags.Single().Note);
        vm.RemoveTagCommand.Execute("Blues");
        Assert.Empty(vm.DialogTags);
        vm.CloseTagsCommand.Execute(null);

        Assert.False(vm.IsSelecting);
        Assert.Empty(store.Tags());
    }

    [Fact]
    public void TheCollectionDialog_CreatesOrPicksACollection_ForOneSongOrTheSongsTicked()
    {
        var (store, exercice, accords, notes) = ThreeSongs();
        var vm = new LibraryViewModel(store, importRoot: ImportRoot);

        vm.AddToCollectionCommand.Execute(vm.Songs.Single(s => s.Title == "Notes"));
        Assert.False(vm.HasCollections);
        vm.NewCollection = "Ma méthode";
        vm.CreateCollectionCommand.Execute(null);
        Assert.False(vm.IsChoosingCollection);
        Assert.Equal("« Notes » est rangé dans « Ma méthode », n° 1.", vm.Status);

        vm.StartSelectingCommand.Execute(null);
        vm.CheckPageCommand.Execute(null);
        vm.CollectCheckedCommand.Execute(null);
        Assert.Equal("Ranger 3 morceaux dans un recueil", vm.CollectionDialogTitle);
        vm.PlaceInCommand.Execute(vm.DialogCollections.Single());
        Assert.Equal(3, store.CollectionSongs(store.Collections()[0].Id).Count);
        Assert.Equal(notes, store.CollectionSongs(store.Collections()[0].Id)[0]); // already there: keeps its place
        Assert.False(vm.IsSelecting);
        Assert.Equal(new[] { exercice, accords }.Order(), store.CollectionSongs(store.Collections()[0].Id).Skip(1).Order());
    }

    [Fact]
    public void TheManageDialog_RenamesAndDeletes_AfterASecondClick()
    {
        var (store, exercice, _, _) = ThreeSongs();
        store.AddTags([exercice], ["blues"]);
        long method = store.EnsureCollection("Méthode")!.Value;
        store.AddToCollection(method, [exercice]);
        var vm = new LibraryViewModel(store, importRoot: ImportRoot);

        vm.ManageCommand.Execute(null);
        Assert.Equal(["Méthode", "blues"], vm.ShelfEntries.Select(e => e.Name));
        var tag = vm.ShelfEntries[1];
        tag.Name = "Blues lent";
        vm.RenameShelfCommand.Execute(tag);
        Assert.Equal("Étiquette renommée en « Blues lent ».", vm.Status);
        Assert.Equal(["Blues lent"], store.Library().Single(s => s.Id == exercice).Tags);

        var collection = vm.ShelfEntries[0];
        vm.DeleteShelfCommand.Execute(collection);
        Assert.True(collection.IsArmed);
        Assert.Single(store.Collections()); // the first click only arms it
        vm.DeleteShelfCommand.Execute(collection);
        Assert.Empty(store.Collections());
        Assert.Equal(3, store.Library().Count);
        Assert.Equal(["Blues lent"], vm.ShelfEntries.Select(e => e.Name));
    }

    // --- Export and import ------------------------------------------------------------------------

    [Fact]
    public async Task ACollectionExported_ComesBackInItsOrder_WithItsTags()
    {
        var (mine, exercice, accords, notes) = ThreeSongs("a");
        long method = mine.EnsureCollection("Ma méthode")!.Value;
        mine.AddToCollection(method, [notes, accords, exercice]);
        mine.AddTags([notes], ["prof", "arpèges"]);
        mine.AddTags([accords], ["prof"]);
        string zip = Path.Combine(dir, "recueil.zip");
        string? suggested = null;
        var vm = new LibraryViewModel(mine, importRoot: ImportRoot)
        {
            PickExportPath = name => { suggested = name; return Task.FromResult<string?>(zip); },
        };
        vm.SelectedCollection = vm.CollectionChoices[1];

        await vm.ExportCollectionCommand.ExecuteAsync(null);

        Assert.StartsWith("Ma méthode-", suggested);
        using (var archive = ZipFile.OpenRead(zip))
        using (var reader = new StreamReader(archive.GetEntry(LibraryArchive.ManifestName)!.Open()))
        {
            var manifest = JsonSerializer.Deserialize<ArchiveManifest>(reader.ReadToEnd())!;
            Assert.Equal(2, manifest.Format);
            var collection = Assert.Single(manifest.Collections!);
            Assert.Equal("Ma méthode", collection.Name);
            Assert.Equal([1, 2, 3], collection.Songs.Select(s => s.Position));
            Assert.Equal(["Notes", "Accords", "Exercice"],
                         collection.Songs.Select(p => manifest.Songs.Single(s => s.File == p.File).Title));
            Assert.Equal(["arpèges", "prof"], manifest.Songs.Single(s => s.Title == "Notes").Tags!);
            Assert.Null(manifest.Songs.Single(s => s.Title == "Exercice").Tags);
        }

        var theirs = Store("b");
        var other = new LibraryViewModel(theirs, importRoot: ImportRoot);
        await other.OpenImportAsync(zip);
        other.ConfirmImportCommand.Execute(null);

        Assert.False(other.HasError, other.Status);
        var c = Assert.Single(theirs.Collections());
        Assert.Equal("Ma méthode", c.Name);
        var titles = theirs.Library().ToDictionary(s => s.Id, s => s.Title);
        Assert.Equal(["Notes", "Accords", "Exercice"], theirs.CollectionSongs(c.Id).Select(id => titles[id]));
        Assert.Equal([new TagInfo("arpèges", 1), new TagInfo("prof", 2)], theirs.Tags());
    }

    [Fact]
    public async Task ASongAlreadyThere_LeftUnticked_StillGainsItsTagsAndItsPlace()
    {
        var (mine, exercice, accords, _) = ThreeSongs("a");
        long method = mine.EnsureCollection("Méthode")!.Value;
        mine.AddToCollection(method, [exercice, accords]);
        mine.AddTags([accords], ["prof"]);
        string zip = Path.Combine(dir, "deux.zip");
        var vm = new LibraryViewModel(mine, importRoot: ImportRoot) { PickExportPath = _ => Task.FromResult<string?>(zip) };
        vm.SelectedCollection = vm.CollectionChoices[1];
        await vm.ExportCollectionCommand.ExecuteAsync(null);

        // Their library already has « Accords », and a « Méthode » collection holding another song first.
        var theirs = Store("b");
        string theirAccords = theirs.Add(UserFile("accords.tex", "leurs-accords.tex"), "Accords", "");
        long theirId = theirs.LibrarySongId(theirAccords)!.Value;
        long first = theirs.LibrarySongId(theirs.Add(UserFile("notes-simples.tex", "a-moi.tex"), "À moi", ""))!.Value;
        long theirMethod = theirs.EnsureCollection("MÉTHODE")!.Value;
        theirs.AddToCollection(theirMethod, [first]);

        var other = new LibraryViewModel(theirs, importRoot: ImportRoot);
        await other.OpenImportAsync(zip);
        var already = other.ImportCandidates.Single(c => c.Title == "Accords");
        Assert.True(already.AlreadyThere);
        Assert.False(already.IsChecked);
        Assert.Equal(theirId, already.ExistingId);
        other.ConfirmImportCommand.Execute(null);

        Assert.Equal(["prof"], theirs.Library().Single(s => s.Id == theirId).Tags);
        var titles = theirs.Library().ToDictionary(s => s.Id, s => s.Title);
        // The zip's order (Exercice 1, Accords 2) goes into the existing collection, kept under its own name.
        Assert.Equal("MÉTHODE", Assert.Single(theirs.Collections()).Name);
        Assert.Equal(["Exercice", "Accords", "À moi"], theirs.CollectionSongs(theirMethod).Select(id => titles[id]));
        Assert.Equal(3, theirs.Library().Count);
    }

    [Fact]
    public async Task AZipOfFormat1_StillReads_WithoutTagsNorCollections()
    {
        string zip = Path.Combine(dir, "format1.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            archive.CreateEntryFromFile(Assets.Tab("exemple.tex"), "morceaux/Exercice.tex");
            using var writer = new StreamWriter(archive.CreateEntry(LibraryArchive.ManifestName).Open());
            writer.Write("""{ "format": 1, "app": "Guitar Teacher", "version": "0.22.0", "songs": [ { "file": "morceaux/Exercice.tex", "title": "Exercice", "artist": "Le prof" } ] }""");
        }
        var store = Store();
        var vm = new LibraryViewModel(store, importRoot: ImportRoot);

        await vm.OpenImportAsync(zip);
        var candidate = Assert.Single(vm.ImportCandidates);
        Assert.Empty(candidate.Entry.Tags);
        Assert.Empty(candidate.Entry.Places);
        vm.ConfirmImportCommand.Execute(null);

        Assert.Equal(("Exercice", "Le prof"), (store.Library()[0].Title, store.Library()[0].Artist));
        Assert.Empty(store.Tags());
        Assert.Empty(store.Collections());
    }

    // --- MCP --------------------------------------------------------------------------------------

    [Fact]
    public async Task Mcp_ListsTheLibrary_TagsASong_AndOrdersACollection()
    {
        var (store, exercice, accords, notes) = ThreeSongs();
        int refreshed = 0;
        var tools = new LibraryTools(store, store, new InlineUi(), () => refreshed++);

        var listing = await tools.ListLibrary();
        Assert.Equal(3, listing.Songs.Count);

        Assert.Equal("« Exercice » : blues, Prof.", await tools.SetSongTags(exercice, ["Prof", "blues", "prof"]));
        Assert.Equal("« Méthode » : 3 morceau(x), dans l'ordre donné.", await tools.SetCollection("Méthode", [notes, exercice, accords]));
        Assert.Equal(2, refreshed);

        listing = await tools.ListLibrary();
        Assert.Equal(["Méthode (n° 2)"], listing.Songs.Single(s => s.Id == exercice).Collections);
        Assert.Equal([notes, exercice, accords], Assert.Single(listing.Collections).Songs);
        await Assert.ThrowsAsync<ModelContextProtocol.McpException>(() => tools.SetSongTags(999, ["x"]));
    }

    [Fact]
    public async Task Mcp_AddToLibrary_PutsTheSongInItsCollectionAtItsPlace_WithItsTags()
    {
        string folder = Path.Combine(dir, "editeur");
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "exemple.tex");
        File.Copy(Assets.Tab("exemple.tex"), path);
        var (store, exercice, accords, _) = ThreeSongs();
        long method = store.EnsureCollection("Ma méthode")!.Value;
        store.AddToCollection(method, [exercice, accords]);
        var editor = new ImportViewModel(() => null, checkDelay: TimeSpan.Zero, newTabDirectory: folder);
        await editor.OpenDraftAsync(path);
        editor.PlayRequested += p => store.Add(p, "Exercice de démonstration", ""); // as the song screen does
        int refreshed = 0;
        var tools = new TabTools(editor, new InlineUi()) { Shelves = store, LibraryChanged = () => refreshed++ };

        string answer = await tools.AddToLibrary(tags: ["prof"], collection: "ma méthode", position: 2);

        Assert.Contains("Rangé dans « Ma méthode », n° 2.", answer);
        Assert.Contains("Étiquettes : prof.", answer);
        long added = store.LibrarySongId(path)!.Value;
        Assert.Equal([exercice, added, accords], store.CollectionSongs(method));
        Assert.Equal(["prof"], store.Library().Single(s => s.Id == added).Tags);
        Assert.Equal(1, refreshed);
    }

    [Fact]
    public async Task Mcp_OverHttp_TheClientListsTagsOrdersAndAdds()
    {
        string folder = Path.Combine(dir, "editeur");
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "exemple.tex");
        File.Copy(Assets.Tab("exemple.tex"), path);
        var (store, exercice, accords, notes) = ThreeSongs();
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        var editor = new ImportViewModel(() => null, checkDelay: TimeSpan.Zero, newTabDirectory: folder);
        await editor.OpenDraftAsync(path);
        editor.PlayRequested += p => store.Add(p, "Exercice de démonstration", "");
        await using var host = await McpServerHost.StartAsync(port, new TabTools(editor, new InlineUi()) { Shelves = store },
                                                              library: new LibraryTools(store, store, new InlineUi()));
        await using var client = await McpClient.CreateAsync(new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(host.Address),
            TransportMode = HttpTransportMode.StreamableHttp,
        }));
        async Task<string> Call(string tool, Dictionary<string, object?> arguments)
        {
            var result = await client.CallToolAsync(tool, arguments);
            string text = string.Join("", result.Content.OfType<TextContentBlock>().Select(c => c.Text));
            Assert.True(result.IsError is null or false, text);
            return text;
        }

        var names = (await client.ListToolsAsync()).Select(t => t.Name).ToHashSet();
        Assert.Superset(new HashSet<string> { "list_library", "set_song_tags", "set_collection", "add_to_library" }, names);

        Assert.Contains("blues", await Call("set_song_tags", new() { ["song_id"] = exercice, ["tags"] = new[] { "blues" } }));
        Assert.Equal(["blues"], store.Library().Single(s => s.Id == exercice).Tags);

        await Call("set_collection", new() { ["name"] = "Ma méthode", ["song_ids"] = new[] { notes, accords } });
        long method = Assert.Single(store.Collections()).Id;
        Assert.Equal([notes, accords], store.CollectionSongs(method));

        string listing = await Call("list_library", new());
        Assert.Contains("Ma méthode", listing);
        Assert.Contains("blues", listing);

        string answer = await Call("add_to_library", new() { ["tags"] = new[] { "prof" }, ["collection"] = "ma méthode", ["position"] = 2 });
        Assert.Contains("Rangé dans « Ma méthode », n° 2.", answer);
        long added = store.LibrarySongId(path)!.Value;
        Assert.Equal([notes, added, accords], store.CollectionSongs(method));
        Assert.Equal(["prof"], store.Library().Single(s => s.Id == added).Tags);
    }
}
