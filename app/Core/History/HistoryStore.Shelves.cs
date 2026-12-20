using System.Text;
using Microsoft.Data.Sqlite;

namespace GuitarTeacher.Core.History;

/// <summary>A tag and how many library songs carry it.</summary>
public sealed record TagInfo(string Name, int Count);

/// <summary>A collection (an ordered list of songs, such as a method book) and how many songs it holds.</summary>
public sealed record CollectionInfo(long Id, string Name, int Count);

/// <summary>Where a song stands in a collection (from 1).</summary>
public sealed record CollectionPlace(long CollectionId, string Collection, int Position);

/// <summary>
/// Lot 25: how the library is organised. Tags are free (several per song); a collection keeps its
/// songs in an order (a method numbered from 1 to 24). A song can be in several collections. Names are
/// compared without case nor extra spaces, and shown as first typed.
/// </summary>
public interface ILibraryShelves
{
    /// <summary>The tags of the library songs, by name.</summary>
    IReadOnlyList<TagInfo> Tags();

    /// <summary>Gives every song every tag (a tag not known yet is created).</summary>
    void AddTags(IEnumerable<long> songIds, IEnumerable<string> tags);

    /// <summary>Takes the tag off these songs (a tag no song carries any more is forgotten).</summary>
    void RemoveTag(IEnumerable<long> songIds, string tag);

    /// <summary>The song's tags become exactly these.</summary>
    void SetTags(long songId, IEnumerable<string> tags);

    /// <summary>Renames a tag everywhere; into an existing tag, the two merge. False when the name is empty or unknown.</summary>
    bool RenameTag(string name, string newName);

    /// <summary>Takes a tag off every song.</summary>
    void DeleteTag(string name);

    /// <summary>The collections, by name.</summary>
    IReadOnlyList<CollectionInfo> Collections();

    /// <summary>The collection of that name, created when it does not exist yet; null for an empty name.</summary>
    long? EnsureCollection(string name);

    /// <summary>False when the name is empty or already taken by another collection.</summary>
    bool RenameCollection(long id, string newName);

    /// <summary>Deletes the collection; its songs stay in the library.</summary>
    void DeleteCollection(long id);

    /// <summary>The song ids of a collection, in order.</summary>
    IReadOnlyList<long> CollectionSongs(long id);

    /// <summary>
    /// Puts songs in a collection, from <paramref name="position"/> (from 1; null: at the end). A song
    /// already there keeps its place, unless <paramref name="move"/> asks to put it at the position given.
    /// </summary>
    void AddToCollection(long id, IEnumerable<long> songIds, int? position = null, bool move = false);

    void RemoveFromCollection(long id, IEnumerable<long> songIds);

    /// <summary>The collection holds exactly these songs, in this order.</summary>
    void SetCollectionSongs(long id, IReadOnlyList<long> songIds);

    /// <summary>The collections a song is in, with its place.</summary>
    IReadOnlyList<CollectionPlace> PlacesOf(long songId);

    /// <summary>The library song played from this file, or added from it; null when there is none.</summary>
    long? LibrarySongId(string path);

    /// <summary>SHA-256 (lower-case hex) of each library song's content, with the song (to find an import already there).</summary>
    IReadOnlyDictionary<string, long> SongIdsByContentHash();
}

/// <summary>The names of tags and collections: one spelling shown, one key compared.</summary>
public static class ShelfNames
{
    public const int MaxLength = 40;

    /// <summary>Trimmed, inner spaces collapsed, at most 40 characters; "" when nothing is left.</summary>
    public static string Clean(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "";
        var text = new StringBuilder();
        bool space = false;
        foreach (char c in name.Normalize(NormalizationForm.FormC).Trim())
        {
            if (char.IsWhiteSpace(c) || char.IsControl(c))
            {
                space = true;
                continue;
            }
            if (space && text.Length > 0)
                text.Append(' ');
            space = false;
            text.Append(c);
        }
        string clean = text.ToString();
        return clean.Length > MaxLength ? clean[..MaxLength].TrimEnd() : clean;
    }

    /// <summary>« Blues », « blues » and « BLUES  » share one key.</summary>
    public static string Key(string? name) => Clean(name).ToLowerInvariant();
}

public sealed partial class HistoryStore
{
    /// <summary>Names in the reader's alphabetical order (« à travailler » before « blues »).</summary>
    private static StringComparer Alphabetical => StringComparer.Create(System.Globalization.CultureInfo.CurrentCulture, ignoreCase: true);

    private static void CreateShelves(SqliteConnection db) => Execute(db, """
        CREATE TABLE IF NOT EXISTS tags (
            id INTEGER PRIMARY KEY,
            name TEXT NOT NULL,
            key TEXT NOT NULL UNIQUE);
        CREATE TABLE IF NOT EXISTS song_tags (
            song_id INTEGER NOT NULL REFERENCES songs(id),
            tag_id INTEGER NOT NULL REFERENCES tags(id),
            PRIMARY KEY (song_id, tag_id));
        CREATE TABLE IF NOT EXISTS collections (
            id INTEGER PRIMARY KEY,
            name TEXT NOT NULL,
            key TEXT NOT NULL UNIQUE);
        CREATE TABLE IF NOT EXISTS collection_songs (
            collection_id INTEGER NOT NULL REFERENCES collections(id),
            song_id INTEGER NOT NULL REFERENCES songs(id),
            position INTEGER NOT NULL,
            PRIMARY KEY (collection_id, song_id));
        CREATE INDEX IF NOT EXISTS song_tags_tag ON song_tags(tag_id);
        CREATE INDEX IF NOT EXISTS collection_songs_song ON collection_songs(song_id);
        """);

    // --- Tags --------------------------------------------------------------------------------------

    public IReadOnlyList<TagInfo> Tags()
    {
        using var db = Open();
        using var query = Command(db, """
            SELECT t.name, COUNT(s.id) FROM tags t
            JOIN song_tags st ON st.tag_id = t.id JOIN songs s ON s.id = st.song_id AND s.in_library = 1
            GROUP BY t.id ORDER BY t.key;
            """);
        using var r = query.ExecuteReader();
        var list = new List<TagInfo>();
        while (r.Read())
            list.Add(new TagInfo(r.GetString(0), r.GetInt32(1)));
        return list.OrderBy(t => t.Name, Alphabetical).ToList();
    }

    private static Dictionary<long, IReadOnlyList<string>> TagsBySong(SqliteConnection db)
    {
        using var query = Command(db, """
            SELECT st.song_id, t.name FROM song_tags st JOIN tags t ON t.id = st.tag_id ORDER BY st.song_id, t.key;
            """);
        using var r = query.ExecuteReader();
        var bySong = new Dictionary<long, List<string>>();
        while (r.Read())
        {
            long id = r.GetInt64(0);
            if (!bySong.TryGetValue(id, out var names))
                bySong[id] = names = [];
            names.Add(r.GetString(1));
        }
        return bySong.ToDictionary(p => p.Key, p => (IReadOnlyList<string>)p.Value.Order(Alphabetical).ToList());
    }

    public void AddTags(IEnumerable<long> songIds, IEnumerable<string> tags)
    {
        var ids = songIds.Distinct().ToList();
        var names = tags.Select(ShelfNames.Clean).Where(n => n.Length > 0).DistinctBy(ShelfNames.Key).ToList();
        if (ids.Count == 0 || names.Count == 0)
            return;
        using var db = Open();
        using var transaction = db.BeginTransaction();
        foreach (string name in names)
        {
            long tag = EnsureTag(db, transaction, name);
            foreach (long id in ids)
                Run(db, transaction, "INSERT OR IGNORE INTO song_tags(song_id, tag_id) VALUES ($song, $tag);", ("$song", id), ("$tag", tag));
        }
        transaction.Commit();
    }

    public void RemoveTag(IEnumerable<long> songIds, string tag)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        foreach (long id in songIds.Distinct())
            Run(db, transaction, "DELETE FROM song_tags WHERE song_id = $song AND tag_id IN (SELECT id FROM tags WHERE key = $key);",
                ("$song", id), ("$key", ShelfNames.Key(tag)));
        PruneTags(db, transaction);
        transaction.Commit();
    }

    public void SetTags(long songId, IEnumerable<string> tags)
    {
        var names = tags.Select(ShelfNames.Clean).Where(n => n.Length > 0).DistinctBy(ShelfNames.Key).ToList();
        using var db = Open();
        using var transaction = db.BeginTransaction();
        Run(db, transaction, "DELETE FROM song_tags WHERE song_id = $song;", ("$song", songId));
        foreach (string name in names)
            Run(db, transaction, "INSERT OR IGNORE INTO song_tags(song_id, tag_id) VALUES ($song, $tag);",
                ("$song", songId), ("$tag", EnsureTag(db, transaction, name)));
        PruneTags(db, transaction);
        transaction.Commit();
    }

    public bool RenameTag(string name, string newName)
    {
        string clean = ShelfNames.Clean(newName);
        if (clean.Length == 0)
            return false;
        using var db = Open();
        using var transaction = db.BeginTransaction();
        if (Scalar(db, transaction, "SELECT id FROM tags WHERE key = $key;", ("$key", ShelfNames.Key(name))) is not long from)
            return false;
        if (Scalar(db, transaction, "SELECT id FROM tags WHERE key = $key;", ("$key", ShelfNames.Key(clean))) is long into && into != from)
        {
            // Into an existing tag: its songs gain it, the old one goes.
            Run(db, transaction, "INSERT OR IGNORE INTO song_tags(song_id, tag_id) SELECT song_id, $into FROM song_tags WHERE tag_id = $from;",
                ("$into", into), ("$from", from));
            Run(db, transaction, "DELETE FROM song_tags WHERE tag_id = $from;", ("$from", from));
            Run(db, transaction, "DELETE FROM tags WHERE id = $from;", ("$from", from));
        }
        else
        {
            Run(db, transaction, "UPDATE tags SET name = $name, key = $key WHERE id = $id;",
                ("$name", clean), ("$key", ShelfNames.Key(clean)), ("$id", from));
        }
        transaction.Commit();
        return true;
    }

    public void DeleteTag(string name)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        Run(db, transaction, "DELETE FROM song_tags WHERE tag_id IN (SELECT id FROM tags WHERE key = $key);", ("$key", ShelfNames.Key(name)));
        Run(db, transaction, "DELETE FROM tags WHERE key = $key;", ("$key", ShelfNames.Key(name)));
        transaction.Commit();
    }

    private static long EnsureTag(SqliteConnection db, SqliteTransaction transaction, string name)
    {
        string key = ShelfNames.Key(name);
        if (Scalar(db, transaction, "SELECT id FROM tags WHERE key = $key;", ("$key", key)) is long id)
            return id;
        return (long)Scalar(db, transaction, "INSERT INTO tags(name, key) VALUES ($name, $key); SELECT last_insert_rowid();",
                            ("$name", name), ("$key", key))!;
    }

    /// <summary>A tag no song carries any more is forgotten.</summary>
    private static void PruneTags(SqliteConnection db, SqliteTransaction transaction) =>
        Run(db, transaction, "DELETE FROM tags WHERE id NOT IN (SELECT tag_id FROM song_tags);");

    // --- Collections -------------------------------------------------------------------------------

    public IReadOnlyList<CollectionInfo> Collections()
    {
        using var db = Open();
        using var query = Command(db, """
            SELECT c.id, c.name, COUNT(s.id) FROM collections c
            LEFT JOIN collection_songs cs ON cs.collection_id = c.id
            LEFT JOIN songs s ON s.id = cs.song_id AND s.in_library = 1
            GROUP BY c.id ORDER BY c.key;
            """);
        using var r = query.ExecuteReader();
        var list = new List<CollectionInfo>();
        while (r.Read())
            list.Add(new CollectionInfo(r.GetInt64(0), r.GetString(1), r.GetInt32(2)));
        return list.OrderBy(c => c.Name, Alphabetical).ToList();
    }

    public long? EnsureCollection(string name)
    {
        string clean = ShelfNames.Clean(name);
        if (clean.Length == 0)
            return null;
        using var db = Open();
        using var transaction = db.BeginTransaction();
        long id = Scalar(db, transaction, "SELECT id FROM collections WHERE key = $key;", ("$key", ShelfNames.Key(clean))) as long?
                  ?? (long)Scalar(db, transaction, "INSERT INTO collections(name, key) VALUES ($name, $key); SELECT last_insert_rowid();",
                                  ("$name", clean), ("$key", ShelfNames.Key(clean)))!;
        transaction.Commit();
        return id;
    }

    public bool RenameCollection(long id, string newName)
    {
        string clean = ShelfNames.Clean(newName);
        if (clean.Length == 0)
            return false;
        using var db = Open();
        using var transaction = db.BeginTransaction();
        if (Scalar(db, transaction, "SELECT id FROM collections WHERE key = $key;", ("$key", ShelfNames.Key(clean))) is long other && other != id)
            return false;
        Run(db, transaction, "UPDATE collections SET name = $name, key = $key WHERE id = $id;",
            ("$name", clean), ("$key", ShelfNames.Key(clean)), ("$id", id));
        transaction.Commit();
        return true;
    }

    public void DeleteCollection(long id)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        Run(db, transaction, "DELETE FROM collection_songs WHERE collection_id = $id;", ("$id", id));
        Run(db, transaction, "DELETE FROM collections WHERE id = $id;", ("$id", id));
        transaction.Commit();
    }

    public IReadOnlyList<long> CollectionSongs(long id)
    {
        using var db = Open();
        return Ordered(db, null, id);
    }

    public void AddToCollection(long id, IEnumerable<long> songIds, int? position = null, bool move = false)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        var order = Ordered(db, transaction, id).ToList();
        var added = new List<long>();
        foreach (long song in songIds.Distinct())
        {
            if (order.Contains(song))
            {
                if (!move || position is null)
                    continue;
                order.Remove(song);
            }
            added.Add(song);
        }
        int at = position is { } p ? Math.Clamp(p - 1, 0, order.Count) : order.Count;
        order.InsertRange(at, added);
        Write(db, transaction, id, order);
        transaction.Commit();
    }

    public void RemoveFromCollection(long id, IEnumerable<long> songIds)
    {
        var gone = songIds.ToHashSet();
        using var db = Open();
        using var transaction = db.BeginTransaction();
        Write(db, transaction, id, Ordered(db, transaction, id).Where(s => !gone.Contains(s)).ToList());
        transaction.Commit();
    }

    public void SetCollectionSongs(long id, IReadOnlyList<long> songIds)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        Write(db, transaction, id, songIds.Distinct().ToList());
        transaction.Commit();
    }

    public IReadOnlyList<CollectionPlace> PlacesOf(long songId)
    {
        using var db = Open();
        using var query = Command(db, """
            SELECT c.id, c.name, cs.position FROM collection_songs cs JOIN collections c ON c.id = cs.collection_id
            WHERE cs.song_id = $song ORDER BY c.key;
            """, ("$song", songId));
        using var r = query.ExecuteReader();
        var list = new List<CollectionPlace>();
        while (r.Read())
            list.Add(new CollectionPlace(r.GetInt64(0), r.GetString(1), r.GetInt32(2)));
        return list.OrderBy(p => p.Collection, Alphabetical).ToList();
    }

    // Only library songs count, in order; positions are kept from 1 without gaps.
    private static List<long> Ordered(SqliteConnection db, SqliteTransaction? transaction, long id)
    {
        using var query = Command(db, """
            SELECT cs.song_id FROM collection_songs cs JOIN songs s ON s.id = cs.song_id
            WHERE cs.collection_id = $id ORDER BY cs.position, cs.song_id;
            """, ("$id", id));
        query.Transaction = transaction;
        using var r = query.ExecuteReader();
        var list = new List<long>();
        while (r.Read())
            list.Add(r.GetInt64(0));
        return list;
    }

    private static void Write(SqliteConnection db, SqliteTransaction transaction, long id, IReadOnlyList<long> order)
    {
        Run(db, transaction, "DELETE FROM collection_songs WHERE collection_id = $id;", ("$id", id));
        for (int i = 0; i < order.Count; i++)
            Run(db, transaction, "INSERT INTO collection_songs(collection_id, song_id, position) VALUES ($id, $song, $position);",
                ("$id", id), ("$song", order[i]), ("$position", i + 1));
    }

    private static void Renumber(SqliteConnection db, SqliteTransaction transaction, long id) =>
        Write(db, transaction, id, Ordered(db, transaction, id));

    // --- Finding songs -----------------------------------------------------------------------------

    public long? LibrarySongId(string path)
    {
        string full = System.IO.Path.GetFullPath(path);
        using var db = Open();
        using var query = Command(db, """
            SELECT id FROM songs WHERE in_library = 1 AND (path = $path OR origin = $path) ORDER BY id DESC LIMIT 1;
            """, ("$path", full));
        return query.ExecuteScalar() as long?;
    }

    public IReadOnlyDictionary<string, long> SongIdsByContentHash()
    {
        using var db = Open();
        using var query = Command(db, "SELECT id, content FROM songs WHERE in_library = 1 AND content IS NOT NULL ORDER BY id;");
        using var r = query.ExecuteReader();
        var ids = new Dictionary<string, long>(StringComparer.Ordinal);
        while (r.Read())
            ids.TryAdd(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData((byte[])r.GetValue(1))), r.GetInt64(0));
        return ids;
    }

    private static void Run(SqliteConnection db, SqliteTransaction transaction, string sql, params (string Name, object Value)[] parameters)
    {
        using var command = Command(db, sql, parameters);
        command.Transaction = transaction;
        command.ExecuteNonQuery();
    }

    private static object? Scalar(SqliteConnection db, SqliteTransaction transaction, string sql, params (string Name, object Value)[] parameters)
    {
        using var command = Command(db, sql, parameters);
        command.Transaction = transaction;
        return command.ExecuteScalar();
    }
}
