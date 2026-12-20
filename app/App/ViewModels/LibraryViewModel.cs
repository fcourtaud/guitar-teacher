using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.Core.History;
using GuitarTeacher.Core.Songs;
using Microsoft.Data.Sqlite;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.App.ViewModels;

/// <summary>The groups of the library, shown as pills above its cards (lot 19).</summary>
public enum LibraryShelf { All, Working, NotPlayed }

/// <summary>
/// The song library, kept in the local database: the songs added, how they were played, and the way
/// to open one. Songs join it when they are opened from a file, imported from a PDF, or added here.
/// Lot 19: a card to resume the last song played, pills to filter, a grid of cards shown page by page.
/// </summary>
public partial class LibraryViewModel : ViewModelBase
{
    private static CultureInfo French => CultureInfo.CurrentCulture;

    /// <summary>A song is « maîtrisé » from this best score on (its bar turns green).</summary>
    public const double MasteredScore = 85;

    /// <summary>How many of the last sessions the resume card draws.</summary>
    public const int TrendSessions = 8;

    private readonly ISongLibrary? library;
    private readonly IHistory? history;
    private IReadOnlyList<LibrarySong> all = [];
    private (string Path, int? From, int? To)? resume;

    /// <summary>Lot 23: where imported songs are copied, one dated folder per import.</summary>
    private readonly string importRoot;

    public LibraryViewModel(ISongLibrary? library, IHistory? history = null, string? importRoot = null)
    {
        this.library = library;
        this.history = history ?? library as IHistory;
        shelves = library as ILibraryShelves;
        this.importRoot = importRoot ?? Path.Combine(Core.Settings.AppDataFolder.Root, "partitions", "importes");
        Refresh();
    }

    /// <summary>Parameterless constructor for the XAML previewer.</summary>
    public LibraryViewModel() : this(null) { }

    /// <summary>A song of the library, as its card shows it.</summary>
    public sealed record LibraryLine(long Id, string Title, string Artist, string Format, string Added, string Sessions,
                                     string Best, string LastPlayed, string FileName)
    {
        public string Tag { get; init; } = "";
        public bool IsPlayed { get; init; }
        public bool IsMastered { get; init; }
        public bool IsNew => !IsPlayed;
        public string ProgressLabel => IsPlayed ? Ui.LibraryVm_MeilleureSeance : Ui.LibraryVm_PasEncoreJoue;

        /// <summary>The best score, 0 to 1, for the card's bar.</summary>
        public double BestFraction { get; init; }

        public string Meta { get; init; } = "";
        public string Action => IsPlayed ? Ui.LibraryVm_Jouer : Ui.LibraryVm_Commencer;

        /// <summary>The details the card does not show: file, format, date added.</summary>
        public string Details => $"{FileName} · {Format}" + (Added.Length > 0 ? Lang.F(Ui.LibraryVm_Ajoute, Added) : "")
                                 + (TagsText.Length > 0 ? "\n" + TagsText : "");

        /// <summary>Lot 25: its tags, « blues · prof ».</summary>
        public string TagsText { get; init; } = "";

        public bool HasTags => TagsText.Length > 0;

        /// <summary>« · blues · prof » after the artist on the card, or "".</summary>
        public string TagsSuffix => HasTags ? " · " + TagsText : "";

        /// <summary>Lot 25: its number in the collection shown (« 7 »), or "".</summary>
        public string Number { get; init; } = "";

        /// <summary>The collection shown holds it: the menu offers to move it and take it out.</summary>
        public bool InCollection => Number.Length > 0;

        /// <summary>« 7. Valse lente » in a collection, the title alone otherwise.</summary>
        public string DisplayTitle => InCollection ? $"{Number}. {Title}" : Title;

        /// <summary>Lot 23: its box in the « Sélectionner » mode.</summary>
        public SelectionMark Mark { get; init; } = new(0, _ => { });

        /// <summary>Sessions recorded on it (for the delete confirmation).</summary>
        public int SessionCount { get; init; }
    }

    /// <summary>Lot 23: the checked state of a card, kept by id across pages and refreshes.</summary>
    public sealed partial class SelectionMark(long id, Action<SelectionMark> changed) : ObservableObject
    {
        public long Id { get; } = id;

        [ObservableProperty] private bool isChecked;

        partial void OnIsCheckedChanged(bool value) => changed(this);
    }

    /// <summary>A filter pill: its name, how many songs it holds, whether it is the chosen one.</summary>
    public sealed record ShelfChip(LibraryShelf Shelf, string Label, int Count, bool IsSelected);

    /// <summary>One of the last sessions in the resume card's small chart.</summary>
    public sealed record TrendBar(string Value, double Fraction, bool IsLast)
    {
        /// <summary>Height of its bar in the chart, in pixels.</summary>
        public double Height => 4 + Fraction * 64;
    }

    /// <summary>Every song that matches the search and the pill (all pages).</summary>
    public ObservableCollection<LibraryLine> Songs { get; } = [];

    /// <summary>The cards of the page shown.</summary>
    public Pager<LibraryLine> Pages { get; } = new();

    public ObservableCollection<ShelfChip> Shelves { get; } = [];

    /// <summary>Raised with the path of the song to open in the song screen.</summary>
    public event Action<string>? PlayRequested;

    /// <summary>Raised to play a song full screen where its last session left off (path, loop bars if any).</summary>
    public event Action<string, int?, int?>? ContinueRequested;

    [ObservableProperty] private LibraryLine? selectedSong;

    /// <summary>Filters on the title, the artist or the file name.</summary>
    [ObservableProperty] private string filter = "";

    [ObservableProperty] private LibraryShelf shelf = LibraryShelf.All;

    [ObservableProperty] private string countText = "";
    [ObservableProperty] private string status = "";
    [ObservableProperty] private bool hasError;
    [ObservableProperty] private bool isEmpty = true;

    /// <summary>The search or the pill leaves no song (the library itself is not empty).</summary>
    [ObservableProperty] private bool noMatch;

    // --- Resume card --------------------------------------------------------------------------------

    [ObservableProperty] private bool hasResume;
    [ObservableProperty] private string resumeTitle = "";
    [ObservableProperty] private string resumeDetail = "";
    [ObservableProperty] private string continueText = Ui.LibraryVm_Continuer;
    [ObservableProperty] private string trendTitle = "";
    [ObservableProperty] private string trendCaption = "";

    /// <summary>The passages that resist on that song (« Mesure 9 · 10 fautes, surtout hors du temps »).</summary>
    public ObservableCollection<string> ResumeBars { get; } = [];

    public ObservableCollection<TrendBar> Trend { get; } = [];

    partial void OnFilterChanged(string value) => Show();

    partial void OnShelfChanged(LibraryShelf value) => Show();

    [RelayCommand]
    private void PickShelf(LibraryShelf value) => Shelf = value;

    [RelayCommand]
    public void Refresh()
    {
        try
        {
            all = library?.Library() ?? [];
            LoadShelves();
        }
        catch (SqliteException ex)
        {
            all = [];
            SetStatus(Lang.F(Ui.LibraryVm_BibliothequeIllisible, ex.Message), error: true);
        }
        Show(keepPage: true);
        ShowResume();
    }

    public static bool IsOnShelf(LibrarySong song, LibraryShelf shelf) => shelf switch
    {
        LibraryShelf.Working => song.Sessions > 0,
        LibraryShelf.NotPlayed => song.Sessions == 0,
        _ => true,
    };

    private void Show(bool keepPage = false)
    {
        long? selected = SelectedSong?.Id;
        string term = Filter.Trim();
        // Lot 25: the collection shown (in its order), the search (tags too), then the tags chosen.
        var matching = InScope().Where(s => term.Length == 0 || Contains(s.Title, term) || Contains(s.Artist, term)
                                            || Contains(s.FileName, term) || s.Tags.Any(t => Contains(t, term)))
                                .ToList();
        ShowTagChips(matching);
        matching = matching.Where(HasChosenTags).ToList();

        Shelves.Clear();
        foreach (var (shelf, label) in new[] { (LibraryShelf.All, Ui.LibraryVm_Tous), (LibraryShelf.Working, Ui.LibraryVm_Travail), (LibraryShelf.NotPlayed, Ui.LibraryVm_PasEncoreJoues) })
            Shelves.Add(new ShelfChip(shelf, label, matching.Count(s => IsOnShelf(s, shelf)), shelf == Shelf));

        Songs.Clear();
        foreach (var s in matching.Where(s => IsOnShelf(s, Shelf)))
        {
            var mark = new SelectionMark(s.Id, OnMarkChanged) { IsChecked = checkedIds.Contains(s.Id) };
            Songs.Add(Line(s) with { Mark = mark, SessionCount = s.Sessions, Number = NumberOf(s.Id) });
        }
        Pages.SetItems(Songs.ToList(), keepPage);

        IsEmpty = all.Count == 0;
        NoMatch = !IsEmpty && Songs.Count == 0 && !IsCollectionEmpty;
        ShowCollectionText();
        CountText = all.Count switch
        {
            0 => Ui.LibraryVm_AucunMorceau,
            1 => Ui.LibraryVm_UnMorceau,
            _ => Songs.Count == all.Count ? Lang.F(Ui.LibraryVm_NMorceaux, all.Count) : Lang.F(Ui.LibraryVm_NSurMorceaux, Songs.Count, all.Count),
        };
        SelectedSong = Songs.FirstOrDefault(l => l.Id == selected);
    }

    private static LibraryLine Line(LibrarySong s)
    {
        bool played = s.Sessions > 0;
        bool mastered = played && s.BestScore >= MasteredScore;
        string added = s.AddedAt == DateTime.MinValue ? "" : s.AddedAt.ToString("d", French);
        return new LibraryLine(
            s.Id, s.Title, s.Artist, s.Format.ToUpperInvariant(), added,
            played ? s.Sessions.ToString(French) : "—",
            played ? string.Create(French, $"{s.BestScore:0} %") : "—",
            s.LastPlayed is { } last ? last.ToString("g", French) : Ui.LibraryVm_JamaisJoue,
            s.FileName)
        {
            Tag = !played ? Ui.LibraryVm_Nouveau : mastered ? Ui.LibraryVm_Maitrise : Ui.LibraryVm_Travail,
            IsPlayed = played,
            IsMastered = mastered,
            BestFraction = played ? Math.Clamp(s.BestScore / 100.0, 0, 1) : 0,
            TagsText = string.Join(" · ", s.Tags),
            Meta = played
                ? HistoryViewModel.SessionCount(s.Sessions) + (s.LastPlayed is { } l ? $" · {ShortDate(l)}" : "")
                : added.Length > 0 ? Lang.F(Ui.LibraryVm_Ajoute2, ShortDate(s.AddedAt)) : Ui.LibraryVm_JamaisJoue2,
        };
    }

    /// <summary>« 13 déc. ».</summary>
    public static string ShortDate(DateTime date) => date.ToString(Ui.Format_DateCourte, French);

    /// <summary>The resume card: the song played last, where it stopped, what resists, the last scores.</summary>
    private void ShowResume()
    {
        resume = null;
        ResumeBars.Clear();
        Trend.Clear();
        var last = all.Where(s => s.LastPlayed is not null).MaxBy(s => s.LastPlayed);
        IReadOnlyList<SessionRecord> sessions = [];
        if (last is not null && history is not null)
        {
            try
            {
                sessions = history.Sessions(last.Id);
                foreach (var missed in history.MostMissedBars(last.Id, 2))
                    ResumeBars.Add(Lang.F(Ui.LibraryVm_MesureDescr, missed.Bar, Progress.Describe(missed)));
            }
            catch (SqliteException)
            {
                sessions = [];
            }
        }
        HasResume = last is not null && sessions.Count > 0;
        if (!HasResume || last is null)
            return;

        var session = sessions[^1];
        ResumeTitle = last.Title;
        string where = session.LoopFromBar is { } from && session.LoopToBar is { } to
            ? from == to ? Lang.F(Ui.LibraryVm_BoucleMesure, from) : Lang.F(Ui.LibraryVm_BoucleMesures, from, to)
            : session.LastBar is { } bar ? Lang.F(Ui.LibraryVm_ArreteeMesure, bar) : "";
        ResumeDetail = (last.Artist.Length > 0 ? last.Artist + " · " : "")
                     + Lang.F(Ui.LibraryVm_DerniereSeance, ShortDate(session.StartedAt), where);
        ContinueText = session.LoopFromBar is { } a && session.LoopToBar is { } b
            ? a == b ? Lang.F(Ui.LibraryVm_ContinuerMesure, a) : Lang.F(Ui.LibraryVm_ContinuerMesures, a, b)
            : Ui.LibraryVm_Continuer;

        var recent = sessions.TakeLast(TrendSessions).ToList();
        TrendTitle = recent.Count == 1 ? Ui.LibraryVm_TaDerniereSeance : Lang.F(Ui.LibraryVm_TesDernieresSeances, recent.Count);
        for (int i = 0; i < recent.Count; i++)
            Trend.Add(new TrendBar(recent[i].Score.ToString("0", French), Math.Clamp(recent[i].Score / 100.0, 0, 1), i == recent.Count - 1));
        TrendCaption = Progress.TrendCaption(recent);
        resume = (library?.PathOf(last.Id) ?? "", session.LoopFromBar, session.LoopToBar);
    }

    private static bool Contains(string text, string term) =>
        text.Contains(term, StringComparison.CurrentCultureIgnoreCase);

    /// <summary>Plays the song of the resume card full screen, on the loop of its last session.</summary>
    [RelayCommand]
    private void Continue()
    {
        if (resume is not { } r)
            return;
        if (r.Path.Length == 0)
        {
            SetStatus(Lang.F(Ui.LibraryVm_NPlusFichierDansBibliotheque, ResumeTitle), error: true);
            return;
        }
        SetStatus("");
        ContinueRequested?.Invoke(r.Path, r.From, r.To);
    }

    /// <summary>Opens the song of the resume card, without playing.</summary>
    [RelayCommand]
    private void OpenResume()
    {
        if (resume is { Path.Length: > 0 } r)
            PlayRequested?.Invoke(r.Path);
    }

    /// <summary>Opens a library song in the song screen (in the « Sélectionner » mode, ticks it instead).</summary>
    [RelayCommand]
    private void Play(LibraryLine? line)
    {
        if ((line ?? SelectedSong) is not { } song || library is null)
            return;
        if (IsSelecting)
        {
            song.Mark.IsChecked = !song.Mark.IsChecked;
            return;
        }
        if (library.PathOf(song.Id) is { } path)
        {
            SetStatus("");
            PlayRequested?.Invoke(path);
        }
        else
        {
            SetStatus(Lang.F(Ui.LibraryVm_NPlusFichierDansBibliotheque, song.Title), error: true);
        }
    }

    /// <summary>Adds a song file chosen by the user; returns false (with a message) when it cannot be read.</summary>
    public bool AddFile(string path)
    {
        if (library is null)
            return false;
        try
        {
            var song = SongLoader.Load(path);
            library.Add(path, song.Title, song.Artist);
            SetStatus(Lang.F(Ui.LibraryVm_EstAjouteBibliotheque, song.Title));
            Refresh();
            return true;
        }
        catch (Exception ex) when (ex is SongLoadException or IOException or UnauthorizedAccessException or SqliteException)
        {
            SetStatus(Lang.F(Ui.LibraryVm_AjoutImpossible, ex.Message), error: true);
            return false;
        }
    }

    [RelayCommand]
    private void ClearStatus() => SetStatus("");

    internal void SetStatus(string message, bool error = false)
    {
        Status = message;
        HasError = error;
    }
}
