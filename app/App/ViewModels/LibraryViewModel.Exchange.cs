using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.App.Resources;
using GuitarTeacher.App.Services;
using GuitarTeacher.Core.Editing;
using GuitarTeacher.Core.History;
using GuitarTeacher.Core.Songs;
using Microsoft.Data.Sqlite;

namespace GuitarTeacher.App.ViewModels;

/// <summary>A song of a zip being imported, with its box (lot 23).</summary>
public sealed partial class ImportCandidate(ArchiveEntry entry, bool alreadyThere, Action changed, long? existingId = null) : ObservableObject
{
    public ArchiveEntry Entry { get; } = entry;

    /// <summary>Lot 25: the library song it matches, which gains its tags and places when it is not imported again.</summary>
    public long? ExistingId { get; } = existingId;
    public string Title => Entry.Title;
    public string Artist => Entry.Artist;

    /// <summary>« GP5 · standard ».</summary>
    public string Details => Entry.Tuning.Length > 0 ? $"{Entry.Format} · {Tunings.Display(Entry.Tuning)}" : Entry.Format;

    public bool AlreadyThere { get; } = alreadyThere;

    /// <summary>An unreadable file cannot be ticked.</summary>
    public bool CanImport => Entry.IsReadable;

    /// <summary>« déjà dans ta bibliothèque », « illisible : … », or nothing.</summary>
    public string Note => !Entry.IsReadable ? LibraryMessages.UnreadableNote(Entry.Error!) : AlreadyThere ? Ui.LibraryVm_DejaDansBibliotheque : "";

    public bool HasNote => Note.Length > 0;

    [ObservableProperty] private bool isChecked = entry.IsReadable && !alreadyThere;

    partial void OnIsCheckedChanged(bool value)
    {
        if (value && !CanImport)
        {
            IsChecked = false;
            return;
        }
        changed();
    }
}

/// <summary>
/// Lot 23: the library's exchanges. Songs are deleted with their history (the file stays on the disk),
/// exported to a zip for other players, and imported from such a zip, the player choosing which songs.
/// </summary>
public partial class LibraryViewModel
{
    private readonly HashSet<long> checkedIds = [];
    private List<long> pendingDelete = [];
    private ArchiveContent? importContent;
    private string importScratch = "";

    /// <summary>Asks where to write the zip (suggested file name in); null when the player cancels.</summary>
    public Func<string, Task<string?>>? PickExportPath { get; set; }

    /// <summary>Asks which zip to import; null when the player cancels.</summary>
    public Func<Task<string?>>? PickImportZip { get; set; }

    /// <summary>Shows a file in the Explorer.</summary>
    public Action<string> RevealFile { get; set; } = path =>
        System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{path}\"");

    /// <summary>Raised with the paths of a deleted song (library copy, original file): an open song screen lets its session go.</summary>
    public event Action<string, string?>? SongDeleted;

    // --- Selection --------------------------------------------------------------------------------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBrowsing))]
    private bool isSelecting;

    /// <summary>The usual header (search, add, import), hidden while selecting.</summary>
    public bool IsBrowsing => !IsSelecting;

    public int CheckedCount => checkedIds.Count;
    public bool HasChecked => checkedIds.Count > 0;
    public string SelectionText => LibraryMessages.Selected(checkedIds.Count);
    public string ExportCheckedText => LibraryMessages.ExportCount(checkedIds.Count);
    public string DeleteCheckedText => LibraryMessages.DeleteCount(checkedIds.Count);

    private void OnMarkChanged(SelectionMark mark)
    {
        if (mark.IsChecked)
            checkedIds.Add(mark.Id);
        else
            checkedIds.Remove(mark.Id);
        NotifySelection();
    }

    private void NotifySelection()
    {
        foreach (string name in new[] { nameof(CheckedCount), nameof(HasChecked), nameof(SelectionText), nameof(ExportCheckedText),
                                        nameof(DeleteCheckedText), nameof(TagCheckedText), nameof(CollectionCheckedText) })
            OnPropertyChanged(name);
    }

    [RelayCommand]
    private void StartSelecting()
    {
        ClearChecks();
        IsSelecting = true;
    }

    [RelayCommand]
    private void StopSelecting()
    {
        IsSelecting = false;
        ClearChecks();
    }

    /// <summary>Ticks every card of the page shown.</summary>
    [RelayCommand]
    private void CheckPage()
    {
        foreach (var line in Pages.Items)
            line.Mark.IsChecked = true;
    }

    private void ClearChecks()
    {
        checkedIds.Clear();
        foreach (var line in Songs)
            line.Mark.IsChecked = false;
        NotifySelection();
    }

    private IReadOnlyList<LibrarySong> CheckedSongs() => all.Where(s => checkedIds.Contains(s.Id)).ToList();

    // --- Delete -----------------------------------------------------------------------------------

    [ObservableProperty] private bool isConfirmingDelete;
    [ObservableProperty] private string confirmDeleteText = "";

    /// <summary>From a card: asks to confirm the deletion of one song.</summary>
    [RelayCommand]
    private void Delete(LibraryLine? line)
    {
        if (line is null || library is null)
            return;
        AskDelete([line.Id], LibraryMessages.ConfirmOne(line.Title, line.SessionCount));
    }

    [RelayCommand]
    private void DeleteChecked()
    {
        var songs = CheckedSongs();
        if (songs.Count == 0 || library is null)
            return;
        AskDelete(songs.Select(s => s.Id).ToList(), songs.Count == 1
            ? LibraryMessages.ConfirmOne(songs[0].Title, songs[0].Sessions)
            : LibraryMessages.ConfirmMany(songs.Count, songs.Sum(s => s.Sessions)));
    }

    private void AskDelete(List<long> ids, string text)
    {
        pendingDelete = ids;
        ConfirmDeleteText = text;
        IsConfirmingDelete = true;
    }

    [RelayCommand]
    private void CancelDelete()
    {
        pendingDelete = [];
        IsConfirmingDelete = false;
    }

    /// <summary>Deletes the songs asked for, their sessions and their kept sound; never a file.</summary>
    [RelayCommand]
    private void ConfirmDelete()
    {
        var ids = pendingDelete;
        pendingDelete = [];
        IsConfirmingDelete = false;
        if (library is null || ids.Count == 0)
            return;
        var titles = all.Where(s => ids.Contains(s.Id)).ToDictionary(s => s.Id, s => s.Title);
        int done = 0;
        try
        {
            foreach (long id in ids)
            {
                if (library.Delete(id) is not { } paths)
                    continue;
                done++;
                checkedIds.Remove(id);
                SongDeleted?.Invoke(paths.Path, paths.Origin);
            }
        }
        catch (SqliteException ex)
        {
            SetStatus(LibraryMessages.DeleteFailed(ex.Message), error: true);
            Refresh();
            return;
        }
        SetStatus(done == 1 && titles.TryGetValue(ids[0], out var title) ? LibraryMessages.Deleted(title) : LibraryMessages.DeletedMany(done));
        if (IsSelecting)
            StopSelecting();
        Refresh();
    }

    // --- Show the file ----------------------------------------------------------------------------

    /// <summary>Shows the player's own file in the Explorer, else the library's copy.</summary>
    [RelayCommand]
    private void ShowFile(LibraryLine? line)
    {
        if (line is null || library is null)
            return;
        if ((library.OriginOf(line.Id) ?? library.PathOf(line.Id)) is { } path)
            RevealFile(path);
        else
            SetStatus(LibraryMessages.NoFile(line.Title), error: true);
    }

    // --- Export -----------------------------------------------------------------------------------

    /// <summary>From a card: exports that song alone.</summary>
    [RelayCommand]
    private Task ExportOne(LibraryLine? line) =>
        line is null ? Task.CompletedTask : ExportAsync(all.Where(s => s.Id == line.Id).ToList());

    [RelayCommand]
    private Task ExportChecked() => ExportAsync(CheckedSongs());

    private async Task ExportAsync(IReadOnlyList<LibrarySong> songs, string? suggested = null)
    {
        if (library is null)
            return;
        if (songs.Count == 0)
        {
            SetStatus(Ui.LibraryVm_RienAExporter, error: true);
            return;
        }
        if (PickExportPath is null || await PickExportPath(suggested ?? LibraryMessages.ExportFileName(DateTime.Now)) is not { } zip)
            return;
        try
        {
            var items = songs.Select(ExportItemOf).ToList();
            var result = await Task.Run(() => LibraryArchive.Export(zip, items, VelopackUpdateService.AssemblyVersion));
            SetStatus(LibraryMessages.Exported(result.Exported, Path.GetFileName(zip))
                      + (result.Missing.Count > 0 ? LibraryMessages.ExportedMissing(result.Missing) : ""), error: result.Exported == 0);
            if (IsSelecting && result.Exported > 0)
                StopSelecting();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SqliteException)
        {
            SetStatus(LibraryMessages.ExportFailed(ex.Message), error: true);
        }
    }

    // --- Import -----------------------------------------------------------------------------------

    [ObservableProperty] private bool isImporting;
    [ObservableProperty] private string importTitle = "";
    [ObservableProperty] private string importSummary = "";

    public ObservableCollection<ImportCandidate> ImportCandidates { get; } = [];

    /// <summary>The zip's songs, one page at a time (no scrolling, lot 19).</summary>
    public Pager<ImportCandidate> ImportPages { get; } = new() { PageSize = 8 };

    public int ImportCheckedCount => ImportCandidates.Count(c => c.IsChecked);
    public string ImportButtonText => LibraryMessages.ImportCount(ImportCheckedCount);
    public bool CanConfirmImport => ImportCheckedCount > 0;

    private void NotifyImportChecks()
    {
        OnPropertyChanged(nameof(ImportCheckedCount));
        OnPropertyChanged(nameof(ImportButtonText));
        OnPropertyChanged(nameof(CanConfirmImport));
    }

    /// <summary>Chooses a zip, then lists its songs to tick.</summary>
    [RelayCommand]
    private async Task Import()
    {
        if (library is null || PickImportZip is null || await PickImportZip() is not { } zip)
            return;
        await OpenImportAsync(zip);
    }

    /// <summary>Reads a zip and shows its songs to choose from (already there and unreadable ones unticked).</summary>
    public async Task OpenImportAsync(string zip)
    {
        if (library is null)
            return;
        CloseImport();
        importScratch = Path.Combine(Path.GetTempPath(), "gt-import-" + Guid.NewGuid().ToString("N"));
        try
        {
            var content = await Task.Run(() => LibraryArchive.Read(zip, importScratch));
            var hashes = library.ContentHashes();
            var ids = shelves?.SongIdsByContentHash() ?? new Dictionary<string, long>();
            foreach (var entry in content.Entries)
            {
                bool there = hashes.Contains(entry.Hash) || all.Any(s => SameSong(s, entry));
                long? existing = ids.TryGetValue(entry.Hash, out long same) ? same : all.FirstOrDefault(s => SameSong(s, entry))?.Id;
                ImportCandidates.Add(new ImportCandidate(entry, there, NotifyImportChecks, there ? existing : null));
            }
            importContent = content;
            ImportTitle = LibraryMessages.ImportTitle(Path.GetFileName(zip));
            ImportSummary = LibraryMessages.ImportSummary(content.Entries.Count, content.Ignored);
            ImportPages.SetItems(ImportCandidates.ToList());
            NotifyImportChecks();
            IsImporting = true;
        }
        catch (LibraryArchiveException ex)
        {
            CloseImport();
            SetStatus(LibraryMessages.ImportFailed(LibraryMessages.Problem(ex)), error: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            CloseImport();
            SetStatus(LibraryMessages.ImportFailed(ex.Message), error: true);
        }
    }

    /// <summary>Same title and same artist; an artist unknown on either side (often for the exercises) does not tell them apart.</summary>
    public static bool SameSong(LibrarySong song, ArchiveEntry entry)
    {
        static bool Same(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.CurrentCultureIgnoreCase);
        return Same(song.Title, entry.Title)
            && (song.Artist.Trim().Length == 0 || entry.Artist.Trim().Length == 0 || Same(song.Artist, entry.Artist));
    }

    [RelayCommand]
    private void CheckAllImport()
    {
        foreach (var c in ImportCandidates.Where(c => c.CanImport))
            c.IsChecked = true;
    }

    [RelayCommand]
    private void UncheckAllImport()
    {
        foreach (var c in ImportCandidates)
            c.IsChecked = false;
    }

    [RelayCommand]
    private void CancelImport() => CloseImport();

    /// <summary>Copies the ticked songs, checks each with the song loader, adds the readable ones.</summary>
    [RelayCommand]
    private void ConfirmImport()
    {
        if (library is null || importContent is not { } content)
            return;
        var chosen = ImportCandidates.Where(c => c.IsChecked && c.CanImport).ToList();
        string folder = Path.Combine(importRoot, DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        var refused = new List<(string Title, string Reason)>();
        var places = new Dictionary<string, List<(int Position, long Song)>>(StringComparer.Ordinal);
        int added = 0;
        try
        {
            var paths = LibraryArchive.Extract(content, chosen.Select(c => c.Entry), folder);
            for (int i = 0; i < paths.Count; i++)
            {
                var entry = chosen[i].Entry;
                try
                {
                    SongLoader.Load(paths[i]);
                    string kept = library.Add(paths[i], entry.Title, entry.Artist);
                    added++;
                    if (shelves?.LibrarySongId(kept) is { } id)
                        OrganiseImported(id, entry, places);
                }
                catch (SongLoadException ex)
                {
                    refused.Add((entry.Title, ex.Message));
                    File.Delete(paths[i]);
                }
            }
            // Lot 25: a song already there, left unticked, still gains its tags and its places.
            foreach (var c in ImportCandidates.Where(c => !c.IsChecked && c.ExistingId is not null))
                OrganiseImported(c.ExistingId!.Value, c.Entry, places);
            PlaceImported(places, ImportCandidates.Select(c => c.Entry));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SqliteException or LibraryArchiveException)
        {
            CloseImport();
            SetStatus(LibraryMessages.ImportFailed(ex is LibraryArchiveException a ? LibraryMessages.Problem(a) : ex.Message), error: true);
            Refresh();
            return;
        }
        CloseImport();
        SetStatus(LibraryMessages.Imported(added) + LibraryMessages.ImportRefused(refused), error: added == 0 && refused.Count > 0);
        Refresh();
    }

    private void CloseImport()
    {
        IsImporting = false;
        importContent = null;
        ImportCandidates.Clear();
        ImportPages.SetItems([]);
        NotifyImportChecks();
        if (importScratch.Length > 0 && Directory.Exists(importScratch))
        {
            try { Directory.Delete(importScratch, recursive: true); } catch (IOException) { }
        }
        importScratch = "";
    }
}
