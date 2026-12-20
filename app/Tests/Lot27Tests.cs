using GuitarTeacher.App.Services;
using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Evaluation;
using GuitarTeacher.Core.History;
using GuitarTeacher.Interop;
using Microsoft.Data.Sqlite;

namespace GuitarTeacher.Tests;

/// <summary>Lot 27: the laps of a loop, the tempo that rises as it is mastered, and the announcement.</summary>
public class LoopLapTrackerTests
{
    // A loop of 3 s with four notes (ids 0 to 3) at 0, 0.75, 1.5 and 2.25 s, bars 1 to 1.
    private static readonly LoopSpan Loop = new(0, 3, new Dictionary<int, double> { [0] = 0, [1] = 0.75, [2] = 1.5, [3] = 2.25 }, 1, 1);

    private static NoteResult Right(int id) => new(id, FaultKind.Correct, 0, -1, Loop.EventTimes[id]);
    private static NoteResult Wrong(int id) => new(id, FaultKind.WrongNote, 0, 60, Loop.EventTimes[id]);
    private static NoteResult Missed(int id) => new(id, FaultKind.Missed, 0, -1, Loop.EventTimes[id]);

    private static LoopLapTracker Playing()
    {
        var t = new LoopLapTracker();
        t.SetLoop(Loop);
        return t;
    }

    /// <summary>One pass: the song from 0 to the end of the loop, with these verdicts on the way.</summary>
    private static void Pass(LoopLapTracker t, ref double clock, params NoteResult[] verdicts)
    {
        for (double p = 0; p < 3; p += 0.1)
        {
            t.OnPosition(p, true, clock += 0.1);
            foreach (var v in verdicts.Where(v => v.Position <= p && v.Position > p - 0.1 + 1e-9))
                t.OnVerdict(v, false);
        }
    }

    [Fact]
    public void EachPassOfTheLoopIsALap_ScoredLikeTheSession()
    {
        var t = Playing();
        double clock = 0;
        Pass(t, ref clock, Right(0), Wrong(1), Right(2), Right(3));
        Pass(t, ref clock, Right(0), Right(1), Right(2), Right(3));
        t.OnPosition(0.05, true, clock += 0.1); // the jump back ends the second lap

        Assert.Equal(2, t.Laps.Count);
        Assert.All(t.Laps, l => Assert.True(l.Complete));
        Assert.Equal(75, t.Laps[0].Score);
        Assert.False(t.Laps[0].IsPerfect);
        Assert.Equal(100, t.Laps[1].Score);
        Assert.True(t.Laps[1].IsPerfect);
        Assert.Equal(3, t.Current!.Number);
    }

    [Fact]
    public void AVerdictOfTheLastNoteAfterTheJumpBack_GoesToTheLapItBelongsTo()
    {
        var t = Playing();
        double clock = 0;
        Pass(t, ref clock, Right(0), Right(1), Right(2)); // note 3 not judged yet
        t.OnPosition(0.02, true, clock += 0.1);            // the loop jumps back
        t.OnVerdict(Right(0), false);                       // the new lap's first note
        t.OnVerdict(Missed(3), false);                      // late: the miss of the last lap's last note

        var first = Assert.Single(t.Laps);
        Assert.Equal(75, first.Score);
        Assert.Equal(1, first.Missed);
        Assert.Equal(1, t.Current!.Judged);
        Assert.Equal(100, t.Current.Score);
    }

    [Fact]
    public void ASeekOrAChangeOfLoop_MakesTheLapIncomplete()
    {
        var t = Playing();
        double clock = 0;
        Pass(t, ref clock, Right(0), Right(1));
        t.Interrupt();
        Assert.False(Assert.Single(t.Laps).Complete);

        Pass(t, ref clock, Right(0), Right(1));
        t.SetLoop(Loop with { End = 6 });
        Assert.Equal(2, t.Laps.Count);
        Assert.False(t.Laps[1].Complete);
    }

    [Fact]
    public void AShortPauseKeepsTheLap_ALongOneMakesItIncomplete()
    {
        var t = Playing();
        double clock = 0;
        t.OnPosition(0, true, clock);
        t.OnVerdict(Right(0), false);
        t.OnPosition(1, false, clock += 1);   // Space
        t.OnPosition(1, true, clock += 3);    // 3 s later: the same lap goes on
        foreach (int id in new[] { 1, 2, 3 })
            t.OnVerdict(Right(id), false);
        t.OnPosition(2.9, true, clock += 1);
        t.OnPosition(0.01, true, clock += 0.1);
        Assert.True(Assert.Single(t.Laps).Complete);

        t.OnVerdict(Right(0), false);
        t.OnPosition(1, false, clock += 1);
        t.OnPosition(1, true, clock += LoopLapTracker.LongPauseSeconds + 1); // a long break
        foreach (int id in new[] { 1, 2, 3 })
            t.OnVerdict(Right(id), false);
        t.OnPosition(2.9, true, clock += 1);
        t.OnPosition(0.01, true, clock += 0.1);
        Assert.False(t.Laps[1].Complete);
    }

    [Fact]
    public void ATempoChangedInTheMiddleOfALap_MakesItIncomplete_AtItsStartItIsTaken()
    {
        var t = Playing();
        double clock = 0;
        t.SetTempo(80);
        t.OnPosition(0, true, clock);
        t.SetTempo(84); // nothing judged yet: the lap is at 84
        t.OnVerdict(Right(0), false);
        Assert.Equal(84, t.Current!.TempoPercent);
        t.SetTempo(88);
        t.OnPosition(2.9, true, clock += 1);
        t.OnPosition(0.01, true, clock += 0.1);
        t.OnPosition(1.6, true, clock += 1.6); // its other notes never judged: it ends at the new lap's middle
        Assert.False(t.Laps[0].Complete);
    }

    [Fact]
    public void ATempoChangedOnceAllTheNotesAreJudged_LeavesTheLapComplete()
    {
        var t = Playing();
        double clock = 0;
        t.SetTempo(80);
        Pass(t, ref clock, Right(0), Right(1), Right(2), Right(3));
        t.SetTempo(85); // between its last note and the jump back
        t.OnPosition(0.01, true, clock += 0.1);
        var lap = Assert.Single(t.Laps);
        Assert.True(lap.Complete);
        Assert.Equal(80, lap.TempoPercent);
        Assert.Equal(85, t.Current!.TempoPercent);
    }

    [Fact]
    public void InWaitMode_ALapIsRightWhenEachNoteIsRightAtTheFirstTry()
    {
        var t = Playing();
        double clock = 0;
        t.SetWaitMode(true);
        t.OnPosition(0, true, clock);
        t.OnVerdict(Right(0), true);
        t.OnVerdict(Wrong(1), true);
        t.OnVerdict(Right(1), true); // released after a wrong note: the note stays a fault
        t.OnVerdict(Right(2), true);
        t.OnVerdict(Right(3), true);
        t.OnPosition(2.95, true, clock += 5);
        t.OnPosition(0, true, clock += 0.1);
        var lap = Assert.Single(t.Laps);
        Assert.Equal(75, lap.Score);
        Assert.True(lap.WaitMode);
        Assert.False(lap.IsPerfect);
    }

    [Fact]
    public void ALapStartsOnlyFromTheLoopStart()
    {
        var t = Playing();
        double clock = 0;
        t.OnPosition(1.5, true, clock); // played from the middle (a click on the tablature)
        Assert.Null(t.Current);
        t.OnPosition(2.9, true, clock += 1.4);
        t.OnPosition(0.01, true, clock += 0.1);
        Assert.Equal(1, t.Current!.Number);
        Assert.Empty(t.Laps);
    }

    [Fact]
    public void SettledIsRaisedOnceAllTheNotesAreJudged()
    {
        var t = Playing();
        var settled = new List<LapRecord>();
        t.LapSettled += settled.Add;
        double clock = 0;
        Pass(t, ref clock, Right(0), Right(1), Right(2), Right(3));
        Assert.True(Assert.Single(settled).IsPerfect);
    }
}

public class TempoRampTests
{
    private static LapRecord Lap(double score, bool complete = true) => new()
    {
        Complete = complete, Score = score, Judged = 4, Correct = (int)(score / 25), Wrong = score < 100 ? 1 : 0,
    };

    private static TempoRamp On(TempoRampSettings? s = null) => new((s ?? new TempoRampSettings()) with { Enabled = true });

    [Fact]
    public void NeverARiseWhileThereAreFaults()
    {
        var ramp = On();
        Assert.Null(ramp.OnLap(Lap(100), 80));
        Assert.Null(ramp.OnLap(Lap(95), 80)); // one fault: the run starts again
        Assert.Null(ramp.OnLap(Lap(100), 80));
        Assert.NotNull(ramp.OnLap(Lap(100), 80));
    }

    [Fact]
    public void TheRiseIsInProportionToTheLapsRightAtThisTempo()
    {
        var clean = On();
        clean.OnLap(Lap(100), 80);
        Assert.Equal(new TempoChange(80, 85), clean.OnLap(Lap(100), 80)); // 2 of 2: the largest step

        var after = On();
        after.OnLap(Lap(70), 80);
        after.OnLap(Lap(100), 80);
        Assert.Equal(new TempoChange(80, 83), after.OnLap(Lap(100), 80)); // 2 of 3: 5 × 2/3 → 3

        var later = On();
        later.OnLap(Lap(70), 80);
        later.OnLap(Lap(80), 80);
        later.OnLap(Lap(100), 80);
        Assert.Equal(new TempoChange(80, 83), later.OnLap(Lap(100), 80)); // 2 of 4: 2.5 → 3
    }

    [Fact]
    public void NeverAboveTheCeiling()
    {
        var ramp = On(new TempoRampSettings { MaxTempoPercent = 100 });
        ramp.OnLap(Lap(100), 98);
        Assert.Equal(new TempoChange(98, 100), ramp.OnLap(Lap(100), 98));
        ramp.OnLap(Lap(100), 100);
        Assert.Null(ramp.OnLap(Lap(100), 100));
    }

    [Fact]
    public void BackReturnsToTheTempoBeforeTheRise_AndMissedLapsDoItToo()
    {
        var ramp = On();
        ramp.OnLap(Lap(100), 80);
        ramp.OnLap(Lap(100), 80); // 80 → 85
        Assert.Equal(80, ramp.Previous);
        Assert.Equal(80, ramp.Back());
        Assert.Null(ramp.Previous);

        ramp.OnLap(Lap(100), 80);
        ramp.OnLap(Lap(100), 80); // 80 → 85 again
        Assert.Null(ramp.OnLap(Lap(40), 85));
        Assert.Null(ramp.OnLap(Lap(50), 85));
        Assert.Equal(new TempoChange(85, 80), ramp.OnLap(Lap(30), 85)); // three missed laps in a row
    }

    [Fact]
    public void MissedLapsNeverGoBelowTheTempoChosen()
    {
        var ramp = On();
        for (int i = 0; i < 5; i++)
            Assert.Null(ramp.OnLap(Lap(20), 80));
    }

    [Fact]
    public void OffOrIncomplete_NothingHappens()
    {
        var off = new TempoRamp(new TempoRampSettings());
        off.OnLap(Lap(100), 80);
        Assert.Null(off.OnLap(Lap(100), 80));
        var on = On();
        on.OnLap(Lap(100, complete: false), 80);
        Assert.Null(on.OnLap(Lap(100), 80));
    }
}

public sealed class LapHistoryTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "gt-tests-" + Guid.NewGuid().ToString("N"));
    private string DbPath => Path.Combine(dir, "history.db");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }

    private static LapRecord Lap(int n, double score, bool complete = true) => new()
    {
        Number = n, Complete = complete, Score = score, Judged = 4, Correct = (int)(score / 25), TempoPercent = 80,
        LoopStart = 0, LoopEnd = 12, FromBar = 1, ToBar = 4,
    };

    [Fact]
    public void LapsAreKeptWithTheirSession()
    {
        var store = new HistoryStore(DbPath);
        long song = store.EnsureSong("a.gp", "A", "gp");
        store.SaveSession(song, new SessionRecord { StartedAt = DateTime.Now, Score = 70, Laps = [Lap(1, 50), Lap(2, 75), Lap(3, 30, complete: false)] });
        store.SaveSession(song, new SessionRecord { StartedAt = DateTime.Now.AddMinutes(1), Score = 90 });

        var sessions = new HistoryStore(DbPath).Sessions(song);
        Assert.Equal([50.0, 75, 30], sessions[0].Laps.Select(l => l.Score));
        Assert.False(sessions[0].Laps[2].Complete);
        Assert.Equal((1, 4), (sessions[0].Laps[0].FromBar, sessions[0].Laps[0].ToBar));
        Assert.Empty(sessions[1].Laps);
    }

    [Fact]
    public void ADatabaseOfBefore_IsReadAsItWas_AndTakesLaps()
    {
        Directory.CreateDirectory(dir);
        using (var db = new SqliteConnection($"Data Source={DbPath};Pooling=False"))
        {
            db.Open();
            using var create = db.CreateCommand();
            create.CommandText = """
                CREATE TABLE songs (id INTEGER PRIMARY KEY, title TEXT NOT NULL, source TEXT NOT NULL, path TEXT NOT NULL UNIQUE, guitar_rig_preset BLOB);
                CREATE TABLE sessions (id INTEGER PRIMARY KEY, song_id INTEGER NOT NULL, started_at TEXT NOT NULL, duration_s REAL NOT NULL,
                    tempo_percent INTEGER NOT NULL, tolerance TEXT NOT NULL, wait_mode INTEGER NOT NULL, loop_from INTEGER, loop_to INTEGER,
                    score REAL NOT NULL, correct INTEGER NOT NULL, wrong INTEGER NOT NULL, timing INTEGER NOT NULL,
                    missed INTEGER NOT NULL, extra INTEGER NOT NULL, incomplete INTEGER NOT NULL);
                CREATE TABLE faults (id INTEGER PRIMARY KEY, session_id INTEGER NOT NULL, expected_id INTEGER NOT NULL, bar INTEGER NOT NULL,
                    kind TEXT NOT NULL, offset_ms REAL NOT NULL, played_midi INTEGER NOT NULL, position_s REAL NOT NULL);
                INSERT INTO songs(title, source, path) VALUES ('Old', 'gp', 'old.gp');
                INSERT INTO sessions(song_id, started_at, duration_s, tempo_percent, tolerance, wait_mode, score, correct, wrong, timing, missed, extra, incomplete)
                VALUES (1, '2026-12-01T10:00:00', 120, 80, 'Normal', 0, 64, 16, 4, 2, 2, 1, 0);
                """;
            create.ExecuteNonQuery();
        }
        var store = new HistoryStore(DbPath);
        var old = Assert.Single(store.Sessions(1));
        Assert.Equal(64, old.Score);
        Assert.Empty(old.Laps);
        store.SaveSession(1, new SessionRecord { StartedAt = DateTime.Now, Laps = [Lap(1, 50)] });
        Assert.Single(store.Sessions(1)[1].Laps);
    }

    [Fact]
    public void DeletingASong_DeletesItsLaps()
    {
        var store = new HistoryStore(DbPath);
        long song = store.EnsureSong("a.gp", "A", "gp");
        store.SaveSession(song, new SessionRecord { StartedAt = DateTime.Now, Laps = [Lap(1, 50)] });
        store.Delete(song);
        SqliteConnection.ClearAllPools();
        using var db = new SqliteConnection($"Data Source={DbPath};Pooling=False");
        db.Open();
        using var count = db.CreateCommand();
        count.CommandText = "SELECT COUNT(*) FROM laps;";
        Assert.Equal(0L, (long)count.ExecuteScalar()!);
    }

    [Fact]
    public void TheProgressOfALoop_DayByDay()
    {
        var monday = new DateTime(2026, 12, 14, 18, 0, 0);
        var sessions = new[]
        {
            new SessionRecord { StartedAt = monday, Laps = [Lap(1, 40), Lap(2, 60), Lap(3, 10, complete: false)] },
            new SessionRecord { StartedAt = monday.AddDays(2), Laps = [Lap(1, 70), Lap(2, 80)] },
            new SessionRecord { StartedAt = monday.AddDays(2).AddHours(1), Laps = [Lap(1, 90) with { FromBar = 5, ToBar = 8 }] },
        };
        var trends = LoopProgress.Trends(sessions);
        Assert.Equal(2, trends.Count);
        var bars1to4 = trends.Single(t => t.FromBar == 1);
        Assert.Equal([50.0, 75], bars1to4.Days.Select(d => d.Average));
        Assert.Equal(2, bars1to4.Days[0].Laps); // the incomplete lap is left out
        Assert.Equal(25, bars1to4.Change);
        Assert.Equal(5, trends[0].FromBar); // the most recently played first
    }
}

/// <summary>The song screen: the lap indicator, the report, the ramp and its announcement.</summary>
public class LoopLapsScreenTests
{
    private sealed class FakeEngine : ITransport, IMetronome, IEvaluator
    {
        public List<string> Calls { get; } = [];
        public List<IReadOnlyList<(int SampleRate, float[] Data)>> ClipSets { get; } = [];
        public void Play() => Calls.Add("Play");
        public void Pause() => Calls.Add("Pause");
        public void Seek(double positionSeconds) => Calls.Add(FormattableString.Invariant($"Seek {positionSeconds:0.###}"));
        public void SetTempo(double ratio) => Calls.Add(FormattableString.Invariant($"Tempo {ratio:0.###}"));
        public void SetLoop(double startSeconds, double endSeconds) => Calls.Add(FormattableString.Invariant($"Loop {startSeconds:0.###}-{endSeconds:0.###}"));
        public void SetBeats(IReadOnlyList<BeatTime> beats) { }
        public void SetEnabled(bool on, float gain = 0.5f) { }
        public void SetGuide(bool on, float gain = 0.6f) { }
        public void SetVoiceClips(IReadOnlyList<(int SampleRate, float[] Data)> clips) => ClipSets.Add(clips);
        public void PlayVoiceClip(int index) => Calls.Add($"Voice {index}");
        public void LoadExpected(IReadOnlyList<ExpectedForEngine> events) { }
        public void SetTolerances(float timingMs, float pitchCents) { }
        public void SetWaitMode(bool on) { }
    }

    private sealed class FakeVoice(bool speaks) : IAnnouncementVoice
    {
        public List<string> Said { get; } = [];
        public Task<(int Rate, float[] Data)?> SpeakAsync(string text, string language)
        {
            Said.Add(text);
            return Task.FromResult<(int, float[])?>(speaks ? (22050, new float[22050]) : null); // a phrase of 1 s
        }
    }

    private readonly FakeEngine engine = new();

    private SongViewModel Open(FakeVoice? voice = null)
    {
        var vm = new SongViewModel(engine, () => true, engine, engine) { AnnouncementVoice = voice };
        Assert.True(vm.Open(Assets.Tab("exemple.tex")), vm.Error);
        vm.TempoPercent = 80;
        vm.CountIn = false;
        vm.LoopFromBar = 1;
        vm.LoopToBar = 1;
        vm.LoopEnabled = true; // bar 1: 0 to 3 s, four quarter notes
        engine.Calls.Clear();
        return vm;
    }

    private static void At(SongViewModel vm, double position, bool playing = true) =>
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Position, Midi = playing ? 1 : 0, PositionSeconds = position, TempoRatio = 0.8f });

    private static void Judge(SongViewModel vm, int index, GtResult result = GtResult.Correct) =>
        vm.OnEngineEvent(new GtEvent
        {
            Type = GtEventType.Evaluation, ExpectedId = vm.Song!.Events[index].Id, Result = result, Midi = -1,
            PositionSeconds = vm.Song.Events[index].TimeSeconds,
        });

    /// <summary>One lap of bar 1 (four notes), all right unless <paramref name="wrong"/> is given.</summary>
    private static void Lap(SongViewModel vm, int? wrong = null)
    {
        At(vm, 0.01);
        for (int i = 0; i < 4; i++)
        {
            At(vm, vm.Song!.Events[i].TimeSeconds + 0.02);
            Judge(vm, i, i == wrong ? GtResult.WrongNote : GtResult.Correct);
        }
        At(vm, 2.95);
    }

    [Fact]
    public void TheLapBeingPlayedAndTheLastOne_AreShown_ThenInTheReport()
    {
        var vm = Open();
        vm.PlayPauseCommand.Execute(null);
        Lap(vm, wrong: 1);
        Assert.Equal("Tour 1 — 75 %", vm.LapText);
        Lap(vm);
        Assert.StartsWith("Tour 2 — 100 %", vm.LapText);
        Assert.Contains("(tour 1 : 75 %)", vm.LapText);
        At(vm, 0.01);
        Judge(vm, 0);
        vm.EndSession();

        Assert.NotNull(vm.Report);
        Assert.Equal([75.0, 100, 100], vm.Report!.Session.Laps.Select(l => l.Score)); // the third, just started, ends incomplete
        Assert.Equal(3, vm.ReportLaps.Count);
        Assert.False(vm.ReportLaps[2].IsComplete);
        Assert.Contains("2 tours complets", vm.ReportLapsText);
    }

    [Fact]
    public void TwoPerfectLaps_TheNextLoopIsFaster_AnnouncedOnScreenAndByVoice()
    {
        var voice = new FakeVoice(speaks: true);
        var vm = Open(voice);
        vm.AutoTempo = true;
        Assert.Contains("Plus vite : 68.", voice.Said); // 80 bpm × 85 %: prepared ahead of time
        vm.PlayPauseCommand.Execute(null);
        Lap(vm);
        Lap(vm); // the second perfect lap: the decision, before the jump back
        Assert.Equal("La prochaine boucle sera plus rapide : 64 → 68", vm.RampMessage);
        Assert.Contains(engine.Calls, c => c.StartsWith("Voice ") && c != $"Voice {SongViewModel.ChimeClip}");
        Assert.Equal(80, vm.TempoPercent); // not yet: the lap ends at the old tempo

        int sets = engine.ClipSets.Count;
        At(vm, 0.01); // the jump back: the next lap is faster
        Assert.Equal(85, vm.TempoPercent);
        Assert.Equal(sets, engine.ClipSets.Count); // the phrases of the new tempo wait: replacing the clips would cut the voice
        Assert.Contains("Tempo 0.85", engine.Calls);
        Assert.Equal(80, vm.PreviousTempo);

        vm.BackTempoCommand.Execute(null);
        Assert.Equal(80, vm.TempoPercent);
        Assert.Null(vm.PreviousTempo);
    }

    [Fact]
    public void NoRiseWithAFault_AndWithoutAVoiceTheChimeAnnounces()
    {
        var vm = Open(new FakeVoice(speaks: false));
        vm.AutoTempo = true;
        Assert.Single(engine.ClipSets[^1]); // the chime only
        vm.PlayPauseCommand.Execute(null);
        Lap(vm);
        Lap(vm, wrong: 2);
        Assert.Equal("", vm.RampMessage);
        Lap(vm);
        Lap(vm);
        Assert.NotEqual("", vm.RampMessage);
        Assert.Contains($"Voice {SongViewModel.ChimeClip}", engine.Calls);
    }

    [Fact]
    public void APauseWithSpace_ResumedWhereItStopped_KeepsTheLap()
    {
        var vm = Open();
        vm.PlayPauseCommand.Execute(null);
        Lap(vm);
        At(vm, 0.01);
        At(vm, 0.02);
        Judge(vm, 0);
        At(vm, 0.77);
        Judge(vm, 1);
        vm.PlayPauseCommand.Execute(null); // Space: pause
        At(vm, 0.78, playing: false);
        vm.UpdateFrame(0.78);
        vm.PlayPauseCommand.Execute(null); // Space: resume, where it stopped
        Assert.Contains("Seek 0.78", engine.Calls);
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Transport, Midi = 3, PositionSeconds = 0.78 }); // the engine's echo
        At(vm, 1.52);
        Judge(vm, 2);
        At(vm, 2.27);
        Judge(vm, 3);
        At(vm, 2.95);
        At(vm, 0.01);
        Assert.Equal(2, vm.LapTracker.Laps.Count);
        Assert.True(vm.LapTracker.Laps[1].Complete);

        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Transport, Midi = 3, PositionSeconds = 1.5 }); // a click on the tablature
        Assert.Equal(2, vm.LapTracker.Laps.Count); // nothing judged in the lap just started: not a lap
        Assert.Null(vm.LapTracker.Current);
    }

    [Fact]
    public void TheAnnouncedTempo_IsTheOneAtTheLoop()
    {
        var vm = Open(new FakeVoice(speaks: false));
        vm.LoopFromBar = 4; // exemple.tex goes to 100 bpm at bar 4
        vm.LoopToBar = 4;
        vm.AutoTempo = true;
        var bar = vm.LapTracker.Span!; // bar 4 as played (after the repeat of bars 2 and 3)
        var notes = vm.Song!.Events.Select((e, i) => (e, i)).Where(x => bar.EventTimes.ContainsKey(x.e.Id)).ToList();
        vm.PlayPauseCommand.Execute(null);
        for (int lap = 0; lap < 2; lap++)
        {
            At(vm, bar.Start + 0.01);
            foreach (var (e, i) in notes)
            {
                At(vm, e.TimeSeconds + 0.01);
                Judge(vm, i);
            }
            At(vm, bar.End - 0.05);
        }
        Assert.Equal("La prochaine boucle sera plus rapide : 80 → 85", vm.RampMessage); // 100 bpm × 80 % → 85 %
    }

    [Fact]
    public void TheEngineLentDuringAListening_TheVerdictsCountWhenItComesBack()
    {
        var vm = Open();
        vm.LoopEnabled = false;
        vm.ToggleListenCommand.Execute(null);
        vm.LendEngine(true);  // another screen takes the engine: the listening stops, its echo is not seen
        vm.LendEngine(false);
        vm.PlayPauseCommand.Execute(null);
        Judge(vm, 0);
        Assert.Equal(1, vm.Results.Judged);
    }

    [Fact]
    public void ATempoSetByHand_StartsTheRampAgain()
    {
        var vm = Open(new FakeVoice(speaks: true));
        vm.AutoTempo = true;
        vm.PlayPauseCommand.Execute(null);
        Lap(vm);
        vm.TempoPercent = 70; // by hand, in the middle of the run
        Lap(vm);
        Assert.Equal("", vm.RampMessage);
    }

    [Fact]
    public void VerdictsOfTheListening_SentBeforeTheEngineObeyedItsStop_AreNotCounted()
    {
        var vm = Open();
        vm.LoopEnabled = false;
        vm.ToggleListenCommand.Execute(null);
        At(vm, 1.0);
        vm.PlayPauseCommand.Execute(null); // « Jouer » during the listening
        Judge(vm, 1);                      // judged by the engine while it still played the listening
        Assert.Equal(0, vm.Results.Judged);
        // The engine's echo of the seek back where the listening started: what follows is the session's.
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Transport, Midi = 3, PositionSeconds = 0 });
        Judge(vm, 0);
        Assert.Equal(1, vm.Results.Judged);
    }
}

public class AnnouncementTests
{
    [Fact]
    public void AWaveOfTheSpeechSynthesizer_IsReadAsMonoSamples()
    {
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, System.Text.Encoding.ASCII, leaveOpen: true))
        {
            short[] frames = [16384, -16384, 8192, 8192]; // two stereo frames
            w.Write("RIFF"u8); w.Write(36 + frames.Length * 2); w.Write("WAVE"u8);
            w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(22050); w.Write(22050 * 4); w.Write((short)4); w.Write((short)16);
            w.Write("data"u8); w.Write(frames.Length * 2);
            foreach (var f in frames)
                w.Write(f);
        }
        var (rate, data) = Wave.Read(ms.ToArray())!.Value;
        Assert.Equal(22050, rate);
        Assert.Equal([0f, 0.25f], data);
        Assert.Null(Wave.Read([1, 2, 3]));
    }

    [Fact]
    public void TheSilenceAroundThePhrase_IsCut()
    {
        var data = new float[1000];
        data[300] = 0.5f;
        data[600] = -0.4f;
        var trimmed = Wave.TrimSilence(data, 1000); // 20 samples kept each side
        Assert.Equal(600 - 300 + 1 + 40, trimmed.Length);
        Assert.Equal(0.5f, trimmed[20]);
        var silent = new float[10];
        Assert.Same(silent, Wave.TrimSilence(silent, 1000));
    }

    [Fact]
    public void TheChime_IsShortAndSoft()
    {
        var (rate, data) = Chime.Make();
        Assert.Equal(Chime.Rate, rate);
        Assert.InRange(data.Length / (double)rate, 0.3, 0.5);
        Assert.InRange(data.Max(Math.Abs), 0.3f, 1f);
    }
}
