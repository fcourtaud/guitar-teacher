using GuitarTeacher.Core.Evaluation;
using Microsoft.Data.Sqlite;

namespace GuitarTeacher.Core.History;

/// <summary>A song known to the history.</summary>
public sealed record SongSummary(long Id, string Title, string Path, int Sessions, double BestScore, DateTime? LastPlayed);

/// <summary>One recorded playing session.</summary>
public sealed record SessionRecord
{
    public long Id { get; init; }
    public DateTime StartedAt { get; init; }
    public double DurationSeconds { get; init; }
    public int TempoPercent { get; init; } = 100;
    public string Tolerance { get; init; } = "Normal";
    public bool WaitMode { get; init; }
    public int? LoopFromBar { get; init; }
    public int? LoopToBar { get; init; }
    public double Score { get; init; }
    public int Correct { get; init; }
    public int Wrong { get; init; }
    public int Timing { get; init; }
    public int Missed { get; init; }
    public int Extra { get; init; }
    public int Incomplete { get; init; }

    /// <summary>Lot 19: the last bar judged (number as printed, from 1); null for sessions saved before.</summary>
    public int? LastBar { get; init; }

    public IReadOnlyList<FaultRecord> Faults { get; init; } = [];

    /// <summary>Lot 27: the laps of the practice loop played in this session (empty without a loop).</summary>
    public IReadOnlyList<LapRecord> Laps { get; init; } = [];
}

/// <summary>One fault of a session: the expected event (or -1 for an extra), its bar, kind and offsets.</summary>
public sealed record FaultRecord(int ExpectedId, int BarIndex, FaultKind Kind, double OffsetMs, int PlayedMidi, double Position);

/// <summary>Faults gathered on one bar (number as printed, from 1).</summary>
public sealed record BarFaults(int Bar, int Total, int Wrong, int Timing, int Missed, int Extra, int Incomplete);

/// <summary>Where sessions, faults and per-song sounds are kept (fakeable in tests).</summary>
public interface IHistory
{
    long EnsureSong(string path, string title, string source);
    long SaveSession(long songId, SessionRecord session);
    IReadOnlyList<SongSummary> Songs();
    IReadOnlyList<SessionRecord> Sessions(long songId);
    IReadOnlyList<BarFaults> MostMissedBars(long songId, int count);
    byte[]? GetPreset(string songPath);
    void SetPreset(string songPath, string title, byte[] state);
}

/// <summary>A song of the library, with what the history knows of it.</summary>
public sealed record LibrarySong(long Id, string Title, string Artist, string FileName, string Format, DateTime AddedAt,
                                 int Sessions, double BestScore, DateTime? LastPlayed)
{
    /// <summary>Lot 25: its tags, as first typed, in alphabetical order.</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];
}

/// <summary>
/// The song library: the files themselves are kept in the local database, so a song stays playable
/// when its original file moves or disappears. A song keeps one identity, shared with its history.
/// </summary>
public interface ISongLibrary
{
    /// <summary>Adds (or updates) the song read from <paramref name="filePath"/>; returns the path to play it from.</summary>
    string Add(string filePath, string title, string artist);

    IReadOnlyList<LibrarySong> Library();

    /// <summary>The file to play a library song from, written back from the database when missing.</summary>
    string? PathOf(long id);

    /// <summary>Takes a song out of the library; its file and history stay in the database.</summary>
    void Remove(long id);

    /// <summary>
    /// Lot 23: deletes a song and everything played on it (sessions, faults, its kept sound), in one
    /// transaction. No file is touched. Returns the paths it was played from (library copy, original
    /// file) so an open song screen can let it go, or null when the song is unknown.
    /// </summary>
    (string Path, string? Origin)? Delete(long id);

    /// <summary>The user's own file a library song was added from, when it still exists.</summary>
    string? OriginOf(long id);

    /// <summary>SHA-256 (lower-case hex) of the content of every song in the library, to spot an import already there.</summary>
    IReadOnlySet<string> ContentHashes();
}

/// <summary>
/// SQLite history (lot 9) and song library: songs (title, source, path, Guitar Rig preset, and for the
/// library the file's content), sessions (song, date, tempo, score and counts) and faults (session,
/// expected event, kind, offset, bar). A library song is played from a copy of its stored content in
/// the "bibliotheque" folder next to the database; that copy's path is the song's identity.
/// </summary>
public sealed partial class HistoryStore : IHistory, ISongLibrary, ILibraryShelves
{
    public static string DefaultPath { get; } = System.IO.Path.Combine(Settings.AppDataFolder.Root, "guitar-teacher.db");

    private readonly string connectionString;

    /// <summary>Where library songs are written back to be played.</summary>
    public string LibraryDirectory { get; }

    public HistoryStore(string path)
    {
        string full = System.IO.Path.GetFullPath(path);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        LibraryDirectory = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(full)!, "bibliotheque");
        connectionString = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString();
        BackUpBeforeLibraryColumns(full);
        using var db = Open();
        Execute(db, """
            CREATE TABLE IF NOT EXISTS songs (
                id INTEGER PRIMARY KEY,
                title TEXT NOT NULL,
                source TEXT NOT NULL,
                path TEXT NOT NULL UNIQUE,
                guitar_rig_preset BLOB);
            CREATE TABLE IF NOT EXISTS sessions (
                id INTEGER PRIMARY KEY,
                song_id INTEGER NOT NULL REFERENCES songs(id),
                started_at TEXT NOT NULL,
                duration_s REAL NOT NULL,
                tempo_percent INTEGER NOT NULL,
                tolerance TEXT NOT NULL,
                wait_mode INTEGER NOT NULL,
                loop_from INTEGER,
                loop_to INTEGER,
                score REAL NOT NULL,
                correct INTEGER NOT NULL, wrong INTEGER NOT NULL, timing INTEGER NOT NULL,
                missed INTEGER NOT NULL, extra INTEGER NOT NULL, incomplete INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS faults (
                id INTEGER PRIMARY KEY,
                session_id INTEGER NOT NULL REFERENCES sessions(id),
                expected_id INTEGER NOT NULL,
                bar INTEGER NOT NULL,
                kind TEXT NOT NULL,
                offset_ms REAL NOT NULL,
                played_midi INTEGER NOT NULL,
                position_s REAL NOT NULL);
            CREATE INDEX IF NOT EXISTS sessions_song ON sessions(song_id);
            CREATE INDEX IF NOT EXISTS faults_session ON faults(session_id);
            """);
        // Library columns, added to a database made before the library.
        var columns = Columns(db, "songs");
        foreach (var (name, type) in LibraryColumns)
            if (!columns.Contains(name))
                Execute(db, $"ALTER TABLE songs ADD COLUMN {name} {type};");
        // Lot 19: where a session stopped (to resume there); empty for the sessions saved before.
        if (!Columns(db, "sessions").Contains("last_bar"))
            Execute(db, "ALTER TABLE sessions ADD COLUMN last_bar INTEGER;");
        // Lot 25: tags and collections, in tables of their own (nothing changes in the older ones).
        CreateShelves(db);
        // Lot 27: the laps of a loop, in a table of their own (nothing changes in the older ones).
        Execute(db, """
            CREATE TABLE IF NOT EXISTS laps (
                id INTEGER PRIMARY KEY,
                session_id INTEGER NOT NULL REFERENCES sessions(id),
                number INTEGER NOT NULL,
                complete INTEGER NOT NULL,
                score REAL NOT NULL,
                correct INTEGER NOT NULL, judged INTEGER NOT NULL, wrong INTEGER NOT NULL, timing INTEGER NOT NULL,
                missed INTEGER NOT NULL, extra INTEGER NOT NULL, incomplete INTEGER NOT NULL,
                tempo_percent INTEGER NOT NULL,
                wait_mode INTEGER NOT NULL,
                loop_start_s REAL NOT NULL, loop_end_s REAL NOT NULL,
                from_bar INTEGER NOT NULL, to_bar INTEGER NOT NULL, from_beat INTEGER, to_beat INTEGER);
            CREATE INDEX IF NOT EXISTS laps_session ON laps(session_id);
            """);
    }

    private static readonly (string Name, string Type)[] LibraryColumns =
    [
        ("artist", "TEXT"), ("file_name", "TEXT"), ("origin", "TEXT"), ("content", "BLOB"), ("added_at", "TEXT"),
        ("in_library", "INTEGER NOT NULL DEFAULT 0"),
    ];

    // The user's history is precious: before its schema changes, a copy is kept next to it.
    private void BackUpBeforeLibraryColumns(string path)
    {
        if (!File.Exists(path) || new FileInfo(path).Length == 0)
            return;
        using (var db = Open())
        {
            var columns = Columns(db, "songs");
            if (columns.Count == 0 || columns.Contains("in_library"))
                return;
        }
        string copy = System.IO.Path.ChangeExtension(path, ".avant-bibliotheque.db");
        if (!File.Exists(copy))
            File.Copy(path, copy);
    }

    private static HashSet<string> Columns(SqliteConnection db, string table)
    {
        using var query = db.CreateCommand();
        query.CommandText = $"PRAGMA table_info({table});";
        using var r = query.ExecuteReader();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (r.Read())
            names.Add(r.GetString(1));
        return names;
    }

    // --- Library -------------------------------------------------------------------------------------

    public string Add(string filePath, string title, string artist)
    {
        string full = System.IO.Path.GetFullPath(filePath);
        byte[] content = File.ReadAllBytes(full);
        string fileName = System.IO.Path.GetFileName(full);
        string source = System.IO.Path.GetExtension(full).TrimStart('.').ToLowerInvariant();
        string now = DateTime.Now.ToString("O");
        Directory.CreateDirectory(LibraryDirectory);

        using var db = Open();
        using var transaction = db.BeginTransaction();
        // The same song: the library copy itself, the file it came from, or a song the history already knows.
        long? id = null;
        string? origin = null;
        using (var find = Command(db, """
            SELECT id, origin FROM songs WHERE path = $path OR origin = $path
            ORDER BY in_library DESC, id LIMIT 1;
            """, ("$path", full)))
        {
            find.Transaction = transaction;
            using var r = find.ExecuteReader();
            if (r.Read())
            {
                id = r.GetInt64(0);
                origin = r.IsDBNull(1) ? null : r.GetString(1);
            }
        }
        if (id is null)
        {
            using var insert = Command(db, """
                INSERT INTO songs(title, source, path) VALUES ($title, $source, $temp);
                SELECT last_insert_rowid();
                """, ("$title", title), ("$source", source), ("$temp", "en-cours:" + Guid.NewGuid()));
            insert.Transaction = transaction;
            id = (long)insert.ExecuteScalar()!;
        }

        bool inLibraryFolder = IsInLibrary(full);
        string libraryPath = inLibraryFolder ? full : System.IO.Path.Combine(LibraryDirectory, $"{id}-{fileName}");
        if (!inLibraryFolder)
            File.WriteAllBytes(libraryPath, content);
        using (var update = Command(db, """
            UPDATE songs SET path = $path, title = $title, artist = $artist, source = $source, file_name = $file,
                origin = $origin, content = $content, in_library = 1, added_at = COALESCE(added_at, $now)
            WHERE id = $id;
            """, ("$path", libraryPath), ("$title", title), ("$artist", artist), ("$source", source),
            ("$file", inLibraryFolder ? (object)DBNull.Value : fileName), ("$origin", (object?)(inLibraryFolder ? origin : full) ?? DBNull.Value),
            ("$content", content), ("$now", now), ("$id", id.Value)))
        {
            update.Transaction = transaction;
            update.ExecuteNonQuery();
        }
        if (inLibraryFolder)
        {
            // Re-adding the copy itself keeps its original file name.
            using var keep = Command(db, "UPDATE songs SET file_name = COALESCE(file_name, $file) WHERE id = $id;",
                                     ("$file", fileName), ("$id", id.Value));
            keep.Transaction = transaction;
            keep.ExecuteNonQuery();
        }
        transaction.Commit();
        return libraryPath;
    }

    private bool IsInLibrary(string fullPath) =>
        string.Equals(System.IO.Path.GetDirectoryName(fullPath), System.IO.Path.GetFullPath(LibraryDirectory), StringComparison.OrdinalIgnoreCase);

    public IReadOnlyList<LibrarySong> Library()
    {
        using var db = Open();
        using var query = Command(db, """
            SELECT s.id, s.title, COALESCE(s.artist, ''), COALESCE(s.file_name, ''), s.source, COALESCE(s.added_at, ''),
                   COUNT(x.id), COALESCE(MAX(x.score), 0), MAX(x.started_at)
            FROM songs s LEFT JOIN sessions x ON x.song_id = s.id
            WHERE s.in_library = 1
            GROUP BY s.id
            ORDER BY COALESCE(MAX(x.started_at), s.added_at) DESC;
            """);
        var tags = TagsBySong(db);
        using var r = query.ExecuteReader();
        var list = new List<LibrarySong>();
        while (r.Read())
        {
            long id = r.GetInt64(0);
            list.Add(new LibrarySong(id, r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4),
                                     ParseDate(r.GetString(5)) ?? DateTime.MinValue, r.GetInt32(6), r.GetDouble(7),
                                     r.IsDBNull(8) ? null : ParseDate(r.GetString(8)))
            { Tags = tags.TryGetValue(id, out var own) ? own : [] });
        }
        return list;
    }

    public string? PathOf(long id)
    {
        using var db = Open();
        using var query = Command(db, "SELECT path, content FROM songs WHERE id = $id;", ("$id", id));
        using var r = query.ExecuteReader();
        if (!r.Read())
            return null;
        string path = r.GetString(0);
        if (!File.Exists(path) && !r.IsDBNull(1))
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, (byte[])r.GetValue(1));
        }
        return File.Exists(path) ? path : null;
    }

    public void Remove(long id)
    {
        using var db = Open();
        using var update = Command(db, "UPDATE songs SET in_library = 0 WHERE id = $id;", ("$id", id));
        update.ExecuteNonQuery();
    }

    public (string Path, string? Origin)? Delete(long id)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        (string Path, string? Origin)? song = null;
        using (var find = Command(db, "SELECT path, origin FROM songs WHERE id = $id;", ("$id", id)))
        {
            find.Transaction = transaction;
            using var r = find.ExecuteReader();
            if (r.Read())
                song = (r.GetString(0), r.IsDBNull(1) ? null : r.GetString(1));
        }
        if (song is null)
            return null;
        // Lot 25: its tags and its places in the collections (the others close the gap), unused tags.
        var collections = new List<long>();
        using (var places = Command(db, "SELECT collection_id FROM collection_songs WHERE song_id = $id;", ("$id", id)))
        {
            places.Transaction = transaction;
            using var r = places.ExecuteReader();
            while (r.Read())
                collections.Add(r.GetInt64(0));
        }
        // Faults, then sessions (with their last bar), then the song itself (content and kept sound).
        foreach (string sql in new[]
                 {
                     "DELETE FROM song_tags WHERE song_id = $id;",
                     "DELETE FROM collection_songs WHERE song_id = $id;",
                     "DELETE FROM faults WHERE session_id IN (SELECT id FROM sessions WHERE song_id = $id);",
                     "DELETE FROM laps WHERE session_id IN (SELECT id FROM sessions WHERE song_id = $id);",
                     "DELETE FROM sessions WHERE song_id = $id;",
                     "DELETE FROM songs WHERE id = $id;",
                 })
        {
            using var delete = Command(db, sql, ("$id", id));
            delete.Transaction = transaction;
            delete.ExecuteNonQuery();
        }
        foreach (long collection in collections)
            Renumber(db, transaction, collection);
        PruneTags(db, transaction);
        transaction.Commit();
        return song;
    }

    public string? OriginOf(long id)
    {
        using var db = Open();
        using var query = Command(db, "SELECT origin FROM songs WHERE id = $id;", ("$id", id));
        return query.ExecuteScalar() is string origin && File.Exists(origin) ? origin : null;
    }

    public IReadOnlySet<string> ContentHashes()
    {
        using var db = Open();
        using var query = Command(db, "SELECT content FROM songs WHERE in_library = 1 AND content IS NOT NULL;");
        using var r = query.ExecuteReader();
        var hashes = new HashSet<string>(StringComparer.Ordinal);
        while (r.Read())
            hashes.Add(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData((byte[])r.GetValue(0))));
        return hashes;
    }

    /// <summary>
    /// Puts into the library the songs already played whose file still exists (first start with the
    /// library). Returns how many were added.
    /// </summary>
    public int AdoptPlayedSongs()
    {
        var candidates = new List<(string Path, string Title)>();
        using (var db = Open())
        using (var query = Command(db, """
            SELECT DISTINCT s.path, s.title FROM songs s JOIN sessions x ON x.song_id = s.id
            WHERE s.in_library = 0 AND s.content IS NULL;
            """))
        using (var r = query.ExecuteReader())
            while (r.Read())
                candidates.Add((r.GetString(0), r.GetString(1)));
        int added = 0;
        foreach (var (path, title) in candidates)
            if (File.Exists(path))
            {
                Add(path, title, "");
                added++;
            }
        return added;
    }

    private static DateTime? ParseDate(string text) =>
        DateTime.TryParse(text, null, System.Globalization.DateTimeStyles.RoundtripKind, out var date) ? date : null;

    public long EnsureSong(string path, string title, string source)
    {
        using var db = Open();
        // A file kept in the library is the same song as its library copy: one history for both.
        using (var kept = Command(db, "SELECT id FROM songs WHERE origin = $path AND path <> $path LIMIT 1;", ("$path", path)))
            if (kept.ExecuteScalar() is long id)
                return id;
        using var insert = Command(db, """
            INSERT INTO songs(title, source, path) VALUES ($title, $source, $path)
            ON CONFLICT(path) DO UPDATE SET title = excluded.title, source = excluded.source;
            SELECT id FROM songs WHERE path = $path;
            """, ("$title", title), ("$source", source), ("$path", path));
        return (long)insert.ExecuteScalar()!;
    }

    public long SaveSession(long songId, SessionRecord s)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        using var insert = Command(db, """
            INSERT INTO sessions(song_id, started_at, duration_s, tempo_percent, tolerance, wait_mode, loop_from, loop_to,
                                 score, correct, wrong, timing, missed, extra, incomplete, last_bar)
            VALUES ($song, $at, $duration, $tempo, $tolerance, $wait, $from, $to, $score, $correct, $wrong, $timing, $missed, $extra, $incomplete, $last);
            SELECT last_insert_rowid();
            """,
            ("$song", songId), ("$at", s.StartedAt.ToString("O")), ("$duration", s.DurationSeconds), ("$tempo", s.TempoPercent),
            ("$tolerance", s.Tolerance), ("$wait", s.WaitMode ? 1 : 0), ("$from", (object?)s.LoopFromBar ?? DBNull.Value),
            ("$to", (object?)s.LoopToBar ?? DBNull.Value), ("$score", s.Score), ("$correct", s.Correct), ("$wrong", s.Wrong),
            ("$timing", s.Timing), ("$missed", s.Missed), ("$extra", s.Extra), ("$incomplete", s.Incomplete),
            ("$last", (object?)s.LastBar ?? DBNull.Value));
        insert.Transaction = transaction;
        long id = (long)insert.ExecuteScalar()!;

        foreach (var f in s.Faults)
        {
            using var fault = Command(db, """
                INSERT INTO faults(session_id, expected_id, bar, kind, offset_ms, played_midi, position_s)
                VALUES ($session, $expected, $bar, $kind, $offset, $played, $position);
                """,
                ("$session", id), ("$expected", f.ExpectedId), ("$bar", f.BarIndex), ("$kind", f.Kind.ToString()),
                ("$offset", f.OffsetMs), ("$played", f.PlayedMidi), ("$position", f.Position));
            fault.Transaction = transaction;
            fault.ExecuteNonQuery();
        }
        foreach (var l in s.Laps)
        {
            using var lap = Command(db, """
                INSERT INTO laps(session_id, number, complete, score, correct, judged, wrong, timing, missed, extra, incomplete,
                                 tempo_percent, wait_mode, loop_start_s, loop_end_s, from_bar, to_bar, from_beat, to_beat)
                VALUES ($session, $number, $complete, $score, $correct, $judged, $wrong, $timing, $missed, $extra, $incomplete,
                        $tempo, $wait, $start, $end, $fromBar, $toBar, $fromBeat, $toBeat);
                """,
                ("$session", id), ("$number", l.Number), ("$complete", l.Complete ? 1 : 0), ("$score", l.Score),
                ("$correct", l.Correct), ("$judged", l.Judged), ("$wrong", l.Wrong), ("$timing", l.Timing), ("$missed", l.Missed),
                ("$extra", l.Extra), ("$incomplete", l.Incomplete), ("$tempo", l.TempoPercent), ("$wait", l.WaitMode ? 1 : 0),
                ("$start", l.LoopStart), ("$end", l.LoopEnd), ("$fromBar", l.FromBar), ("$toBar", l.ToBar),
                ("$fromBeat", (object?)l.FromBeat ?? DBNull.Value), ("$toBeat", (object?)l.ToBeat ?? DBNull.Value));
            lap.Transaction = transaction;
            lap.ExecuteNonQuery();
        }
        transaction.Commit();
        return id;
    }

    public IReadOnlyList<SongSummary> Songs()
    {
        using var db = Open();
        using var query = Command(db, """
            SELECT s.id, s.title, s.path, COUNT(x.id), COALESCE(MAX(x.score), 0), MAX(x.started_at)
            FROM songs s LEFT JOIN sessions x ON x.song_id = s.id
            GROUP BY s.id HAVING COUNT(x.id) > 0
            ORDER BY MAX(x.started_at) DESC;
            """);
        using var r = query.ExecuteReader();
        var list = new List<SongSummary>();
        while (r.Read())
            list.Add(new SongSummary(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetInt32(3), r.GetDouble(4),
                                     r.IsDBNull(5) ? null : DateTime.Parse(r.GetString(5), null, System.Globalization.DateTimeStyles.RoundtripKind)));
        return list;
    }

    public IReadOnlyList<SessionRecord> Sessions(long songId)
    {
        using var db = Open();
        using var query = Command(db, """
            SELECT id, started_at, duration_s, tempo_percent, tolerance, wait_mode, loop_from, loop_to,
                   score, correct, wrong, timing, missed, extra, incomplete, last_bar
            FROM sessions WHERE song_id = $song ORDER BY started_at;
            """, ("$song", songId));
        using var r = query.ExecuteReader();
        var list = new List<SessionRecord>();
        while (r.Read())
            list.Add(new SessionRecord
            {
                Id = r.GetInt64(0),
                StartedAt = DateTime.Parse(r.GetString(1), null, System.Globalization.DateTimeStyles.RoundtripKind),
                DurationSeconds = r.GetDouble(2), TempoPercent = r.GetInt32(3), Tolerance = r.GetString(4),
                WaitMode = r.GetInt32(5) != 0, LoopFromBar = r.IsDBNull(6) ? null : r.GetInt32(6),
                LoopToBar = r.IsDBNull(7) ? null : r.GetInt32(7), Score = r.GetDouble(8), Correct = r.GetInt32(9),
                Wrong = r.GetInt32(10), Timing = r.GetInt32(11), Missed = r.GetInt32(12), Extra = r.GetInt32(13),
                Incomplete = r.GetInt32(14), LastBar = r.IsDBNull(15) ? null : r.GetInt32(15),
            });
        r.Close();
        if (list.Count == 0)
            return list;
        // Lot 27: the laps of the loop, attached to their sessions.
        var laps = new Dictionary<long, List<LapRecord>>();
        using var lapQuery = Command(db, """
            SELECT l.session_id, l.number, l.complete, l.score, l.correct, l.judged, l.wrong, l.timing, l.missed, l.extra,
                   l.incomplete, l.tempo_percent, l.wait_mode, l.loop_start_s, l.loop_end_s, l.from_bar, l.to_bar, l.from_beat, l.to_beat
            FROM laps l JOIN sessions s ON s.id = l.session_id
            WHERE s.song_id = $song ORDER BY l.session_id, l.number;
            """, ("$song", songId));
        using (var lr = lapQuery.ExecuteReader())
            while (lr.Read())
            {
                long session = lr.GetInt64(0);
                if (!laps.TryGetValue(session, out var of))
                    laps[session] = of = [];
                of.Add(new LapRecord
                {
                    Number = lr.GetInt32(1), Complete = lr.GetInt32(2) != 0, Score = lr.GetDouble(3), Correct = lr.GetInt32(4),
                    Judged = lr.GetInt32(5), Wrong = lr.GetInt32(6), Timing = lr.GetInt32(7), Missed = lr.GetInt32(8),
                    Extra = lr.GetInt32(9), Incomplete = lr.GetInt32(10), TempoPercent = lr.GetInt32(11), WaitMode = lr.GetInt32(12) != 0,
                    LoopStart = lr.GetDouble(13), LoopEnd = lr.GetDouble(14), FromBar = lr.GetInt32(15), ToBar = lr.GetInt32(16),
                    FromBeat = lr.IsDBNull(17) ? null : lr.GetInt32(17), ToBeat = lr.IsDBNull(18) ? null : lr.GetInt32(18),
                });
            }
        return laps.Count == 0 ? list : list.Select(x => laps.TryGetValue(x.Id, out var of) ? x with { Laps = of } : x).ToList();
    }

    public IReadOnlyList<BarFaults> MostMissedBars(long songId, int count)
    {
        using var db = Open();
        using var query = Command(db, """
            SELECT f.bar, COUNT(*),
                   SUM(f.kind = 'WrongNote'), SUM(f.kind IN ('Early', 'Late')), SUM(f.kind = 'Missed'),
                   SUM(f.kind = 'Extra'), SUM(f.kind = 'IncompleteChord')
            FROM faults f JOIN sessions s ON s.id = f.session_id
            WHERE s.song_id = $song AND f.bar >= 0
            GROUP BY f.bar ORDER BY COUNT(*) DESC, f.bar LIMIT $count;
            """, ("$song", songId), ("$count", count));
        using var r = query.ExecuteReader();
        var list = new List<BarFaults>();
        while (r.Read())
            list.Add(new BarFaults(r.GetInt32(0) + 1, r.GetInt32(1), r.GetInt32(2), r.GetInt32(3), r.GetInt32(4), r.GetInt32(5), r.GetInt32(6)));
        return list;
    }

    public byte[]? GetPreset(string songPath)
    {
        using var db = Open();
        using var query = Command(db, "SELECT guitar_rig_preset FROM songs WHERE path = $path;", ("$path", songPath));
        return query.ExecuteScalar() as byte[];
    }

    public void SetPreset(string songPath, string title, byte[] state)
    {
        EnsureSong(songPath, title, System.IO.Path.GetExtension(songPath).TrimStart('.'));
        using var db = Open();
        using var update = Command(db, "UPDATE songs SET guitar_rig_preset = $state WHERE path = $path;", ("$state", state), ("$path", songPath));
        update.ExecuteNonQuery();
    }

    private SqliteConnection Open()
    {
        var db = new SqliteConnection(connectionString);
        db.Open();
        return db;
    }

    private static void Execute(SqliteConnection db, string sql)
    {
        using var command = db.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static SqliteCommand Command(SqliteConnection db, string sql, params (string Name, object Value)[] parameters)
    {
        var command = db.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        return command;
    }
}
