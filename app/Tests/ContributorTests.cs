using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using GuitarTeacher.App.Services;
using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Evaluation;
using GuitarTeacher.Core.History;
using GuitarTeacher.Core.Settings;
using GuitarTeacher.Core.Songs;
using GuitarTeacher.Interop;

namespace GuitarTeacher.Tests;

/// <summary>Lot 17: the contributor mode records each session with what is needed to replay it.</summary>
public sealed class ContributorTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "gt-contrib-" + Guid.NewGuid().ToString("N"));
    private string Folder => Path.Combine(dir, "contributeur");

    public ContributorTests() => Directory.CreateDirectory(dir);

    public void Dispose()
    {
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }

    /// <summary>Records into the file it is given, as the engine does; its clock starts at 12.5 s.</summary>
    private sealed class FakeEngine : IAudioEngine
    {
        public string? RecordingPath;
        public bool Recording;

        public IReadOnlyList<DeviceTypeInfo> ListDevices() => [];
        public void OpenAudio(string type, string input, string output, int inputChannel, int sampleRate, int bufferSize) { }
        public void CloseAudio() { }
        public AudioState GetAudioState() => new()
        {
            Open = true, Type = "ASIO", Input = "Focusrite USB ASIO", Output = "Focusrite USB ASIO", InputChannel = 1,
            SampleRate = 48000, BufferSize = 128, Recording = Recording,
        };
        public void SetMonitoring(bool on) { }
        public void ShowDriverPanel() { }
        public void SimulateInput(string? wavPath) { }
        public void StartRecording(string wavPath, double maxSeconds) { RecordingPath = wavPath; Recording = true; }
        public double StopRecording()
        {
            Recording = false;
            File.WriteAllBytes(RecordingPath!, [1, 2, 3]);
            return 42.0;
        }
        public double? GetRecordStartTime() => 12.5;
        public void SetLatencyCompensation(double seconds) { }
    }

    private (ContributorRecorder Recorder, FakeEngine Engine, Song Song) Create(bool enabled = true)
    {
        var engine = new FakeEngine();
        var recorder = new ContributorRecorder(engine, () => enabled, () => true, () => -0.0407, () => 61.7, Folder);
        return (recorder, engine, SongLoader.Load(Assets.Tab("exemple.tex")));
    }

    private static ContributorSnapshot Snapshot(Song song) => new(
        song, song.Events.Select(e => new ExpectedForEngine(e.Id, e.TimeSeconds, e.DurationSeconds, e.Notes.Select(n => n.Midi).ToList(), (int)e.Techniques)).ToList(),
        80, "Normal", 80, 30, WaitMode: false, CountIn: true, Metronome: true, Guide: false, WithoutCapo: false, LoopFromBar: null, LoopToBar: null);

    private static GtEvent Event(GtEventType type, double time, int midi = 0, double position = 0) =>
        new() { Type = type, TimeSeconds = time, Midi = midi, PositionSeconds = position, ExpectedId = -1 };

    private static SessionRecord Record(int wrong) => new()
    {
        StartedAt = DateTime.Now, DurationSeconds = 42, TempoPercent = 80, Score = wrong == 0 ? 100 : 80, Correct = 4, Wrong = wrong,
        Faults = wrong == 0 ? [] : [new FaultRecord(3, 1, FaultKind.WrongNote, 12.0, 45, 3.5)],
    };

    [Fact]
    public void ASessionWithAFault_KeepsItsTake_TheExpectedEvents_AndTheJournalTimedOnTheTake()
    {
        var (recorder, engine, song) = Create();
        recorder.SessionStarted(Snapshot(song));
        Assert.True(recorder.IsActive);
        Assert.True(engine.Recording);
        recorder.OnEngineEvent(Event(GtEventType.Transport, 12.5, midi: 3, position: -3.0)); // seek to the count-in
        recorder.OnEngineEvent(Event(GtEventType.Transport, 12.5, midi: 1));                // play
        recorder.OnEngineEvent(Event(GtEventType.Pitch, 13.0));                              // the tuner's: not kept
        recorder.OnEngineEvent(Event(GtEventType.NoteOn, 16.25, midi: 40, position: 0.01));
        recorder.OnEngineEvent(new GtEvent { Type = GtEventType.Evaluation, TimeSeconds = 16.3, ExpectedId = 1, Result = GtResult.Correct, Midi = 40 });

        recorder.SessionEnded(Record(wrong: 1));

        Assert.False(recorder.IsActive);
        string session = Assert.Single(recorder.PendingSessions());
        Assert.Equal([1, 2, 3], File.ReadAllBytes(Path.Combine(session, "prise.wav")));
        Assert.True(File.Exists(Path.Combine(session, "morceau.tex")));

        var expected = File.ReadAllLines(Path.Combine(session, "attendus.csv"));
        Assert.Equal("id,time_s,duration_s,techniques,bar,midi", expected[0]);
        Assert.Equal(song.Events.Count + 1, expected.Length);
        Assert.EndsWith(",1,40", expected[1]); // bar 1 (as printed), E2

        var journal = File.ReadAllLines(Path.Combine(session, "evenements.csv")).Skip(1).Select(l => l.Split(',')).ToList();
        Assert.Equal(4, journal.Count); // the Pitch event is left out
        Assert.Equal(["0", "9", "3", "-3"], journal[0][..4]);       // on the take's first sample
        Assert.Equal("3.75", journal[2][0]);                        // 16.25 - 12.5
        Assert.Equal(((int)GtEventType.Evaluation).ToString(CultureInfo.InvariantCulture), journal[3][1]);

        var replay = File.ReadAllLines(Path.Combine(session, "rejeu.txt"));
        Assert.Contains("block_size=128", replay);
        Assert.Contains("timing_ms=80", replay);
        Assert.Contains("wait_mode=0", replay);
        Assert.Contains("latency_s=-0.0407", replay);
        Assert.Contains("lowest_hz=61.7", replay);

        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(session, "seance.json")));
        var root = manifest.RootElement;
        Assert.Equal("Exercice de démonstration", root.GetProperty("morceau").GetProperty("titre").GetString());
        Assert.Equal("Focusrite USB ASIO", root.GetProperty("audio").GetProperty("entree").GetString());
        Assert.Equal(-40.7, root.GetProperty("audio").GetProperty("latence_calibree_ms").GetDouble());
        Assert.Equal("prise.wav", root.GetProperty("prise").GetProperty("fichier").GetString());
        Assert.Equal(2, root.GetProperty("resultat").GetProperty("fautes")[0].GetProperty("mesure").GetInt32());
        Assert.DoesNotContain(Path.GetTempPath().TrimEnd('\\'), File.ReadAllText(Path.Combine(session, "seance.json")));
    }

    [Fact]
    public void ASessionWithoutFault_KeepsItsJournalOnly_AndAnEmptyOneNothing()
    {
        var (recorder, _, song) = Create();
        recorder.SessionStarted(Snapshot(song));
        recorder.SessionEnded(Record(wrong: 0));
        string session = Assert.Single(recorder.PendingSessions());
        Assert.False(File.Exists(Path.Combine(session, "prise.wav")));
        Assert.True(File.Exists(Path.Combine(session, "evenements.csv")));
        Assert.Contains("sans faute", File.ReadAllText(Path.Combine(session, "seance.json")));

        recorder.SessionStarted(Snapshot(song));
        recorder.SessionEnded(null); // nothing judged
        Assert.Single(recorder.PendingSessions());
    }

    [Fact]
    public void Off_OrWhenTheRecorderIsTaken_NothingIsRecorded()
    {
        var (off, offEngine, song) = Create(enabled: false);
        off.SessionStarted(Snapshot(song));
        Assert.False(off.IsActive);
        Assert.Null(offEngine.RecordingPath);

        var (busy, busyEngine, _) = Create();
        busyEngine.Recording = true; // "S'enregistrer" already records
        busy.SessionStarted(Snapshot(song));
        Assert.False(busy.IsActive);
    }

    [Fact]
    public void Export_ZipsTheSessionsNotSent_ThenSetsThemAside()
    {
        var (recorder, _, song) = Create();
        for (int i = 0; i < 2; i++)
        {
            recorder.SessionStarted(Snapshot(song));
            recorder.SessionEnded(Record(wrong: 1));
        }
        Assert.Equal(2, recorder.PendingSessions().Count);

        string zip = recorder.Export(Path.Combine(dir, "bureau"))!;

        using (var archive = ZipFile.OpenRead(zip))
        {
            var names = archive.Entries.Select(e => e.FullName).ToList();
            Assert.Equal(2, names.Count(n => n.EndsWith("/prise.wav", StringComparison.Ordinal)));
            Assert.Equal(2, names.Count(n => n.EndsWith("/seance.json", StringComparison.Ordinal)));
        }
        Assert.Empty(recorder.PendingSessions());
        Assert.Equal(2, Directory.GetDirectories(Path.Combine(Folder, "envoye")).Length);
        Assert.Null(recorder.Export(Path.Combine(dir, "bureau"))); // nothing left to send
    }

    [Fact]
    public void ThePanel_IsOnByDefaultInAnInstalledCopy_AndRemembersTheChoice()
    {
        var store = new SettingsStore(Path.Combine(dir, "settings.json"));
        var installed = new ContributorViewModel(store, new FakeEngine(), () => true, () => null, () => 70, Folder, installedCopy: true);
        Assert.True(installed.Enabled);
        var development = new ContributorViewModel(store, new FakeEngine(), () => true, () => null, () => 70, Folder, installedCopy: false);
        Assert.False(development.Enabled);

        installed.Enabled = false;
        Assert.False(store.Load().Contributor!.Enabled);
        Assert.False(new ContributorViewModel(store, new FakeEngine(), () => true, () => null, () => 70, Folder, installedCopy: true).Enabled);
        Assert.False(installed.ExportCommand.CanExecute(null));
    }
}
