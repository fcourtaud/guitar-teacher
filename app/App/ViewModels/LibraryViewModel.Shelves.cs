using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.History;
using GuitarTeacher.Core.Localization;
using GuitarTeacher.Core.Settings;
using Microsoft.Data.Sqlite;

namespace GuitarTeacher.App.ViewModels;

/// <summary>A tag of the filter row: its name, how many songs shown carry it, whether it is chosen.</summary>
public sealed record TagChip(string Name, int Count, bool IsSelected);

/// <summary>An entry of the collection list: « Tous les morceaux » (no id) or a collection.</summary>
public sealed record CollectionChoice(long? Id, string Name, string Label)
{
    public override string ToString() => Label;
}

/// <summary>A tag of the tag dialog: on every song edited, or on some of them (« 2 sur 3 »).</summary>
public sealed record TagEditChip(string Name, string Note)
{
    public bool HasNote => Note.Length > 0;
}

/// <summary>A tag or a collection in the « Gérer » dialog, renamed in place, deleted after a second click.</summary>
public sealed partial class ShelfEntry(bool isCollection, long id, string name, int count) : ObservableObject
{
    public bool IsCollection { get; } = isCollection;
    public long Id { get; } = id;
    public string Original { get; } = name;
    public string Kind => IsCollection ? Ui.Collection_TypeRecueil : Ui.Tags_TypeEtiquette;
    public string Count { get; } = count == 1 ? Ui.LibraryVm_UnMorceau : Lang.F(Ui.LibraryVm_NMorceaux, count);

    [ObservableProperty] private string name = name;

    /// <summary>A first click on « Supprimer » arms it; the second deletes.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DeleteText))]
    private bool isArmed;

    public string DeleteText => IsArmed ? Ui.Tags_Confirmer : Ui.Tags_Supprimer;
}

/// <summary>
/// Lot 25: the library organised. Tags filter the cards (a song must carry every tag chosen); a
/// collection shows its songs in its own order, numbered, with how many are mastered. Both travel
/// with the export, and the filter is kept from one start to the next.
/// </summary>
public partial class LibraryViewModel
{
    private readonly ILibraryShelves? shelves;
    private IReadOnlyList<TagInfo> tagInfos = [];
    private IReadOnlyList<CollectionInfo> collectionInfos = [];
    private List<long> collectionOrder = [];
    private readonly HashSet<string> chosenTags = new(StringComparer.Ordinal);
    private bool loadingChoices;
    private SettingsStore? filterStore;

    /// <summary>Where the filter is kept; setting it brings back the last one. Null: not kept (tests).</summary>
    public SettingsStore? FilterStore
    {
        get => filterStore;
        set
        {
            filterStore = value;
            LoadFilter();
        }
    }

    /// <summary>The library can be organised (the store keeps tags and collections).</summary>
    public bool CanOrganise => shelves is not null;

    public ObservableCollection<TagChip> TagChips { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsSecondRow))]
    private bool hasTagChips;

    /// <summary>The row under the pills: the tags, and the collection shown with its export.</summary>
    public bool ShowsSecondRow => HasTagChips || IsCollectionShown;

    /// <summary>No tag chosen: the « Tout » chip is lit.</summary>
    public bool NoTagChosen => chosenTags.Count == 0 && !untaggedOnly;

    // Only the songs without any tag: the « Sans étiquette » chip, never together with tags chosen.
    private bool untaggedOnly;

    /// <summary>The « Sans étiquette » chip is lit.</summary>
    public bool UntaggedChosen => untaggedOnly;

    /// <summary>How many songs in scope have no tag (the « Sans étiquette » chip shows when some do, or when chosen).</summary>
    [ObservableProperty] private int untaggedCount;

    [ObservableProperty] private bool hasUntaggedChip;

    public ObservableCollection<CollectionChoice> CollectionChoices { get; } = [];

    [ObservableProperty] private CollectionChoice? selectedCollection;

    /// <summary>A collection is shown (its order, its numbers).</summary>
    public bool IsCollectionShown => SelectedCollection?.Id is not null;

    [ObservableProperty] private string collectionText = "";

    /// <summary>The collection shown holds no song yet.</summary>
    [ObservableProperty] private bool isCollectionEmpty;

    public string SortText => IsCollectionShown ? Ui.Collection_OrdreRecueil : Ui.Library_TrieDerniereSeance;

    partial void OnSelectedCollectionChanged(CollectionChoice? value)
    {
        if (loadingChoices)
            return;
        OnPropertyChanged(nameof(IsCollectionShown));
        OnPropertyChanged(nameof(ShowsSecondRow));
        OnPropertyChanged(nameof(SortText));
        LoadCollectionOrder();
        Show();
        SaveFilter();
    }

    private void LoadShelves()
    {
        if (shelves is null)
            return;
        tagInfos = shelves.Tags();
        collectionInfos = shelves.Collections();
        // Tags chosen that no song carries any more are let go.
        var known = tagInfos.Select(t => ShelfNames.Key(t.Name)).ToHashSet();
        chosenTags.IntersectWith(known);

        loadingChoices = true;
        try
        {
            long? shown = SelectedCollection?.Id;
            CollectionChoices.Clear();
            CollectionChoices.Add(new CollectionChoice(null, "", Ui.Collection_TousLesMorceaux));
            foreach (var c in collectionInfos)
                CollectionChoices.Add(new CollectionChoice(c.Id, c.Name, $"{c.Name} ({c.Count})"));
            SelectedCollection = CollectionChoices.FirstOrDefault(c => c.Id == shown) ?? CollectionChoices[0];
        }
        finally
        {
            loadingChoices = false;
        }
        OnPropertyChanged(nameof(IsCollectionShown));
        OnPropertyChanged(nameof(ShowsSecondRow));
        OnPropertyChanged(nameof(SortText));
        LoadCollectionOrder();
    }

    private void LoadCollectionOrder()
    {
        try
        {
            collectionOrder = SelectedCollection?.Id is { } id && shelves is not null ? shelves.CollectionSongs(id).ToList() : [];
        }
        catch (SqliteException)
        {
            collectionOrder = [];
        }
    }

    /// <summary>Every song, or those of the collection shown, in its order.</summary>
    private IEnumerable<LibrarySong> InScope()
    {
        if (!IsCollectionShown)
            return all;
        var byId = all.ToDictionary(s => s.Id);
        return collectionOrder.Where(byId.ContainsKey).Select(id => byId[id]);
    }

    private string NumberOf(long id)
    {
        if (!IsCollectionShown)
            return "";
        int at = collectionOrder.IndexOf(id);
        return at < 0 ? "" : (at + 1).ToString(System.Globalization.CultureInfo.CurrentCulture);
    }

    private bool HasChosenTags(LibrarySong song) =>
        untaggedOnly ? song.Tags.Count == 0
                     : chosenTags.Count == 0 || chosenTags.All(k => song.Tags.Any(t => ShelfNames.Key(t) == k));

    // The chips: every tag of the songs in scope, with how many of them carry it; a chosen tag stays shown.
    private void ShowTagChips(IReadOnlyList<LibrarySong> inScope)
    {
        TagChips.Clear();
        foreach (var tag in tagInfos)
        {
            string key = ShelfNames.Key(tag.Name);
            int count = inScope.Count(s => s.Tags.Any(t => ShelfNames.Key(t) == key));
            bool chosen = chosenTags.Contains(key);
            if (count > 0 || chosen)
                TagChips.Add(new TagChip(tag.Name, count, chosen));
        }
        UntaggedCount = inScope.Count(s => s.Tags.Count == 0);
        HasUntaggedChip = TagChips.Count > 0 && (UntaggedCount > 0 || untaggedOnly);
        HasTagChips = TagChips.Count > 0;
        OnPropertyChanged(nameof(NoTagChosen));
        OnPropertyChanged(nameof(UntaggedChosen));
    }

    private void ShowCollectionText()
    {
        if (SelectedCollection is not { Id: not null } c)
        {
            CollectionText = "";
            IsCollectionEmpty = false;
            return;
        }
        var songs = InScope().ToList();
        int mastered = songs.Count(s => s.Sessions > 0 && s.BestScore >= MasteredScore);
        IsCollectionEmpty = songs.Count == 0;
        CollectionText = songs.Count == 1 ? Lang.F(Ui.Collection_MaitrisesUn, mastered) : Lang.F(Ui.Collection_MaitrisesN, mastered, songs.Count);
    }

    /// <summary>A tag chip: chosen, or let go.</summary>
    [RelayCommand]
    private void ToggleTag(string? name)
    {
        string key = ShelfNames.Key(name);
        if (key.Length == 0)
            return;
        if (!chosenTags.Add(key))
            chosenTags.Remove(key);
        untaggedOnly = false;
        Show();
        SaveFilter();
    }

    /// <summary>The « Tout » chip: no tag filters any more.</summary>
    [RelayCommand]
    private void ClearTags()
    {
        chosenTags.Clear();
        untaggedOnly = false;
        Show();
        SaveFilter();
    }

    /// <summary>The « Sans étiquette » chip: only the songs without any tag, or let go.</summary>
    [RelayCommand]
    private void ToggleUntagged()
    {
        untaggedOnly = !untaggedOnly;
        chosenTags.Clear();
        Show();
        SaveFilter();
    }

    private void LoadFilter()
    {
        if (filterStore is null)
            return;
        var saved = filterStore.Load().Library;
        chosenTags.Clear();
        foreach (string tag in saved.Tags)
            if (ShelfNames.Key(tag) is { Length: > 0 } key)
                chosenTags.Add(key);
        untaggedOnly = saved.Untagged && chosenTags.Count == 0;
        var choice = CollectionChoices.FirstOrDefault(c => c.Id is not null && ShelfNames.Key(c.Name) == ShelfNames.Key(saved.Collection));
        loadingChoices = true;
        try
        {
            SelectedCollection = choice ?? CollectionChoices.FirstOrDefault();
        }
        finally
        {
            loadingChoices = false;
        }
        Refresh();
    }

    private void SaveFilter()
    {
        if (filterStore is null)
            return;
        var settings = filterStore.Load();
        var names = tagInfos.Where(t => chosenTags.Contains(ShelfNames.Key(t.Name))).Select(t => t.Name).ToList();
        filterStore.Save(settings with
        {
            Library = new LibraryViewSettings
            {
                Tags = names,
                Collection = SelectedCollection?.Id is null ? null : SelectedCollection.Name,
                Untagged = untaggedOnly,
            },
        });
    }

    // --- Tag dialog -------------------------------------------------------------------------------

    private List<long> taggedIds = [];

    [ObservableProperty] private bool isEditingTags;
    [ObservableProperty] private string tagsDialogTitle = "";
    [ObservableProperty] private string newTag = "";

    /// <summary>The tags of the songs edited.</summary>
    public ObservableCollection<TagEditChip> DialogTags { get; } = [];

    /// <summary>The other tags of the library, one click away.</summary>
    public ObservableCollection<string> OtherTags { get; } = [];

    /// <summary>Every tag name, for the completion of the new one.</summary>
    public ObservableCollection<string> AllTagNames { get; } = [];

    [ObservableProperty] private bool hasDialogTags;
    [ObservableProperty] private bool hasOtherTags;

    public string TagCheckedText => Lang.F(Ui.Tags_EtiqueterN, checkedIds.Count);
    public string CollectionCheckedText => Lang.F(Ui.Collection_AjouterN, checkedIds.Count);

    /// <summary>From a card: its tags.</summary>
    [RelayCommand]
    private void EditTags(LibraryLine? line)
    {
        if (line is null || shelves is null)
            return;
        OpenTags([line.Id], Lang.F(Ui.Tags_DialogTitreUn, line.Title));
    }

    /// <summary>In the « Sélectionner » mode: the tags of every song ticked.</summary>
    [RelayCommand]
    private void TagChecked()
    {
        var songs = CheckedSongs();
        if (songs.Count == 0 || shelves is null)
            return;
        OpenTags(songs.Select(s => s.Id).ToList(),
                 songs.Count == 1 ? Lang.F(Ui.Tags_DialogTitreUn, songs[0].Title) : Lang.F(Ui.Tags_DialogTitreN, songs.Count));
    }

    private void OpenTags(List<long> ids, string title)
    {
        taggedIds = ids;
        TagsDialogTitle = title;
        NewTag = "";
        FillTagDialog();
        IsEditingTags = true;
    }

    private void FillTagDialog()
    {
        var songs = all.Where(s => taggedIds.Contains(s.Id)).ToList();
        DialogTags.Clear();
        OtherTags.Clear();
        AllTagNames.Clear();
        var onSongs = songs.SelectMany(s => s.Tags).DistinctBy(ShelfNames.Key).OrderBy(t => t, StringComparer.CurrentCultureIgnoreCase).ToList();
        foreach (string tag in onSongs)
        {
            int count = songs.Count(s => s.Tags.Any(t => ShelfNames.Key(t) == ShelfNames.Key(tag)));
            DialogTags.Add(new TagEditChip(tag, count < songs.Count ? Lang.F(Ui.Tags_SurN, count, songs.Count) : ""));
        }
        foreach (var tag in tagInfos)
        {
            AllTagNames.Add(tag.Name);
            if (!onSongs.Any(t => ShelfNames.Key(t) == ShelfNames.Key(tag.Name)))
                OtherTags.Add(tag.Name);
        }
        HasDialogTags = DialogTags.Count > 0;
        HasOtherTags = OtherTags.Count > 0;
    }

    /// <summary>Adds the tag typed (or clicked) to every song edited.</summary>
    [RelayCommand]
    private void AddTag(string? name)
    {
        string tag = ShelfNames.Clean(name ?? NewTag);
        if (tag.Length == 0 || shelves is null)
            return;
        // A tag already known keeps its first spelling.
        tag = tagInfos.FirstOrDefault(t => ShelfNames.Key(t.Name) == ShelfNames.Key(tag))?.Name ?? tag;
        if (!Organise(() => shelves.AddTags(taggedIds, [tag])))
            return;
        NewTag = "";
        FillTagDialog();
    }

    [RelayCommand]
    private void RemoveTag(string? name)
    {
        if (string.IsNullOrEmpty(name) || shelves is null)
            return;
        if (Organise(() => shelves.RemoveTag(taggedIds, name)))
            FillTagDialog();
    }

    [RelayCommand]
    private void CloseTags()
    {
        IsEditingTags = false;
        taggedIds = [];
        if (IsSelecting)
            StopSelecting();
    }

    // Runs a change of the shelves, then shows the library again; false (with the message) when the database refuses.
    private bool Organise(Action change)
    {
        try
        {
            change();
        }
        catch (SqliteException ex)
        {
            SetStatus(Lang.F(Ui.LibraryVm_BibliothequeIllisible, ex.Message), error: true);
            return false;
        }
        Refresh();
        return true;
    }

    // --- Collection dialog ------------------------------------------------------------------------

    private List<long> placedIds = [];

    [ObservableProperty] private bool isChoosingCollection;
    [ObservableProperty] private string collectionDialogTitle = "";
    [ObservableProperty] private string newCollection = "";
    [ObservableProperty] private bool hasCollections;

    /// <summary>The collections to choose from in the dialog.</summary>
    public ObservableCollection<CollectionChoice> DialogCollections { get; } = [];

    [RelayCommand]
    private void AddToCollection(LibraryLine? line)
    {
        if (line is null || shelves is null)
            return;
        OpenCollections([line.Id], Lang.F(Ui.Collection_DialogTitreUn, line.Title));
    }

    [RelayCommand]
    private void CollectChecked()
    {
        var songs = CheckedSongs();
        if (songs.Count == 0 || shelves is null)
            return;
        OpenCollections(songs.Select(s => s.Id).ToList(),
                        songs.Count == 1 ? Lang.F(Ui.Collection_DialogTitreUn, songs[0].Title) : Lang.F(Ui.Collection_DialogTitreN, songs.Count));
    }

    private void OpenCollections(List<long> ids, string title)
    {
        placedIds = ids;
        CollectionDialogTitle = title;
        NewCollection = "";
        DialogCollections.Clear();
        foreach (var c in collectionInfos)
            DialogCollections.Add(new CollectionChoice(c.Id, c.Name, c.Count == 1 ? Ui.LibraryVm_UnMorceau : Lang.F(Ui.LibraryVm_NMorceaux, c.Count)));
        HasCollections = DialogCollections.Count > 0;
        IsChoosingCollection = true;
    }

    /// <summary>Puts the songs at the end of that collection (those already there keep their place).</summary>
    [RelayCommand]
    private void PlaceIn(CollectionChoice? choice)
    {
        if (choice?.Id is not { } id || shelves is null)
            return;
        Place(id, choice.Name);
    }

    /// <summary>Creates the collection named, then puts the songs in it.</summary>
    [RelayCommand]
    private void CreateCollection()
    {
        if (shelves is null || ShelfNames.Clean(NewCollection) is not { Length: > 0 } name)
            return;
        long? id = null;
        if (!Organise(() => id = shelves.EnsureCollection(name)) || id is null)
            return;
        Place(id.Value, collectionInfos.FirstOrDefault(c => c.Id == id)?.Name ?? name);
    }

    private void Place(long id, string name)
    {
        var ids = placedIds;
        IsChoosingCollection = false;
        placedIds = [];
        if (!Organise(() => shelves!.AddToCollection(id, ids)))
            return;
        if (ids.Count == 1 && all.FirstOrDefault(s => s.Id == ids[0]) is { } song)
        {
            int at = shelves!.CollectionSongs(id).ToList().IndexOf(song.Id) + 1;
            SetStatus(Lang.F(Ui.Collection_Ajoute1, song.Title, name, at));
        }
        else
        {
            SetStatus(Lang.F(Ui.Collection_AjouteN, ids.Count, name));
        }
        if (IsSelecting)
            StopSelecting();
    }

    [RelayCommand]
    private void CancelCollection()
    {
        IsChoosingCollection = false;
        placedIds = [];
    }

    // --- In the collection shown --------------------------------------------------------------------

    [RelayCommand]
    private void MoveUp(LibraryLine? line) => Move(line, -1);

    [RelayCommand]
    private void MoveDown(LibraryLine? line) => Move(line, +1);

    private void Move(LibraryLine? line, int by)
    {
        if (line is null || shelves is null || SelectedCollection?.Id is not { } id)
            return;
        int at = collectionOrder.IndexOf(line.Id);
        int to = at + by;
        if (at < 0 || to < 0 || to >= collectionOrder.Count)
            return;
        Organise(() => shelves.AddToCollection(id, [line.Id], to + 1, move: true));
    }

    [RelayCommand]
    private void RemoveFromCollection(LibraryLine? line)
    {
        if (line is null || shelves is null || SelectedCollection is not { Id: { } id } c)
            return;
        if (Organise(() => shelves.RemoveFromCollection(id, [line.Id])))
            SetStatus(Lang.F(Ui.Collection_RetireDe, line.Title, c.Name));
    }

    /// <summary>The whole collection shown, in one zip, in its order.</summary>
    [RelayCommand]
    private Task ExportCollection()
    {
        if (SelectedCollection is not { Id: not null } c)
            return Task.CompletedTask;
        string stem = Path.GetFileNameWithoutExtension(LibraryArchive.SafeFileName(c.Name, "", ".zip"));
        return ExportAsync(InScope().ToList(), $"{stem}-{DateTime.Now:yyyyMMdd-HHmm}.zip");
    }

    // --- « Gérer » dialog ---------------------------------------------------------------------------

    [ObservableProperty] private bool isManaging;
    [ObservableProperty] private bool hasShelfEntries;

    public ObservableCollection<ShelfEntry> ShelfEntries { get; } = [];

    /// <summary>The tags and collections, a few at a time (nothing scrolls).</summary>
    public Pager<ShelfEntry> ShelfPages { get; } = new() { PageSize = 7 };

    [RelayCommand]
    private void Manage()
    {
        FillManage();
        IsManaging = true;
    }

    private void FillManage(bool keepPage = false)
    {
        ShelfEntries.Clear();
        foreach (var c in collectionInfos)
            ShelfEntries.Add(new ShelfEntry(true, c.Id, c.Name, c.Count));
        foreach (var t in tagInfos)
            ShelfEntries.Add(new ShelfEntry(false, 0, t.Name, t.Count));
        ShelfPages.SetItems(ShelfEntries.ToList(), keepPage);
        HasShelfEntries = ShelfEntries.Count > 0;
    }

    [RelayCommand]
    private void RenameShelf(ShelfEntry? entry)
    {
        if (entry is null || shelves is null)
            return;
        string name = ShelfNames.Clean(entry.Name);
        if (name.Length == 0 || name == entry.Original)
        {
            entry.Name = entry.Original;
            return;
        }
        if (entry.IsCollection)
        {
            bool done = false;
            if (!Organise(() => done = shelves.RenameCollection(entry.Id, name)))
                return;
            SetStatus(done ? Lang.F(Ui.Collection_Renomme, name) : Lang.F(Ui.Collection_NomPris, name), error: !done);
            if (done && SelectedCollection?.Id == entry.Id)
                SaveFilter();
        }
        else
        {
            bool renamed = chosenTags.Remove(ShelfNames.Key(entry.Original));
            if (renamed)
                chosenTags.Add(ShelfNames.Key(name));
            if (Organise(() => shelves.RenameTag(entry.Original, name)))
                SetStatus(Lang.F(Ui.Tags_Renommee, name));
            if (renamed)
                SaveFilter();
        }
        FillManage(keepPage: true);
    }

    [RelayCommand]
    private void DeleteShelf(ShelfEntry? entry)
    {
        if (entry is null || shelves is null)
            return;
        if (!entry.IsArmed)
        {
            foreach (var other in ShelfEntries)
                other.IsArmed = false;
            entry.IsArmed = true;
            return;
        }
        if (entry.IsCollection)
        {
            bool shown = SelectedCollection?.Id == entry.Id;
            if (Organise(() => shelves.DeleteCollection(entry.Id)))
                SetStatus(Lang.F(Ui.Collection_Supprime, entry.Original));
            if (shown)
                SelectedCollection = CollectionChoices.FirstOrDefault();
        }
        else
        {
            chosenTags.Remove(ShelfNames.Key(entry.Original));
            if (Organise(() => shelves.DeleteTag(entry.Original)))
                SetStatus(Lang.F(Ui.Tags_Supprimee, entry.Original));
            SaveFilter();
        }
        FillManage(keepPage: true);
    }

    [RelayCommand]
    private void CloseManage() => IsManaging = false;

    // --- Import and export ----------------------------------------------------------------------------

    /// <summary>Gives an imported song (or the one already there) the tags and places the zip describes.</summary>
    private void OrganiseImported(long songId, ArchiveEntry entry, Dictionary<string, List<(int Position, long Song)>> places)
    {
        if (shelves is null)
            return;
        if (entry.Tags.Count > 0)
            shelves.AddTags([songId], entry.Tags);
        foreach (var place in entry.Places)
        {
            string key = ShelfNames.Key(place.Collection);
            if (!places.TryGetValue(key, out var list))
                places[key] = list = [];
            list.Add((place.Position, songId));
        }
    }

    // The collections of an import: created or completed, each song at its place (those already there keep theirs).
    private void PlaceImported(Dictionary<string, List<(int Position, long Song)>> places, IEnumerable<ArchiveEntry> entries)
    {
        if (shelves is null)
            return;
        var names = entries.SelectMany(e => e.Places).GroupBy(p => ShelfNames.Key(p.Collection)).ToDictionary(g => g.Key, g => g.First().Collection);
        foreach (var (key, list) in places)
        {
            if (shelves.EnsureCollection(names.GetValueOrDefault(key, key)) is not { } id)
                continue;
            foreach (var (position, song) in list.OrderBy(p => p.Position))
                shelves.AddToCollection(id, [song], position);
        }
    }

    private ExportItem ExportItemOf(LibrarySong song)
    {
        var item = new ExportItem(library!.PathOf(song.Id), song.Title, song.Artist) { Tags = song.Tags };
        if (shelves is null)
            return item;
        try
        {
            return item with { Places = shelves.PlacesOf(song.Id).Select(p => (p.Collection, p.Position)).ToList() };
        }
        catch (SqliteException)
        {
            return item;
        }
    }
}
