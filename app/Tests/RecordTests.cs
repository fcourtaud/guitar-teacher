using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Import;
using GuitarTeacher.Core.Recording;
using GuitarTeacher.Interop;

namespace GuitarTeacher.Tests;

/// <summary>Lot 11: play to the metronome, get a tablature draft to correct.</summary>
public sealed class RecordTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "gt-record-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        // A take ended by leaving the screen opens its draft in the background: it may still be read.
        for (int attempt = 0; attempt < 20 && Directory.Exists(dir); attempt++)
        {
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch (IOException)
            {
                Thread.Sleep(50);
            }
        }
    }

    private sealed class FakeEngine : IAudioEngine, ITransport, IMetronome, IEvaluator
    {
        public List<string> Calls { get; } = [];
        public List<BeatTime> Beats { get; private set; } = [];
        public bool Recording;
        public RecordAnchor? Anchor;

        public IReadOnlyList<DeviceTypeInfo> ListDevices() => [];
        public void OpenAudio(string type, string input, string output, int inputChannel, int sampleRate, int bufferSize) { }
        public void CloseAudio() { }
        public AudioState GetAudioState() => new() { SampleRate = 48000, Recording = Recording };
        public void SetMonitoring(bool on) { }
        public void ShowDriverPanel() { }
        public void SimulateInput(string? wavPath) { }
        public void StartRecording(string wavPath, double maxSeconds) { Recording = true; Calls.Add("record"); }
        public double StopRecording() { Recording = false; Calls.Add("stop-record"); return 10; }
        public void SetLatencyCompensation(double seconds) { }
        public RecordAnchor? GetRecordAnchor() => Anchor;

        public void Play() => Calls.Add("play");
        public void Pause() => Calls.Add("pause");
        public void Seek(double positionSeconds) => Calls.Add(FormattableString.Invariant($"seek {positionSeconds:0.###}"));
        public void SetTempo(double ratio) => Calls.Add(FormattableString.Invariant($"tempo {ratio:0.##}"));
        public void SetLoop(double startSeconds, double endSeconds) => Calls.Add("loop off");
        public void SetBeats(IReadOnlyList<BeatTime> beats) => Beats = [.. beats];
        public void SetEnabled(bool on, float gain = 0.5f) => Calls.Add($"metronome {on}");
        public void SetGuide(bool on, float gain = 0.6f) => Calls.Add($"guide {on}");
        public void LoadExpected(IReadOnlyList<ExpectedForEngine> events) => Calls.Add($"expected {events.Count}");
        public void SetTolerances(float timingMs, float pitchCents) { }
        public void SetWaitMode(bool on) => Calls.Add($"wait {on}");
    }

    private RecordViewModel Create(FakeEngine engine, Func<string, Task<IReadOnlyList<TranscribedNote>>> transcribe, double latency = 0) =>
        new(engine, engine, engine, engine, () => true, () => latency, dir, transcribe) { Tempo = 80 };

    [Fact]
    public async Task ARecording_BecomesADraft_OnTheBeats_WithoutTheCountIn()
    {
        var engine = new FakeEngine();
        // At 80 bpm a beat is 0.75 s, a 4/4 bar 3 s. The engine anchored recorded sample 4800
        // (0.1 s into the file) at song position -3 (start of the count-in).
        engine.Anchor = new RecordAnchor(4800, -3.0, 1.0);
        IReadOnlyList<TranscribedNote> heard =
        [
            new(1.6, 0.5, 45, 0.3f),                         // during the count-in: dropped
            new(3.1 + 0.02, 0.7, 57, 0.3f),                   // beat 0, a little late
            new(3.1 + 0.75, 0.7, 60, 0.3f),                   // beat 1
            new(3.1 + 1.5 - 0.03, 1.4, 62, 0.3f),             // beat 2, a little early, a half note
            new(3.1 + 3.0, 2.0, 57, 0.3f), new(3.1 + 3.0, 2.0, 62, 0.3f), new(3.1 + 3.0, 2.0, 66, 0.3f), // bar 2: a D chord
        ];
        var vm = Create(engine, _ => Task.FromResult(heard));
        var lent = new List<bool>();
        vm.EngineLent += lent.Add;
        string? draftPath = null;
        vm.DraftReady += p => draftPath = p;

        await vm.RecordCommand.ExecuteAsync(null);
        Assert.True(vm.IsRecording);
        Assert.Equal([true], lent);
        // A plain metronome: no song, no wait, no loop, normal speed; the count-in bar first.
        Assert.Contains("expected 0", engine.Calls);
        Assert.Contains("wait False", engine.Calls);
        Assert.Contains("tempo 1", engine.Calls);
        Assert.Contains("guide False", engine.Calls);
        Assert.Equal(-3.0, engine.Beats[0].Time, 6);
        Assert.True(engine.Beats[0].Accent);
        Assert.False(engine.Beats[1].Accent);
        int record = engine.Calls.IndexOf("record"), seek = engine.Calls.IndexOf("seek -3"), play = engine.Calls.IndexOf("play");
        Assert.True(record >= 0 && record < play && seek < play, string.Join(", ", engine.Calls));

        await vm.RecordCommand.ExecuteAsync(null);
        Assert.False(vm.IsRecording);
        Assert.Equal([true, false], lent);
        Assert.False(vm.HasError, vm.Status);
        Assert.NotNull(draftPath);

        var check = AlphaTexCheck.Check(await File.ReadAllTextAsync(draftPath!), draftPath!);
        Assert.True(check.IsValid, check.Error);
        var events = check.Song!.Events;
        Assert.Equal(4, events.Count);
        Assert.Equal([0.0, 0.75, 1.5, 3.0], events.Select(e => Math.Round(e.TimeSeconds, 3)));
        Assert.Equal([57, 62, 66], events[3].Notes.Select(n => n.Midi).Order());
        Assert.Equal(80, check.Song.InitialTempo);
        Assert.True(File.Exists(Path.ChangeExtension(draftPath, ".tex")));
    }

    [Fact]
    public async Task TheCalibratedLatency_IsTakenOff_LikeForLiveNotes()
    {
        var engine = new FakeEngine { Anchor = new RecordAnchor(0, -3.0, 1.0) };
        // Heard 60 ms late because of the round trip: written on the beat.
        IReadOnlyList<TranscribedNote> heard = [new(3.06, 0.7, 57, 0.3f), new(3.81, 0.7, 59, 0.3f)];
        var vm = Create(engine, _ => Task.FromResult(heard), latency: 0.06);
        string? draftPath = null;
        vm.DraftReady += p => draftPath = p;
        await vm.RecordCommand.ExecuteAsync(null);
        await vm.RecordCommand.ExecuteAsync(null);

        var song = AlphaTexCheck.Check(await File.ReadAllTextAsync(draftPath!)).Song!;
        Assert.Equal([0.0, 0.75], song.Events.Select(e => Math.Round(e.TimeSeconds, 3)));
    }

    [Fact]
    public async Task WithoutAnAnchor_NothingIsWritten_AndItSaysWhy()
    {
        var engine = new FakeEngine(); // the song never played during the recording
        var vm = Create(engine, _ => Task.FromResult<IReadOnlyList<TranscribedNote>>([new(1, 1, 57, 0.3f)]));
        bool ready = false;
        vm.DraftReady += _ => ready = true;
        await vm.RecordCommand.ExecuteAsync(null);
        await vm.RecordCommand.ExecuteAsync(null);
        Assert.False(ready);
        Assert.True(vm.HasError);
    }

    [Fact]
    public async Task AnotherRecordingInProgress_IsNotReplaced()
    {
        var engine = new FakeEngine { Recording = true }; // the Audio screen's recorder
        var vm = Create(engine, _ => Task.FromResult<IReadOnlyList<TranscribedNote>>([]));
        await vm.RecordCommand.ExecuteAsync(null);
        Assert.False(vm.IsRecording);
        Assert.True(vm.HasError);
        Assert.DoesNotContain("record", engine.Calls);
    }

    [Fact]
    public void TheSong_IgnoresTheEngineWhileLent_ThenSendsItsNotesAgain()
    {
        var engine = new FakeEngine();
        var song = new SongViewModel(engine, () => true, engine, engine);
        Assert.True(song.Open(Assets.Tab("exemple.tex")), song.Error);
        int expected = song.Song!.Events.Count;
        song.TempoPercent = 70;
        engine.Calls.Clear();

        song.LendEngine(true);
        Assert.True(song.EngineLent);
        song.UpdateFrame(song.Song.DurationSeconds + 10); // past the end: would stop the transport
        Assert.DoesNotContain("pause", engine.Calls);

        engine.Calls.Clear();
        song.LendEngine(false);
        Assert.False(song.EngineLent);
        Assert.Contains($"expected {expected}", engine.Calls);
        Assert.Contains("tempo 0.7", engine.Calls);
    }

    [Fact]
    public async Task LeavingTheRecordScreen_EndsTheTake()
    {
        var engine = new FakeEngine { Anchor = new RecordAnchor(0, -3.0, 1.0) };
        var vm = Create(engine, _ => Task.FromResult<IReadOnlyList<TranscribedNote>>([]));
        var main = new MainWindowViewModel("test", null, null, record: vm) { SelectedTabIndex = 6 };
        await vm.RecordCommand.ExecuteAsync(null);
        Assert.True(vm.IsRecording);

        main.SelectedTabIndex = 0;
        Assert.False(vm.IsRecording);
        Assert.Contains("stop-record", engine.Calls);
    }

    [Fact]
    public async Task ADraft_NeverCallsTheVisionModel()
    {
        Directory.CreateDirectory(dir);
        string tex = Path.Combine(dir, "brouillon.tex");
        await File.WriteAllTextAsync(tex, TabWriter.Write([new HeardNote(0, 1, 57)], new TabWriterOptions()).AlphaTex);
        int asked = 0;
        var import = new ImportViewModel(() => { asked++; return null; }, checkDelay: TimeSpan.Zero);
        await import.OpenAsync(tex);
        Assert.True(import.IsDraft);
        Assert.NotNull(import.Song);
        Assert.False(import.ConvertCommand.CanExecute(null));

        await import.ConvertCommand.ExecuteAsync(null); // as --import x.tex --convert would
        Assert.Equal(0, asked);
    }

    [Fact]
    public void Timeline_DropsTheCountIn_AndScalesByTheTempoRatio()
    {
        var beats = RecordingTimeline.ToBeats(
            [new(0.5, 0.5, 40), new(2.0, 1.0, 45)], sampleRate: 48000, anchorSample: 0, anchorPosition: -1.0,
            tempoRatio: 0.5, latencySeconds: 0, tempo: 120);
        // Position = -1 + t * 0.5: 0.5 s -> -0.75 (count-in), 2.0 s -> 0 (beat 0); 1 s heard = 0.5 song s = 1 beat.
        var only = Assert.Single(beats);
        Assert.Equal(0.0, only.Beat, 6);
        Assert.Equal(1.0, only.LengthBeats, 6);
        Assert.Equal(45, only.Midi);
    }

    [Fact]
    public void Tempo_StepsWithinItsRange_AndTheBeatsFollowTheTimeSignature()
    {
        var vm = new RecordViewModel { Tempo = 80 };
        vm.FasterCommand.Execute(null);
        Assert.Equal(84, vm.Tempo);
        vm.Tempo = 298;
        vm.FasterCommand.Execute(null);
        Assert.Equal(RecordViewModel.MaxTempo, vm.Tempo);
        vm.Tempo = 32;
        vm.SlowerCommand.Execute(null);
        Assert.Equal(RecordViewModel.MinTempo, vm.Tempo);

        Assert.Equal([1, 2, 3, 4], vm.Beats.Select(b => b.Number));
        vm.SelectedTimeSignature = vm.TimeSignatures.Single(t => t.Label == "6/8");
        Assert.Equal(6, vm.Beats.Count);
        Assert.Equal("Prêt à enregistrer", vm.Headline);
        Assert.False(vm.OpenDraftCommand.CanExecute(null));
    }

    [Fact]
    public async Task ATake_LightsItsBeats_AndItsDraftCanBeOpenedAgain()
    {
        var engine = new FakeEngine { Anchor = new RecordAnchor(4800, -3.0, 1.0) };
        var vm = Create(engine, _ => Task.FromResult<IReadOnlyList<TranscribedNote>>([new TranscribedNote(3.12, 0.7, 57, 0.3f)]));
        await vm.RecordCommand.ExecuteAsync(null);
        Assert.Equal("Prise en cours", vm.Headline);
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Position, PositionSeconds = 60.0 / 80 * 2 + 0.01 }); // beat 3 of bar 1
        Assert.Equal([3], vm.Beats.Where(b => b.IsCurrent).Select(b => b.Number));

        string? opened = null;
        vm.DraftReady += path => opened = path;
        await vm.RecordCommand.ExecuteAsync(null);
        Assert.NotNull(vm.LastDraftPath);
        Assert.All(vm.Beats, b => Assert.False(b.IsCurrent));
        opened = null;
        vm.OpenDraftCommand.Execute(null);
        Assert.Equal(vm.LastDraftPath, opened);
    }
}
