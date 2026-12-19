using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.Core.History;
using GuitarTeacher.Core.Songs;
using Microsoft.Data.Sqlite;

namespace GuitarTeacher.App.ViewModels;

/// <summary>
/// The song library, kept in the local database: the songs added, how they were played, and the way
/// to open one. Songs join it when they are opened from a file, imported from a PDF, or added here.
/// </summary>
public partial class LibraryViewModel : ViewModelBase
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");
    private readonly ISongLibrary? library;
    private IReadOnlyList<LibrarySong> all = [];

    public LibraryViewModel(ISongLibrary? library)
    {
        this.library = library;
        Refresh();
    }

    /// <summary>Parameterless constructor for the XAML previewer.</summary>
    public LibraryViewModel() : this(null) { }

    public sealed record LibraryLine(long Id, string Title, string Artist, string Format, string Added, string Sessions,
                                     string Best, string LastPlayed, string FileName);

    public ObservableCollection<LibraryLine> Songs { get; } = [];

    /// <summary>Raised with the path of the song to open in the song screen.</summary>
    public event Action<string>? PlayRequested;

    [ObservableProperty] private LibraryLine? selectedSong;

    /// <summary>Filters on the title, the artist or the file name.</summary>
    [ObservableProperty] private string filter = "";

    [ObservableProperty] private string countText = "";
    [ObservableProperty] private string status = "";
    [ObservableProperty] private bool hasError;
    [ObservableProperty] private bool isEmpty = true;

    partial void OnFilterChanged(string value) => Show();

    [RelayCommand]
    public void Refresh()
    {
        try
        {
            all = library?.Library() ?? [];
        }
        catch (SqliteException ex)
        {
            all = [];
            SetStatus($"Bibliothèque illisible : {ex.Message}", error: true);
        }
        Show();
    }

    private void Show()
    {
        long? selected = SelectedSong?.Id;
        Songs.Clear();
        string term = Filter.Trim();
        foreach (var s in all)
        {
            if (term.Length > 0 && !(Contains(s.Title, term) || Contains(s.Artist, term) || Contains(s.FileName, term)))
                continue;
            Songs.Add(new LibraryLine(
                s.Id, s.Title, s.Artist, s.Format.ToUpperInvariant(),
                s.AddedAt == DateTime.MinValue ? "" : s.AddedAt.ToString("dd/MM/yyyy", French),
                s.Sessions == 0 ? "—" : s.Sessions.ToString(French),
                s.Sessions == 0 ? "—" : string.Create(French, $"{s.BestScore:0} %"),
                s.LastPlayed is { } last ? last.ToString("dd/MM/yyyy HH:mm", French) : "jamais joué",
                s.FileName));
        }
        IsEmpty = all.Count == 0;
        CountText = all.Count switch
        {
            0 => "aucun morceau",
            1 => "1 morceau",
            _ => Songs.Count == all.Count ? $"{all.Count} morceaux" : $"{Songs.Count} sur {all.Count} morceaux",
        };
        SelectedSong = Songs.FirstOrDefault(l => l.Id == selected);
    }

    private static bool Contains(string text, string term) =>
        text.Contains(term, StringComparison.CurrentCultureIgnoreCase);

    /// <summary>Opens a library song in the song screen.</summary>
    [RelayCommand]
    private void Play(LibraryLine? line)
    {
        if ((line ?? SelectedSong) is not { } song || library is null)
            return;
        if (library.PathOf(song.Id) is { } path)
        {
            SetStatus("");
            PlayRequested?.Invoke(path);
        }
        else
        {
            SetStatus($"« {song.Title} » n'a plus de fichier dans la bibliothèque : l'ajouter à nouveau.", error: true);
        }
    }

    /// <summary>Takes a song out of the library (its history and its file stay in the database).</summary>
    [RelayCommand]
    private void Remove(LibraryLine? line)
    {
        if (line is null || library is null)
            return;
        library.Remove(line.Id);
        SetStatus($"« {line.Title} » est retiré de la bibliothèque. Son historique est gardé ; l'ajouter à nouveau le remet.");
        Refresh();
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
            SetStatus($"« {song.Title} » est ajouté à la bibliothèque.");
            Refresh();
            return true;
        }
        catch (Exception ex) when (ex is SongLoadException or IOException or UnauthorizedAccessException or SqliteException)
        {
            SetStatus($"Ajout impossible : {ex.Message}", error: true);
            return false;
        }
    }

    private void SetStatus(string message, bool error = false)
    {
        Status = message;
        HasError = error;
    }
}
