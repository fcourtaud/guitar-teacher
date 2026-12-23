using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using GuitarTeacher.Core.History;
using GuitarTeacher.Core.Songs;
using GuitarTeacher.Interop;

namespace GuitarTeacher.App.Services;

/// <summary>What the song screen knows at the start of a session (lot 17).</summary>
public sealed record ContributorSnapshot(
    Song Song,
    IReadOnlyList<ExpectedForEngine> Expected,
    int TempoPercent,
    string Tolerance,
    double TimingMs,
    double PitchCents,
    bool WaitMode,
    bool CountIn,
    bool Metronome,
    bool Guide,
    bool WithoutCapo,
    int? LoopFromBar,
    int? LoopToBar);

/// <summary>
/// Lot 17, "mode contributeur": while the teacher plays, each session of the song screen is recorded
/// with what is needed to replay it offline (engine/tools/replay_session) and find why a note
/// played right was judged wrong:
/// the raw guitar (prise.wav), the expected events as sent to the engine (attendus.csv), the engine
/// events timed on the recording, transport commands included (evenements.csv), the settings
/// (seance.json, rejeu.txt) and the song file. A session without fault keeps its journal only.
/// Nothing personal: no path, no user name. "Exporter" zips the sessions not sent yet.
/// </summary>
public sealed class ContributorRecorder(
    IAudioEngine engine,
    Func<bool> enabled,
    Func<bool> isAudioOpen,
    Func<double?> latencySeconds,
    Func<double> lowestHz,
    string? folder = null,
    Func<double>? appliedLatency = null)
{
    /// <summary>The recording buffer is allocated up front (about 11.5 MB of memory per minute at 48 kHz).</summary>
    public const double MaxSeconds = 15 * 60;

    /// <summary>Recorded before the song starts, so a replay begins in the same state as live.</summary>
    public const double PreRollSeconds = 0.3;

    /// <summary>Beyond this size on disk, new sessions keep their journal but not their recording.</summary>
    public const long MaxBytes = 2L * 1024 * 1024 * 1024;

    public static string DefaultFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GuitarTeacher", "contributeur");

    public string Folder { get; } = folder ?? DefaultFolder;

    private string SentFolder => Path.Combine(Folder, "envoye");

    private ContributorSnapshot? snapshot;
    private string? sessionFolder;
    private DateTime startedAt;
    private readonly List<GtEvent> events = [];
    // Options changed during the session, with the number of events received before (their place).
    private readonly List<(int Index, GtEvent Event)> options = [];
    private double lastEngineTime;

    /// <summary>True while a session is being recorded.</summary>
    public bool IsActive => snapshot is not null;

    /// <summary>Raised when a session was written (the count of sessions to send changed).</summary>
    public event Action? SessionsChanged;

    /// <summary>Starts recording a session, when the mode is on and the guitar can be recorded.</summary>
    public void SessionStarted(ContributorSnapshot session)
    {
        if (IsActive || !enabled() || !isAudioOpen())
            return;
        try
        {
            if (engine.GetAudioState().Recording)
                return; // "S'enregistrer" or the recorder screen already use the engine's recorder
            string name = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string path = Path.Combine(Folder, name);
            for (int n = 2; Directory.Exists(path); n++)
                path = Path.Combine(Folder, $"{name}-{n}");
            Directory.CreateDirectory(path);
            engine.StartRecording(Path.Combine(path, "prise.wav"), MaxSeconds);
            sessionFolder = path;
        }
        catch (Exception ex) when (ex is EngineException or IOException or UnauthorizedAccessException)
        {
            return; // the session is played as usual, only not recorded
        }
        snapshot = session;
        startedAt = DateTime.Now;
        events.Clear();
        options.Clear();
        lastEngineTime = 0;
    }

    /// <summary>Every engine event (called by the song screen); kept while a session is recorded.</summary>
    public void OnEngineEvent(in GtEvent e)
    {
        if (!IsActive)
            return;
        if (e.TimeSeconds > lastEngineTime)
            lastEngineTime = e.TimeSeconds;
        if (e.Type is GtEventType.NoteOn or GtEventType.NoteOff or GtEventType.Onset or GtEventType.Position
            or GtEventType.Click or GtEventType.Evaluation or GtEventType.Transport)
            events.Add(e);
    }

    /// <summary>Wait mode or tolerances changed during the session (replayed from about this time).</summary>
    public void OptionsChanged(bool waitMode, double timingMs, double pitchCents)
    {
        if (!IsActive)
            return;
        options.Add((events.Count, new GtEvent
        {
            Type = (GtEventType)OptionType,
            Midi = waitMode ? 1 : 0,
            TimeSeconds = lastEngineTime,
            OffsetMs = (float)timingMs,
            Cents = (float)pitchCents,
        }));
    }

    private const int OptionType = 100;

    /// <summary>
    /// Ends the session: <paramref name="record"/> is the session as saved in the history, or null when
    /// nothing was judged (then nothing is kept).
    /// </summary>
    public void SessionEnded(SessionRecord? record)
    {
        if (snapshot is not { } session || sessionFolder is not { } path)
            return;
        snapshot = null;
        sessionFolder = null;
        double recorded = 0;
        double? start = null;
        try
        {
            recorded = engine.StopRecording();
            start = engine.GetRecordStartTime();
        }
        catch (EngineException)
        {
            // No recording written: the journal is still useful.
        }
        try
        {
            if (record is null)
            {
                Directory.Delete(path, recursive: true);
                return;
            }
            int faults = record.Wrong + record.Timing + record.Missed + record.Extra + record.Incomplete;
            string take = Path.Combine(path, "prise.wav");
            string? dropped = faults == 0 ? "séance sans faute : seul le journal est gardé"
                : SizeOnDisk() > MaxBytes ? "plus de 2 Go de séances en attente : seul le journal est gardé"
                : start is null ? "prise non écrite"
                : null;
            if (dropped is not null && File.Exists(take))
                File.Delete(take);
            Write(path, session, record, start ?? 0, recorded, dropped);
            SessionsChanged?.Invoke();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not kept; playing goes on.
        }
    }

    private void Write(string path, ContributorSnapshot session, SessionRecord record, double start, double recorded, string? dropped)
    {
        var song = session.Song;
        var invariant = CultureInfo.InvariantCulture;
        var state = SafeAudioState();
        int blockSize = state?.BufferSize ?? 0;
        double rate = state?.SampleRate ?? 0;

        // Expected events as the engine received them, in the format replay_wait / replay_session read.
        var barOf = song.Events.ToDictionary(e => e.Id, e => e.BarIndex + 1);
        var expected = new StringBuilder("id,time_s,duration_s,techniques,bar,midi\n");
        foreach (var e in session.Expected)
            expected.Append(invariant, $"{e.Id},{e.TimeSeconds:R},{e.DurationSeconds:R},{e.Techniques},{barOf.GetValueOrDefault(e.Id)},{string.Join(' ', e.Midi)}\n");
        File.WriteAllText(Path.Combine(path, "attendus.csv"), expected.ToString());

        // Engine events, timed on the recording (its first sample is 0).
        var journal = new StringBuilder("prise_s,type,midi,position_s,expected_id,result,frequency_hz,cents,level,tempo_ratio,offset_ms,flags\n");
        // In the order received, which is the engine's: a missed note's evaluation carries no time of its own.
        var ordered = new List<GtEvent>(events.Count + options.Count);
        int nextOption = 0;
        for (int i = 0; i <= events.Count; i++)
        {
            while (nextOption < options.Count && options[nextOption].Index == i)
                ordered.Add(options[nextOption++].Event);
            if (i < events.Count)
                ordered.Add(events[i]);
        }
        foreach (var e in ordered)
            journal.Append(invariant,
                $"{e.TimeSeconds - start:0.######},{(int)e.Type},{e.Midi},{e.PositionSeconds:0.######},{e.ExpectedId},{(int)e.Result},{e.FrequencyHz:0.###},{e.Cents:0.##},{e.Level:0.######},{e.TempoRatio:0.####},{e.OffsetMs:0.######},{e.Flags}\n");
        File.WriteAllText(Path.Combine(path, "evenements.csv"), journal.ToString());

        // What the engine took off (lot 29: the driver's round trip when not calibrated): the replay needs it.
        double? calibrated = latencySeconds();
        double latency = appliedLatency?.Invoke() ?? calibrated ?? 0;
        double lowest = lowestHz();
        File.WriteAllText(Path.Combine(path, "rejeu.txt"), string.Create(invariant,
            $"block_size={blockSize}\nsample_rate={rate}\ntiming_ms={session.TimingMs}\npitch_cents={session.PitchCents}\n" +
            $"wait_mode={(session.WaitMode ? 1 : 0)}\nlatency_s={latency:R}\nlowest_hz={lowest:R}\n"));

        string extension = Path.GetExtension(song.SourcePath);
        string songCopy = "morceau" + extension;
        if (File.Exists(song.SourcePath))
            File.Copy(song.SourcePath, Path.Combine(path, songCopy), overwrite: true);

        var manifest = new
        {
            format = 1,
            enregistre_le = startedAt.ToString("yyyy-MM-dd HH:mm:ss", invariant),
            duree_s = Math.Round(record.DurationSeconds, 1),
            appli = typeof(ContributorRecorder).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                    ?? typeof(ContributorRecorder).Assembly.GetName().Version?.ToString(),
            moteur = SafeVersion(),
            morceau = new { titre = song.Title, artiste = song.Artist, fichier = songCopy, capo = song.Capo },
            audio = new
            {
                pilote = state?.Type,
                entree = state?.Input,
                sortie = state?.Output,
                canal = state?.InputChannel,
                frequence = rate,
                tampon = blockSize,
                latence_calibree_ms = calibrated is { } c ? Math.Round(c * 1000, 1) : (double?)null,
                latence_appliquee_ms = Math.Round(latency * 1000, 1),
                latence_annoncee_ms = state is null ? (double?)null : Math.Round(state.RoundTripMs, 1),
                frequence_la_plus_basse_hz = Math.Round(lowest, 2),
            },
            reglages = new
            {
                tempo_pourcent = session.TempoPercent,
                precision = session.Tolerance,
                tolerance_ms = session.TimingMs,
                tolerance_cents = session.PitchCents,
                mode_attente = session.WaitMode,
                decompte = session.CountIn,
                metronome = session.Metronome,
                entendre_la_partition = session.Guide,
                sans_capo = session.WithoutCapo,
                boucle = session.LoopFromBar is { } from ? new { de = from, a = session.LoopToBar } : null,
                options_changees_en_cours = options.Count,
            },
            prise = new
            {
                fichier = dropped is null ? "prise.wav" : null,
                secondes = Math.Round(recorded, 2),
                tronquee = recorded >= MaxSeconds - 0.5,
                absente_parce_que = dropped,
            },
            resultat = new
            {
                score = Math.Round(record.Score, 1),
                justes = record.Correct,
                fausses = record.Wrong,
                decalees = record.Timing,
                oubliees = record.Missed,
                en_trop = record.Extra,
                accords_incomplets = record.Incomplete,
                fautes = record.Faults.Select(f => new
                {
                    mesure = f.BarIndex + 1,
                    attendu = f.ExpectedId,
                    type = f.Kind.ToString(),
                    ecart_ms = Math.Round(f.OffsetMs, 1),
                    note_jouee = f.PlayedMidi,
                    position_s = Math.Round(f.Position, 3),
                }),
            },
        };
        File.WriteAllText(Path.Combine(path, "seance.json"), JsonSerializer.Serialize(manifest, ManifestJson));
    }

    private static readonly JsonSerializerOptions ManifestJson = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private AudioState? SafeAudioState()
    {
        try
        {
            return engine.GetAudioState();
        }
        catch (EngineException)
        {
            return null;
        }
    }

    private static string? SafeVersion()
    {
        try
        {
            return Engine.Version;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return null; // tests without the engine
        }
    }

    /// <summary>The sessions written and not sent yet.</summary>
    public IReadOnlyList<string> PendingSessions() =>
        Directory.Exists(Folder)
            ? Directory.GetDirectories(Folder)
                .Where(d => !string.Equals(Path.GetFullPath(d), Path.GetFullPath(SentFolder), StringComparison.OrdinalIgnoreCase)
                            && File.Exists(Path.Combine(d, "seance.json")))
                .OrderBy(d => d, StringComparer.Ordinal)
                .ToList()
            : [];

    private long SizeOnDisk() =>
        Directory.Exists(Folder)
            ? new DirectoryInfo(Folder).EnumerateFiles("*", SearchOption.AllDirectories)
                .Where(f => !f.FullName.StartsWith(SentFolder, StringComparison.OrdinalIgnoreCase))
                .Sum(f => f.Length)
            : 0;

    /// <summary>
    /// Zips the sessions not sent yet into <paramref name="destination"/> (a folder), then moves them to
    /// "envoye". Returns the zip's path, or null when there is nothing to send.
    /// </summary>
    public string? Export(string destination)
    {
        var sessions = PendingSessions();
        if (sessions.Count == 0)
            return null;
        Directory.CreateDirectory(destination);
        string zip = Path.Combine(destination, $"GuitarTeacher-contributeur-{DateTime.Now:yyyyMMdd-HHmm}.zip");
        for (int n = 2; File.Exists(zip); n++)
            zip = Path.Combine(destination, $"GuitarTeacher-contributeur-{DateTime.Now:yyyyMMdd-HHmm}-{n}.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            foreach (var session in sessions)
                foreach (var file in Directory.GetFiles(session))
                    archive.CreateEntryFromFile(file, $"{Path.GetFileName(session)}/{Path.GetFileName(file)}", CompressionLevel.Optimal);
        }
        foreach (var session in sessions)
            MoveToSent(session);
        SessionsChanged?.Invoke();
        return zip;
    }

    /// <summary>
    /// Lot 21: the zip of one session for the depot, its files at the root of the archive (the depot
    /// accepts nothing else). Written to <paramref name="zipPath"/>.
    /// </summary>
    public static void ZipSession(string session, string zipPath)
    {
        using var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create);
        foreach (var file in Directory.GetFiles(session))
            archive.CreateEntryFromFile(file, Path.GetFileName(file), CompressionLevel.Optimal);
    }

    /// <summary>Lot 21: one session received by the depot goes to "envoye", as after an export.</summary>
    public void MarkSent(string session)
    {
        MoveToSent(session);
        SessionsChanged?.Invoke();
    }

    private void MoveToSent(string session)
    {
        Directory.CreateDirectory(SentFolder);
        string target = Path.Combine(SentFolder, Path.GetFileName(session));
        if (!Directory.Exists(target) && Directory.Exists(session))
            Directory.Move(session, target);
    }
}
