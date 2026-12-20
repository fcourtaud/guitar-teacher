using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Evaluation;
using GuitarTeacher.Core.Songs;
using GuitarTeacher.Core.Strumming;
using GuitarTeacher.Interop;

namespace GuitarTeacher.Tests;

/// <summary>Lot 28: strokes read from the score, the strum pattern, and the rhythm screen.</summary>
public sealed class StrumTests : IDisposable
{
    // Invented: D strummed down and up in eighths, then a muted stroke and G with arrows.
    private const string Strummed = """
        \title "Grattage" \tempo 100
        \chord ("D" 2 3 2 0 x x)
        .
        :8 (2.1 3.2 2.3 0.4){ch "D" sd} (2.1 3.2 2.3 0.4){su} (x.4 x.5 x.6){sd} (2.1 3.2 2.3 0.4){su}
           (3.1 3.2 0.3 0.4 2.5 3.6){bd} (3.1 3.2 0.3 0.4 2.5 3.6){bu} :4 2.3 |
        """;

    // Two bars repeated: down, down-up, up-down-up on one chord, then the same with a muted stroke.
    private const string TwoBarPattern = """
        \title "Motif" \tempo 90
        .
        \ro :4 (0.1 1.2 0.3 2.4 3.5){sd} :8 (0.1 1.2 0.3 2.4 3.5){sd} (0.1 1.2 0.3 2.4 3.5){su} r (0.1 1.2 0.3 2.4 3.5){su} (0.1 1.2 0.3 2.4 3.5){sd} (0.1 1.2 0.3 2.4 3.5){su} |
        \rc 2 :4 (0.1 1.2 0.3 2.4 3.5){sd} :8 (x.4 x.5){sd} (0.1 1.2 0.3 2.4 3.5){su} r (0.1 1.2 0.3 2.4 3.5){su} (0.1 1.2 0.3 2.4 3.5){sd} (0.1 1.2 0.3 2.4 3.5){su} |
        """;

    private readonly string folder = Path.Combine(Path.GetTempPath(), $"gt-strum-{Guid.NewGuid():N}");

    public StrumTests() => Directory.CreateDirectory(folder);

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private Song Load(string text)
    {
        var path = Path.Combine(folder, $"{Guid.NewGuid():N}.tex");
        File.WriteAllText(path, text);
        return SongLoader.Load(path);
    }

    [Fact]
    public void Strokes_ArrowsAndMutedStrums_AreReadFromTheScore()
    {
        var song = Load(Strummed);
        var e = song.Events;
        Assert.Equal(7, e.Count);
        Assert.True(e[0].Techniques.HasFlag(Technique.StrumDown));
        Assert.True(e[1].Techniques.HasFlag(Technique.StrumUp));
        // Dead notes on every string struck: a muted strum, with no pitch to check.
        Assert.True(e[2].Techniques.HasFlag(Technique.MutedStrum));
        Assert.True(e[2].Techniques.HasFlag(Technique.StrumDown));
        Assert.Empty(e[2].Notes);
        Assert.True(e[2].IsStrum);
        // Brush arrows: down and up.
        Assert.True(e[4].Techniques.HasFlag(Technique.StrumDown));
        Assert.True(e[5].Techniques.HasFlag(Technique.StrumUp));
        Assert.Equal(6, e[4].Notes.Count);
        Assert.All(e.Take(6), x => Assert.True(x.IsStrum));
        // A single note is no strum, even with a stroke written.
        Assert.False(e[6].IsStrum);
        Assert.Equal(0, (int)(e[6].Techniques & (Technique.StrumDown | Technique.StrumUp | Technique.MutedStrum)));
    }

    [Fact]
    public void Strokes_AreReadFromAGuitarProFileToo()
    {
        // The same score written as Guitar Pro 7 by alphaTab, then read back like any .gp file.
        var bytes = new AlphaTab.Exporter.Gp7Exporter().Export(Load(Strummed).Score, null);
        var path = Path.Combine(folder, "grattage.gp");
        File.WriteAllBytes(path, bytes.Buffer.Raw.ToArray());
        var e = SongLoader.Load(path).Events;
        Assert.Equal(7, e.Count);
        Assert.True(e[0].Techniques.HasFlag(Technique.StrumDown));
        Assert.True(e[1].Techniques.HasFlag(Technique.StrumUp));
        Assert.True(e[2].Techniques.HasFlag(Technique.MutedStrum));
        Assert.Empty(e[2].Notes);
        Assert.True(e[4].Techniques.HasFlag(Technique.StrumDown));
        Assert.True(e[5].Techniques.HasFlag(Technique.StrumUp));
    }

    [Fact]
    public void Pattern_IsTheShortestGroupOfBarsThatRepeats()
    {
        var pattern = StrumPattern.FromSong(Load(TwoBarPattern));
        Assert.NotNull(pattern);
        Assert.Equal(2, pattern.BarCount);
        Assert.Equal(0, pattern.FirstBar);
        Assert.Equal(4, pattern.BeatsPerBar);
        Assert.Equal(90, pattern.Bpm, precision: 6);
        Assert.Equal(2 * 4 * 60.0 / 90, pattern.LengthSeconds, precision: 6);
        Assert.Equal(12, pattern.Strokes.Count);
        Assert.Equal(["1", "2", "&", "&", "4", "&"], pattern.Strokes.Take(6).Select(s => s.Count));
        Assert.Equal("↓↓↑↑↓↑", string.Concat(pattern.Strokes.Take(6).Select(s => s.Direction == StrokeDirection.Down ? "↓" : "↑")));
        Assert.True(pattern.Strokes[7].Muted);
        Assert.Equal(5, pattern.Strokes[7].Beat, precision: 6); // bar 2, « 2 »
        Assert.Equal((int)(Technique.MutedStrum | Technique.StrumDown), pattern.Strokes[7].EngineTechniques);
    }

    [Fact]
    public void Pattern_OfOneRepeatedBar_AndNoneWithoutStrums()
    {
        var once = "\\title \"Un\" . " + string.Concat(Enumerable.Repeat(":8 (0.1 1.2){sd} (0.1 1.2){su} (0.1 1.2){sd} (0.1 1.2){su} :4 (0.1 1.2){sd} (0.1 1.2){sd} | ", 3));
        var pattern = StrumPattern.FromSong(Load(once));
        Assert.NotNull(pattern);
        Assert.Equal(1, pattern.BarCount);
        Assert.Equal(["1", "&", "2", "&", "3", "4"], pattern.Strokes.Select(s => s.Count));

        Assert.Null(StrumPattern.FromSong(Load("\\title \"Notes\" . :4 3.6 0.5 2.4 0.3 |")));
    }

    [Theory]
    [InlineData(0, 4, "1")]
    [InlineData(0.5, 4, "&")]
    [InlineData(1.25, 4, "e")]
    [InlineData(3.75, 4, "a")]
    [InlineData(2.33, 4, "·")]
    [InlineData(3, 8, "4")]
    public void Counts_FollowTheBeat(double beat, int unit, string count) => Assert.Equal(count, StrumPattern.CountOf(beat, unit));

    [Theory]
    [InlineData(StrokeVerdict.OnTime, 0, StrokeColor.Green)]
    [InlineData(StrokeVerdict.OnTime, -80, StrokeColor.Green)]
    [InlineData(StrokeVerdict.OffTime, 81, StrokeColor.Orange)]
    [InlineData(StrokeVerdict.OffTime, -160, StrokeColor.Orange)]
    [InlineData(StrokeVerdict.OffTime, 161, StrokeColor.Red)]
    [InlineData(StrokeVerdict.Missed, 0, StrokeColor.Red)]
    public void Colors_GreenWithinTheTolerance_OrangeUpToTwice(StrokeVerdict verdict, double offset, StrokeColor color) =>
        Assert.Equal(color, RhythmRounds.ColorOf(verdict, offset, 80));

    [Fact]
    public void Rounds_CountStrokesOnTime_AndAMissedLastStrokeComingLateChangesNothing()
    {
        var rounds = new RhythmRounds(4, 80);
        var finished = new List<RhythmRound>();
        rounds.RoundFinished += finished.Add;
        rounds.Record(0, 0, StrokeVerdict.OnTime, 10);
        rounds.Record(0, 1, StrokeVerdict.OffTime, 120);
        rounds.Record(0, 2, StrokeVerdict.OnTime, -20);
        rounds.RecordExtra();
        // Round 1 starts before the missed verdict of round 0's last stroke comes.
        Assert.Equal(StrokeColor.Green, rounds.Record(1, 0, StrokeVerdict.OnTime, 0));
        Assert.Equal(StrokeColor.None, rounds.Record(0, 3, StrokeVerdict.Missed, 0));
        Assert.Equal(new RhythmRound(2, 4, 1, 1), Assert.Single(finished));
        Assert.Equal([StrokeColor.Green, StrokeColor.None, StrokeColor.None, StrokeColor.None], rounds.Colors);
    }

    [Fact]
    public void Rounds_ThreeAllGreenInARow_MasterTheRhythm()
    {
        var rounds = new RhythmRounds(2, 80);
        void Round(int n, double offset)
        {
            rounds.Record(n, 0, StrokeVerdict.OnTime, 0);
            rounds.Record(n, 1, offset <= 80 ? StrokeVerdict.OnTime : StrokeVerdict.OffTime, offset);
        }
        Round(0, 0); Round(1, 100); Round(2, 0); Round(3, 10); Round(4, 0);
        rounds.FinishRound();
        Assert.Equal(3, rounds.GreenStreak);
        Assert.True(rounds.Mastered);
        rounds.Reset();
        Assert.False(rounds.Mastered);
        Assert.Empty(rounds.Done);
    }

    // --- The screen ---------------------------------------------------------------------------------

    private sealed class FakeEngine : ITransport, IMetronome, IEvaluator
    {
        public List<string> Calls { get; } = [];
        public IReadOnlyList<ExpectedForEngine> Expected { get; private set; } = [];
        public IReadOnlyList<BeatTime> Beats { get; private set; } = [];
        public bool RhythmOnly, Guide;
        public void Play() => Calls.Add("Play");
        public void Pause() => Calls.Add("Pause");
        public void Seek(double positionSeconds) => Calls.Add(FormattableString.Invariant($"Seek {positionSeconds:0.###}"));
        public void SetTempo(double ratio) => Calls.Add(FormattableString.Invariant($"Tempo {ratio:0.###}"));
        public void SetLoop(double startSeconds, double endSeconds) => Calls.Add(FormattableString.Invariant($"Loop {startSeconds:0.###} {endSeconds:0.###}"));
        public void SetBeats(IReadOnlyList<BeatTime> beats) => Beats = beats;
        public void SetEnabled(bool on, float gain = 0.5f) => Calls.Add($"Metronome {on}");
        public void SetGuide(bool on, float gain = 0.6f) => Guide = on;
        public void LoadExpected(IReadOnlyList<ExpectedForEngine> events) => Expected = events;
        public void SetTolerances(float timingMs, float pitchCents) => Calls.Add($"Tolerances {timingMs}");
        public void SetWaitMode(bool on) { }
        public void SetRhythmOnly(bool on) => RhythmOnly = on;
    }

    private (RhythmViewModel Vm, FakeEngine Engine, List<bool> Lent) NewScreen(bool audioOpen = true)
    {
        var engine = new FakeEngine();
        var vm = new RhythmViewModel(engine, engine, engine, () => audioOpen);
        var lent = new List<bool>();
        vm.EngineLent += lent.Add;
        Assert.True(vm.Load(Load(TwoBarPattern), null, null, ToleranceProfile.Normal));
        return (vm, engine, lent);
    }

    [Fact]
    public void Screen_ShowsThePatternOnAGridOfEighths()
    {
        var (vm, _, _) = NewScreen();
        Assert.True(vm.HasPattern);
        Assert.Equal(8, vm.SlotsPerBar);
        Assert.Equal(16, vm.Slots.Count);
        Assert.Equal("1 & 2 & 3 & 4 &", string.Join(" ", vm.Slots.Take(8).Select(s => s.Count)));
        Assert.Equal("↓·↓↑·↑↓↑", string.Concat(vm.Slots.Take(8).Select(s => s.HasStroke ? s.Arrow : "·")));
        Assert.True(vm.Slots[10].Muted); // bar 2, « 2 »
        Assert.Equal(90, vm.Bpm);
    }

    [Fact]
    public void Play_BorrowsTheEngine_LaysTheRoundsEndToEnd_AndStopGivesItBack()
    {
        var (vm, engine, lent) = NewScreen();
        vm.Bpm = 60;
        vm.PlayCommand.Execute(null);
        Assert.True(vm.IsPlaying);
        Assert.Equal([true], lent);
        Assert.True(engine.RhythmOnly);
        Assert.False(engine.Guide);
        var pattern = vm.Pattern!;
        int repeats = RhythmViewModel.Repeats(pattern);
        Assert.Equal(pattern.Strokes.Count * repeats, engine.Expected.Count);
        Assert.Equal(13, engine.Expected[pattern.Strokes.Count + 1].Id);
        Assert.Equal(pattern.LengthSeconds + pattern.Strokes[1].Seconds, engine.Expected[13].TimeSeconds, precision: 9);
        Assert.Empty(engine.Expected[7].Midi); // the muted stroke
        Assert.Contains("Tempo 0.667", engine.Calls);
        Assert.Contains(FormattableString.Invariant($"Loop 0 {repeats * pattern.LengthSeconds:0.###}"), engine.Calls);
        Assert.Equal(4 + pattern.BeatCount * repeats, engine.Beats.Count);
        Assert.True(engine.Beats[0].Time < 0); // a bar of count-in

        vm.Bpm = 72; // live tempo change
        Assert.Equal("Tempo 0.8", engine.Calls[^1]);

        vm.PlayCommand.Execute(null);
        Assert.True(vm.IsIdle);
        Assert.False(engine.RhythmOnly);
        Assert.Equal([true, false], lent);
    }

    [Fact]
    public void Listen_PlaysTheGuide_WithoutJudging()
    {
        var (vm, engine, _) = NewScreen();
        vm.ListenCommand.Execute(null);
        Assert.True(vm.IsListening);
        Assert.True(engine.Guide);
        Assert.False(engine.RhythmOnly);
        vm.OnVerdict(0, GtResult.Correct, 0);
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Evaluation, ExpectedId = 1, Result = GtResult.Missed });
        Assert.All(vm.Slots, s => Assert.Equal(StrokeColor.None, s.Color));
        vm.Stop();
        Assert.False(engine.Guide);
    }

    [Fact]
    public void WithoutAudio_TheScreenSaysSo()
    {
        var (vm, _, lent) = NewScreen(audioOpen: false);
        vm.PlayCommand.Execute(null);
        Assert.True(vm.IsIdle);
        Assert.Empty(lent);
        Assert.False(string.IsNullOrEmpty(vm.Error));
    }

    [Fact]
    public void Verdicts_ColourTheArrows_AndEachRoundIsSummed()
    {
        var (vm, _, _) = NewScreen();
        vm.PlayCommand.Execute(null);
        int count = vm.Pattern!.Strokes.Count;
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Evaluation, ExpectedId = 0, Result = GtResult.Correct, OffsetMs = 12 });
        vm.OnVerdict(1, GtResult.Timing, 120);
        vm.OnVerdict(2, GtResult.Timing, -200);
        vm.OnVerdict(-1, GtResult.Extra, 0);
        Assert.Equal(StrokeColor.Green, vm.Slots[0].Color);
        Assert.Equal(StrokeColor.Orange, vm.Slots[2].Color);
        Assert.Equal(StrokeColor.Red, vm.Slots[3].Color);
        for (int i = 3; i < count; i++)
            vm.OnVerdict(i, GtResult.Correct, 0);
        Assert.Equal("", vm.RoundText);

        vm.OnVerdict(count, GtResult.Correct, 0); // next round
        Assert.Equal("Dernier tour : 10 coups sur 12 au bon moment, 1 un peu décalé, 1 coup en trop", vm.RoundText);
        Assert.Equal("Derniers tours : 10/12", vm.TrendText);
        Assert.Equal(StrokeColor.Green, vm.Slots[0].Color);
        Assert.Equal(StrokeColor.None, vm.Slots[2].Color); // waits for its turn again
        Assert.False(vm.MasteredVisible);
    }

    [Fact]
    public void ThreeCleanRounds_OfferToPlayOnTheTablature()
    {
        var (vm, _, _) = NewScreen();
        bool back = false;
        vm.BackRequested += () => back = true;
        vm.PlayCommand.Execute(null);
        int count = vm.Pattern!.Strokes.Count;
        for (int round = 0; round < 3; round++)
            for (int i = 0; i < count; i++)
                vm.OnVerdict(round * count + i, GtResult.Correct, 5);
        vm.PlayCommand.Execute(null); // stop: the round in progress ends
        Assert.True(vm.MasteredVisible);
        Assert.Equal("Derniers tours : 12/12 · 12/12 · 12/12", vm.TrendText);

        vm.Bpm += 4; // another tempo, the rounds start again
        Assert.False(vm.MasteredVisible);
        vm.BackToSongCommand.Execute(null);
        Assert.True(back);
    }

    [Fact]
    public void AfterTheLastRound_TheTransportComesBack_AndTheScreenStops()
    {
        var (vm, _, lent) = NewScreen();
        vm.PlayCommand.Execute(null);
        var pattern = vm.Pattern!;
        double end = RhythmViewModel.Repeats(pattern) * pattern.LengthSeconds;
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Position, Midi = 1, PositionSeconds = -1 }); // count-in
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Position, Midi = 1, PositionSeconds = end - 0.05 });
        Assert.True(vm.IsPlaying);
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Position, Midi = 1, PositionSeconds = 0.02 });
        Assert.True(vm.IsIdle);
        Assert.Equal([true, false], lent);
    }

    [Fact]
    public void LeavingTheScreen_GivesTheSongScreenItsOwnSettingsBack()
    {
        var engine = new FakeEngine();
        var song = new SongViewModel(engine, () => true, engine, engine)
        {
            PracticeStore = new GuitarTeacher.Core.Settings.SettingsStore(Path.Combine(folder, "settings.json")),
        };
        var path = Path.Combine(folder, "grattage.tex");
        File.WriteAllText(path, TwoBarPattern);
        Assert.True(song.Open(path), song.Error);
        song.TempoPercent = 80;
        song.LoopFromBar = 1;
        song.LoopToBar = 2;
        song.LoopEnabled = true;
        int songEvents = engine.Expected.Count;
        Assert.True(songEvents > 0);

        var rhythm = new RhythmViewModel(engine, engine, engine, () => true);
        rhythm.EngineLent += song.LendEngine;
        Assert.True(rhythm.Load(song.Song!, 0, 1, song.Tolerance));
        rhythm.Bpm = 70;
        rhythm.PlayCommand.Execute(null);
        Assert.True(engine.RhythmOnly);
        Assert.NotEqual(songEvents, engine.Expected.Count);
        Assert.True(song.EngineLent);

        rhythm.Stop();
        Assert.False(engine.RhythmOnly);
        Assert.False(song.EngineLent);
        Assert.Equal(songEvents, engine.Expected.Count);
        Assert.Equal(song.Song!.Events.Count, engine.Expected.Count);
        Assert.Equal("Tempo 0.8", engine.Calls.Last(c => c.StartsWith("Tempo", StringComparison.Ordinal)));
        var (start, endLoop) = song.ActiveLoop!.Value;
        Assert.Equal(FormattableString.Invariant($"Loop {start:0.###} {endLoop:0.###}"), engine.Calls.Last(c => c.StartsWith("Loop", StringComparison.Ordinal)));
        Assert.Equal(song.GuideOn, engine.Guide);
    }

    [Fact]
    public void Position_LightsTheSlotPlayed_InEveryRound()
    {
        var (vm, _, _) = NewScreen();
        vm.PlayCommand.Execute(null);
        var pattern = vm.Pattern!;
        double eighth = pattern.BeatSeconds / 2;
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Position, Midi = 1, PositionSeconds = pattern.LengthSeconds + 3 * eighth + 0.01 });
        Assert.Equal(3, vm.Slots.ToList().FindIndex(s => s.IsCurrent));
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Position, Midi = 1, PositionSeconds = -0.5 });
        Assert.DoesNotContain(vm.Slots, s => s.IsCurrent);
    }

    private sealed class AwakeFlag : GuitarTeacher.App.Services.IKeepAwake
    {
        public bool Awake;
        public void Set(bool awake) => Awake = awake;
    }

    [Fact]
    public void RhythmScreen_KeepsTheComputerAwake_WhileThePatternIsListenedToOrPlayed()
    {
        var (vm, _, _) = NewScreen();
        var awake = new AwakeFlag();
        vm.KeepAwake = awake;

        vm.ListenCommand.Execute(null);
        Assert.True(awake.Awake);
        vm.Stop();
        Assert.False(awake.Awake);

        vm.PlayCommand.Execute(null);
        Assert.True(awake.Awake);
        vm.PlayCommand.Execute(null); // stop
        Assert.False(awake.Awake);
    }
}
