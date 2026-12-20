using System.ComponentModel;
using GuitarTeacher.Core.History;
using Microsoft.Data.Sqlite;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace GuitarTeacher.App.Mcp;

/// <summary>A library song as list_library gives it.</summary>
public sealed record LibrarySongView(long Id, string Title, string Artist, IReadOnlyList<string> Tags, IReadOnlyList<string> Collections);

/// <summary>A collection and its songs, in order (ids, as list_library gives them).</summary>
public sealed record CollectionView(string Name, IReadOnlyList<long> Songs);

public sealed record LibraryListing(IReadOnlyList<LibrarySongView> Songs, IReadOnlyList<TagInfo> Tags, IReadOnlyList<CollectionView> Collections);

/// <summary>
/// Lot 25: the library's tags and collections, for Claude: it lists the songs, gives them tags, and
/// puts a method's songs in their order. As elsewhere, no logic here: the store does the work, the
/// library screen shows it at once.
/// </summary>
[McpServerToolType]
public sealed class LibraryTools(ILibraryShelves shelves, ISongLibrary library, IUiInvoker ui, Action? changed = null)
{
    [McpServerTool(Name = "list_library", ReadOnly = true, Title = "Bibliothèque")]
    [Description("Les morceaux de la bibliothèque de Guitar Teacher (id, titre, artiste, étiquettes, recueils avec leur place), les étiquettes avec leur nombre de morceaux, et les recueils avec leurs morceaux dans l'ordre (ids). Les ids servent à set_song_tags et set_collection.")]
    public Task<LibraryListing> ListLibrary() => Run(() =>
    {
        var songs = library.Library();
        var collections = shelves.Collections().Select(c => new CollectionView(c.Name, shelves.CollectionSongs(c.Id))).ToList();
        var views = songs.Select(s => new LibrarySongView(s.Id, s.Title, s.Artist, s.Tags,
                                                          shelves.PlacesOf(s.Id).Select(p => $"{p.Collection} (n° {p.Position})").ToList()))
                         .ToList();
        return new LibraryListing(views, shelves.Tags(), collections);
    });

    [McpServerTool(Name = "set_song_tags", Destructive = false, Title = "Étiquettes d'un morceau")]
    [Description("Les étiquettes d'un morceau de la bibliothèque deviennent exactement celles données (liste vide : plus aucune). Une étiquette s'écrit comme on veut ; « Blues » et « blues » sont la même.")]
    public Task<string> SetSongTags(
        [Description("Id du morceau (list_library)")] long song_id,
        [Description("Ses étiquettes, par exemple [\"blues\", \"prof\"]")] string[] tags) => Run(() =>
    {
        var song = Find(song_id);
        shelves.SetTags(song_id, tags);
        changed?.Invoke();
        var now = library.Library().First(s => s.Id == song_id).Tags;
        return now.Count == 0 ? $"« {song.Title} » n'a plus d'étiquette." : $"« {song.Title} » : {string.Join(", ", now)}.";
    });

    [McpServerTool(Name = "set_collection", Destructive = false, Title = "Recueil")]
    [Description("Le recueil (créé s'il n'existe pas) contient exactement ces morceaux, dans cet ordre : le premier est le n° 1. Pour ranger une méthode dans l'ordre de ses pages. Les morceaux restent dans la bibliothèque ; un morceau peut être dans plusieurs recueils.")]
    public Task<string> SetCollection(
        [Description("Nom du recueil, par exemple « Ma méthode »")] string name,
        [Description("Ids des morceaux dans l'ordre (list_library)")] long[] song_ids) => Run(() =>
    {
        foreach (long id in song_ids)
            Find(id);
        if (shelves.EnsureCollection(name) is not { } collection)
            throw new McpException("Le nom du recueil est vide.");
        shelves.SetCollectionSongs(collection, song_ids);
        changed?.Invoke();
        string shown = shelves.Collections().First(c => c.Id == collection).Name;
        return $"« {shown} » : {song_ids.Distinct().Count()} morceau(x), dans l'ordre donné.";
    });

    /// <summary>
    /// After add_to_library: gives the song added from <paramref name="path"/> its tags and its place;
    /// returns what was done, to append to the answer (empty when nothing was asked).
    /// </summary>
    public static string Place(ILibraryShelves? shelves, string path, string[]? tags, string? collection, int? position, Action? changed)
    {
        bool hasTags = tags is { Length: > 0 }, hasCollection = !string.IsNullOrWhiteSpace(collection);
        if (!hasTags && !hasCollection)
            return "";
        if (shelves is null)
            return " Étiquettes et recueil non disponibles ici.";
        try
        {
            return PlaceIn(shelves, path, tags, collection, position, changed, hasTags, hasCollection);
        }
        catch (SqliteException ex)
        {
            return " Étiquettes et recueil non appliqués : " + ex.Message;
        }
    }

    private static string PlaceIn(ILibraryShelves shelves, string path, string[]? tags, string? collection, int? position, Action? changed,
                                  bool hasTags, bool hasCollection)
    {
        if (shelves.LibrarySongId(path) is not { } id)
            return " Morceau introuvable dans la bibliothèque : étiquettes et recueil non appliqués.";
        var text = new System.Text.StringBuilder();
        if (hasTags)
        {
            shelves.AddTags([id], tags!);
            text.Append(" Étiquettes : ").Append(string.Join(", ", tags!.Select(ShelfNames.Clean).Where(t => t.Length > 0))).Append('.');
        }
        if (hasCollection && shelves.EnsureCollection(collection!) is { } c)
        {
            shelves.AddToCollection(c, [id], position, move: true);
            int at = shelves.CollectionSongs(c).ToList().IndexOf(id) + 1;
            string name = shelves.Collections().First(x => x.Id == c).Name;
            text.Append($" Rangé dans « {name} », n° {at}.");
        }
        changed?.Invoke();
        return text.ToString();
    }

    private LibrarySong Find(long id) =>
        library.Library().FirstOrDefault(s => s.Id == id) ?? throw new McpException($"Aucun morceau d'id {id} dans la bibliothèque (voir list_library).");

    private async Task<T> Run<T>(Func<T> action)
    {
        try
        {
            return await ui.InvokeAsync(() => Task.FromResult(action()));
        }
        catch (SqliteException ex)
        {
            throw new McpException("Bibliothèque illisible : " + ex.Message);
        }
    }
}
