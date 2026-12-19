using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Evaluation;
using GuitarTeacher.Core.History;
using Microsoft.Data.Sqlite;

namespace GuitarTeacher.Tests;

/// <summary>Lot 19: the library redrawn from the mockup (resume card, filter pills, cards page by page).</summary>
public sealed class LibraryScreenTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "gt-tests-" + Guid.NewGuid().ToString("N"));
    private string DbPath => Path.Combine(dir, "history.db");

    public LibraryScreenTests() => Directory.CreateDirectory(dir);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }

    private string UserFile(string name)
    {
        string path = Path.Combine(dir, "mes-morceaux", name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.Copy(Assets.Tab("exemple.tex"), path, overwrite: true);
        return path;
    }

    private static SessionRecord Session(DateTime at, double score, int tempo = 80, (int, int)? loop = null, int? lastBar = null,
                                         params FaultRecord[] faults) => new()
    {
        StartedAt = at, DurationSeconds = 120, TempoPercent = tempo, Score = score, Correct = 10,
        LoopFromBar = loop?.Item1, LoopToBar = loop?.Item2, LastBar = lastBar, Faults = faults,
    };

    private static FaultRecord Fault(int barIndex, FaultKind kind) => new(1, barIndex, kind, 0, -1, 0);

    private (HistoryStore Store, long Played, long Mastered, long New) ThreeSongs()
    {
        var store = new HistoryStore(DbPath);
        store.Add(UserFile("a.tex"), "Gamme de La", "Prof");
        store.Add(UserFile("b.tex"), "Arpèges", "Autre");
        store.Add(UserFile("c.tex"), "Pas encore", "");
        var ids = store.Library().ToDictionary(s => s.Title, s => s.Id);
        return (store, ids["Gamme de La"], ids["Arpèges"], ids["Pas encore"]);
    }

    [Fact]
    public void Pills_CountTheSongs_AndFilterTheCards()
    {
        var (store, played, mastered, _) = ThreeSongs();
        store.SaveSession(played, Session(new DateTime(2026, 12, 10, 18, 0, 0), 60));
        store.SaveSession(mastered, Session(new DateTime(2026, 12, 11, 18, 0, 0), 92));
        var vm = new LibraryViewModel(store);

        Assert.Equal(["Tous 3", "En travail 2", "Pas encore joués 1"], vm.Shelves.Select(c => $"{c.Label} {c.Count}"));
        Assert.True(vm.Shelves[0].IsSelected);

        vm.PickShelfCommand.Execute(LibraryShelf.NotPlayed);
        var line = Assert.Single(vm.Songs);
        Assert.Equal("Pas encore", line.Title);
        Assert.Equal("Nouveau", line.Tag);
        Assert.Equal("Commencer", line.Action);
        Assert.True(vm.Shelves[2].IsSelected);

        vm.PickShelfCommand.Execute(LibraryShelf.Working);
        Assert.Equal(["Arpèges", "Gamme de La"], vm.Songs.Select(s => s.Title));
        Assert.Equal("Maîtrisé", vm.Songs[0].Tag); // 92 % ≥ 85 %
        Assert.True(vm.Songs[0].IsMastered);
        Assert.Equal("En travail", vm.Songs[1].Tag);
        Assert.Equal(0.6, vm.Songs[1].BestFraction, precision: 3);
        Assert.Equal("1 séance · 10 déc.", vm.Songs[1].Meta);

        // The search narrows the counts of the pills too.
        vm.Filter = "gamme";
        Assert.Equal(["Tous 1", "En travail 1", "Pas encore joués 0"], vm.Shelves.Select(c => $"{c.Label} {c.Count}"));
        vm.PickShelfCommand.Execute(LibraryShelf.NotPlayed);
        Assert.True(vm.NoMatch);
        Assert.False(vm.IsEmpty);
    }

    [Fact]
    public void Cards_AreShownPageByPage_AndANewFilterGoesBackToTheFirstPage()
    {
        var store = new HistoryStore(DbPath);
        for (int i = 0; i < 7; i++)
            store.Add(UserFile($"m{i}.tex"), $"Morceau {i}", "");
        var vm = new LibraryViewModel(store);
        vm.Pages.PageSize = 3;

        Assert.Equal(3, vm.Pages.PageCount);
        Assert.Equal("1 / 3", vm.Pages.PageText);
        Assert.True(vm.Pages.HasPages);
        Assert.Equal(3, vm.Pages.Items.Count);
        Assert.False(vm.Pages.PreviousCommand.CanExecute(null));

        vm.Pages.NextCommand.Execute(null);
        vm.Pages.NextCommand.Execute(null);
        Assert.Equal("3 / 3", vm.Pages.PageText);
        Assert.Single(vm.Pages.Items); // 7 = 3 + 3 + 1
        Assert.False(vm.Pages.NextCommand.CanExecute(null));

        vm.Filter = "Morceau";
        Assert.Equal("1 / 3", vm.Pages.PageText);

        // A bigger page: the page shown stays within the pages.
        vm.Pages.NextCommand.Execute(null);
        vm.Pages.PageSize = 8;
        Assert.Equal("1 / 1", vm.Pages.PageText);
        Assert.False(vm.Pages.HasPages);
        Assert.Equal(7, vm.Pages.Items.Count);
    }

    [Fact]
    public void ResumeCard_ShowsTheLastSongPlayed_WhereItStopped_AndItsLastScores()
    {
        var (store, played, mastered, _) = ThreeSongs();
        store.SaveSession(mastered, Session(new DateTime(2026, 12, 1, 18, 0, 0), 70));
        for (int i = 0; i < 9; i++)
            store.SaveSession(played, Session(new DateTime(2026, 12, 2 + i, 18, 0, 0), 50 + i * 3, lastBar: i == 8 ? 3 : null,
                                              faults: [Fault(1, FaultKind.Missed), Fault(1, FaultKind.IncompleteChord), Fault(1, FaultKind.Missed),
                                                       Fault(8, FaultKind.Late)]));
        var vm = new LibraryViewModel(store);

        Assert.True(vm.HasResume);
        Assert.Equal("Gamme de La", vm.ResumeTitle);
        Assert.Equal("Prof · dernière séance le 10 déc., arrêtée mesure 3", vm.ResumeDetail);
        Assert.Equal("Continuer", vm.ContinueText);
        // Bar 2 (index 1): 27 faults over 9 sessions, mostly forgotten notes; then bar 9.
        Assert.Equal(["Mesure 2 · 27 fautes, surtout des notes oubliées", "Mesure 9 · 9 fautes, surtout hors du temps"], vm.ResumeBars);
        Assert.Equal("Tes 8 dernières séances", vm.TrendTitle);
        Assert.Equal(8, vm.Trend.Count);
        Assert.Equal("53", vm.Trend[0].Value);
        Assert.True(vm.Trend[^1].IsLast);
        Assert.Equal("De 53 % à 74 % en 8 séances, au tempo 80 %.", vm.TrendCaption);

        (string Path, int? From, int? To)? asked = null;
        vm.ContinueRequested += (path, from, to) => asked = (path, from, to);
        vm.ContinueCommand.Execute(null);
        Assert.Equal((store.PathOf(played)!, (int?)null, (int?)null), asked);
    }

    [Fact]
    public void ResumeCard_ContinuesTheLoopOfTheLastSession_AndSaysNothingOfAStopNotRecorded()
    {
        var (store, played, _, _) = ThreeSongs();
        store.SaveSession(played, Session(new DateTime(2026, 12, 13, 16, 5, 0), 74, loop: (1, 4)));
        var vm = new LibraryViewModel(store);

        Assert.Equal("Prof · dernière séance le 13 déc., en boucle sur les mesures 1 à 4", vm.ResumeDetail);
        Assert.Equal("Continuer, mesures 1 à 4", vm.ContinueText);
        Assert.Equal("Ta dernière séance", vm.TrendTitle);
        Assert.Equal("Une seule séance pour l'instant : 74 %, au tempo 80 %.", vm.TrendCaption);
        Assert.Empty(vm.ResumeBars);

        int? from = null, to = null;
        vm.ContinueRequested += (_, f, t) => (from, to) = (f, t);
        vm.ContinueCommand.Execute(null);
        Assert.Equal((1, 4), (from, to));

        // A session of an old database (no last bar, no loop): nothing is said of where it stopped.
        store.SaveSession(played, Session(new DateTime(2026, 12, 14, 16, 5, 0), 80));
        vm.Refresh();
        Assert.Equal("Prof · dernière séance le 14 déc.", vm.ResumeDetail);
    }

    [Fact]
    public void ResumeCard_IsHiddenWithoutAnySession()
    {
        var (store, _, _, _) = ThreeSongs();
        var vm = new LibraryViewModel(store);
        Assert.False(vm.HasResume);
        Assert.Empty(vm.Trend);
    }

    [Fact]
    public void Continue_OpensTheSongOnItsLoop_AndPlaysFullScreen()
    {
        var main = new MainWindowViewModel();
        main.PlayFrom(Assets.Tab("exemple.tex"), 2, 99, play: false);

        Assert.True(main.IsSongScreen);
        Assert.True(main.Song.LoopEnabled);
        Assert.Equal(2, main.Song.LoopFromBar);
        Assert.Equal(main.Song.BarCount, main.Song.LoopToBar); // clamped to the song

        main.SelectScreenCommand.Execute("5");
        main.PlayFrom(Assets.Tab("exemple.tex"), null, null);
        Assert.True(main.IsSongScreen);
        Assert.True(main.Song.IsFullScreen);
    }
}
