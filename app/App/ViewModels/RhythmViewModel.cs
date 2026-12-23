using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.Evaluation;
using GuitarTeacher.Core.Localization;
using GuitarTeacher.Core.Songs;
using GuitarTeacher.Core.Strumming;
using GuitarTeacher.Interop;

namespace GuitarTeacher.App.ViewModels;

/// <summary>
/// Lot 28, « Travailler le rythme »: the strum pattern of the passage, big arrows on the beats, to
/// listen to at any tempo, then to play strings muted (only the moment of each stroke is judged),
/// round after round, before playing it for real on the tablature. Borrows the engine from the song
/// screen while it listens or plays (like the recording screen).
/// </summary>
public partial class RhythmViewModel : ViewModelBase
{
    private readonly ITransport? transport;
    private readonly IMetronome? metronome;
    private readonly IEvaluator? evaluator;
    private readonly Func<bool> isAudioOpen;
    private RhythmRounds rounds = new(0, 80);
    private double toleranceMs = 80;
    private ToleranceProfile profile = ToleranceProfile.Normal;
    private double slotSeconds = 1;
    private double lastPosition = double.NegativeInfinity;

    public RhythmViewModel(ITransport? transport = null, IMetronome? metronome = null, IEvaluator? evaluator = null,
                           Func<bool>? isAudioOpen = null)
    {
        this.transport = transport;
        this.metronome = metronome;
        this.evaluator = evaluator;
        this.isAudioOpen = isAudioOpen ?? (() => false);
    }

    /// <summary>What the screen does with the pattern.</summary>
    public enum RhythmMode
    {
        Idle,
        Listening,
        Playing,
    }

    /// <summary>One place of the grid (an eighth or a sixteenth): its count, and the stroke there if any.</summary>
    public sealed partial class Slot(string count, bool onBeat) : ObservableObject
    {
        public string Count { get; } = count;
        public bool OnBeat { get; } = onBeat;
        public int StrokeIndex { get; init; } = -1;
        public bool HasStroke => StrokeIndex >= 0;
        /// <summary>« ↓ », « ↑ », or « • » for a stroke without a written direction.</summary>
        public string Arrow { get; init; } = "";
        public bool Muted { get; init; }
        [ObservableProperty] private StrokeColor color;
        [ObservableProperty] private bool isCurrent;
        public bool IsGreen => Color == StrokeColor.Green;
        public bool IsOrange => Color == StrokeColor.Orange;
        public bool IsRed => Color == StrokeColor.Red;

        partial void OnColorChanged(StrokeColor value)
        {
            OnPropertyChanged(nameof(IsGreen));
            OnPropertyChanged(nameof(IsOrange));
            OnPropertyChanged(nameof(IsRed));
        }
    }

    /// <summary>Raised to borrow the engine from the song screen (true), or give it back (false).</summary>
    public event Action<bool>? EngineLent;

    /// <summary>Back to the song screen (« Jouer sur la tablature »).</summary>
    public event Action? BackRequested;

    /// <summary>Lot 29: the audio screen, to say when the interface was never calibrated (set by the app).</summary>
    public AudioSetupViewModel? Audio { get; set; }

    /// <summary>Raised to open the audio screen on its calibration.</summary>
    public event Action? CalibrationRequested;

    [RelayCommand]
    private void OpenCalibration()
    {
        Stop();
        CalibrationRequested?.Invoke();
    }

    public StrumPattern? Pattern { get; private set; }

    public ObservableCollection<Slot> Slots { get; } = [];

    /// <summary>Slots per row of the grid (one bar).</summary>
    [ObservableProperty] private int slotsPerBar = 8;

    [ObservableProperty] private string title = "";
    [ObservableProperty] private string subtitle = "";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TempoText))]
    private int bpm = 90;
    [ObservableProperty] private int minBpm = 40;
    [ObservableProperty] private int maxBpm = 200;
    [ObservableProperty] private bool metronomeOn = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListening), nameof(IsPlaying), nameof(IsIdle), nameof(ListenLabel), nameof(PlayLabel))]
    private RhythmMode mode;

    [ObservableProperty] private string roundText = "";
    [ObservableProperty] private string trendText = "";
    /// <summary>Lot 26 on this screen too: no sleep while the pattern is listened to or played.</summary>
    public GuitarTeacher.App.Services.IKeepAwake KeepAwake { get; set; } = new GuitarTeacher.App.Services.NoKeepAwake();

    partial void OnModeChanged(RhythmMode value) => KeepAwake.Set(value != RhythmMode.Idle);

    [ObservableProperty] private bool masteredVisible;
    [ObservableProperty] private string? error;

    public bool HasPattern => Pattern is not null;
    public bool IsListening => Mode == RhythmMode.Listening;
    public bool IsPlaying => Mode == RhythmMode.Playing;
    public bool IsIdle => Mode == RhythmMode.Idle;
    public string TempoText => Lang.F(Ui.Strum_TempoBpm, Bpm);
    public string ListenLabel => IsListening ? Ui.Strum_Arreter : Ui.Strum_EcouterMotif;
    public string PlayLabel => IsPlaying ? Ui.Strum_Arreter : Ui.Strum_JouerCordesEtouffees;

    /// <summary>
    /// Takes the pattern of a song's passage (score bars, 0-based; null: the first strummed bars),
    /// at the song's tempo, with the timing tolerance of the song screen. False: no strum there.
    /// </summary>
    public bool Load(Song song, int? fromBar, int? toBar, ToleranceProfile tolerance)
    {
        Stop();
        var pattern = StrumPattern.FromSong(song, fromBar, toBar) ?? StrumPattern.FromSong(song);
        Pattern = pattern;
        OnPropertyChanged(nameof(HasPattern));
        Slots.Clear();
        RoundText = "";
        TrendText = "";
        MasteredVisible = false;
        Error = null;
        profile = tolerance;
        toleranceMs = ToleranceProfiles.Values(tolerance).TimingMs;
        if (pattern is null)
        {
            Title = song.Title;
            Subtitle = Ui.Strum_AucunGrattage;
            return false;
        }
        Title = song.Title;
        Subtitle = pattern.BarCount == 1
            ? Lang.F(Ui.Strum_MotifUneMesure, pattern.FirstBar + 1, pattern.BeatsPerBar, pattern.BeatUnit)
            : Lang.F(Ui.Strum_MotifMesures, pattern.FirstBar + 1, pattern.FirstBar + pattern.BarCount, pattern.BeatsPerBar, pattern.BeatUnit);
        BuildSlots(pattern);
        rounds = new RhythmRounds(pattern.Strokes.Count, toleranceMs);
        rounds.RoundFinished += OnRoundFinished;
        int songBpm = (int)Math.Round(pattern.Bpm);
        MinBpm = Math.Max(20, (int)Math.Round(pattern.Bpm * 0.4));
        MaxBpm = Math.Max(MinBpm + 1, (int)Math.Round(pattern.Bpm * 1.5));
        Bpm = Math.Clamp(songBpm, MinBpm, MaxBpm);
        return true;
    }

    /// <summary>The grid: eighths, or sixteenths when a stroke falls between two eighths.</summary>
    private void BuildSlots(StrumPattern pattern)
    {
        bool sixteenths = pattern.BeatUnit <= 4 && pattern.Strokes.Any(s => Math.Abs(s.Beat * 2 - Math.Round(s.Beat * 2)) > 0.05);
        int perBeat = pattern.BeatUnit >= 8 ? 1 : sixteenths ? 4 : 2;
        SlotsPerBar = pattern.BeatsPerBar * perBeat;
        slotSeconds = pattern.BeatSeconds / perBeat;
        int total = SlotsPerBar * pattern.BarCount;
        for (int i = 0; i < total; i++)
        {
            double beatInBar = (double)(i % SlotsPerBar) / perBeat;
            var stroke = pattern.Strokes.FirstOrDefault(s => (int)Math.Round(s.Beat * perBeat) == i);
            Slots.Add(new Slot(StrumPattern.CountOf(beatInBar, pattern.BeatUnit), i % perBeat == 0)
            {
                StrokeIndex = stroke?.Index ?? -1,
                Arrow = stroke is null ? "" : stroke.Direction switch { StrokeDirection.Down => "↓", StrokeDirection.Up => "↑", _ => "•" },
                Muted = stroke?.Muted == true,
            });
        }
    }

    partial void OnBpmChanged(int value)
    {
        if (Pattern is { } pattern && !IsIdle)
            transport?.SetTempo(Math.Clamp(value / pattern.Bpm, 0.1, 4.0));
        rounds.Reset(); // another tempo: the rounds start again
        TrendText = "";
        MasteredVisible = false;
    }

    partial void OnMetronomeOnChanged(bool value)
    {
        if (!IsIdle)
            metronome?.SetEnabled(value);
    }

    [RelayCommand]
    private void Listen()
    {
        if (IsListening)
            Stop();
        else
            Start(RhythmMode.Listening);
    }

    [RelayCommand]
    private void Play()
    {
        if (IsPlaying)
            Stop();
        else
            Start(RhythmMode.Playing);
    }

    [RelayCommand]
    private void SlowerTempo() => Bpm = Math.Max(MinBpm, Bpm - 4);

    [RelayCommand]
    private void FasterTempo() => Bpm = Math.Min(MaxBpm, Bpm + 4);

    [RelayCommand]
    private void BackToSong()
    {
        Stop();
        BackRequested?.Invoke();
    }

    private void Start(RhythmMode next)
    {
        if (Pattern is not { } pattern)
            return;
        if (!isAudioOpen() || transport is null)
        {
            Error = Ui.Strum_OuvrirAudio;
            return;
        }
        if (!IsIdle)
            Stop();
        Error = null;
        EngineLent?.Invoke(true);
        evaluator?.LoadExpected(Expected(pattern));
        evaluator?.SetWaitMode(false);
        evaluator?.SetRhythmOnly(next == RhythmMode.Playing);
        var (timing, pitch) = ToleranceProfiles.Values(profile);
        evaluator?.SetTolerances(timing, pitch);
        metronome?.SetBeats(Beats(pattern, Repeats(pattern)));
        metronome?.SetEnabled(MetronomeOn);
        // Listening: the engine's guide voice plays the strokes (muted ones as a click), at full volume.
        metronome?.SetGuide(next == RhythmMode.Listening, 0.6f);
        transport.SetTempo(Math.Clamp(Bpm / pattern.Bpm, 0.1, 4.0));
        transport.SetLoop(0, Repeats(pattern) * pattern.LengthSeconds);
        transport.Seek(-pattern.BarSeconds); // a bar of clicks first
        transport.Play();
        foreach (var slot in Slots)
            slot.Color = StrokeColor.None;
        lastPosition = double.NegativeInfinity;
        Mode = next;
    }

    /// <summary>Stops listening or playing and gives the engine back to the song screen.</summary>
    public void Stop()
    {
        if (IsIdle)
            return;
        bool wasPlaying = IsPlaying;
        transport?.Pause();
        transport?.SetLoop(0, 0);
        metronome?.SetGuide(false);
        evaluator?.SetRhythmOnly(false);
        Mode = RhythmMode.Idle;
        foreach (var slot in Slots)
            slot.IsCurrent = false;
        if (wasPlaying)
            rounds.FinishRound();
        EngineLent?.Invoke(false);
    }

    /// <summary>
    /// Rounds laid one after the other (about five minutes), rather than the transport looping on one:
    /// a stroke a little early on the first beat falls before the loop's end, where its event of the
    /// next round would not be waiting yet.
    /// </summary>
    public static int Repeats(StrumPattern pattern) => Math.Clamp((int)Math.Ceiling(300 / pattern.LengthSeconds), 8, 400);

    /// <summary>The strokes of every round for the engine: the id of a stroke is round × strokes + index.</summary>
    public static List<ExpectedForEngine> Expected(StrumPattern pattern)
    {
        var events = new List<ExpectedForEngine>();
        int count = pattern.Strokes.Count, repeats = Repeats(pattern);
        for (int round = 0; round < repeats; round++)
            for (int i = 0; i < count; i++)
            {
                var stroke = pattern.Strokes[i];
                double next = i + 1 < count ? pattern.Strokes[i + 1].Seconds : pattern.LengthSeconds;
                events.Add(new ExpectedForEngine(round * count + i, round * pattern.LengthSeconds + stroke.Seconds, next - stroke.Seconds,
                                                 stroke.Muted ? Array.Empty<int>() : stroke.Midi, stroke.EngineTechniques));
            }
        return events;
    }

    /// <summary>The metronome grid of the rounds, with one bar of count-in before them.</summary>
    public static List<BeatTime> Beats(StrumPattern pattern, int repeats = 1)
    {
        var beats = new List<BeatTime>();
        for (int k = 0; k < pattern.BeatsPerBar; k++)
            beats.Add(new BeatTime(-pattern.BarSeconds + k * pattern.BeatSeconds, k == 0));
        for (int k = 0; k < pattern.BeatCount * repeats; k++)
            beats.Add(new BeatTime(k * pattern.BeatSeconds, k % pattern.BeatsPerBar == 0));
        return beats;
    }

    /// <summary>Called by the event pump for every engine event (ignored unless this screen listens or plays).</summary>
    public void OnEngineEvent(in GtEvent e)
    {
        if (IsIdle || Pattern is null)
            return;
        if (e.Type == GtEventType.Position)
        {
            // The rounds laid end to end are over (about five minutes): the transport came back to
            // the start, where the round numbers would start again. Stop there.
            if (e.PositionSeconds < lastPosition - Pattern.LengthSeconds / 2)
            {
                Stop();
                return;
            }
            lastPosition = e.PositionSeconds;
            int current = e.PositionSeconds < 0 ? -1 : (int)Math.Floor(e.PositionSeconds % Pattern.LengthSeconds / slotSeconds + 1e-6);
            for (int i = 0; i < Slots.Count; i++)
                Slots[i].IsCurrent = i == current;
            return;
        }
        if (e.Type == GtEventType.Evaluation && IsPlaying)
            OnVerdict(e.ExpectedId, e.Result, e.OffsetMs);
    }

    /// <summary>The rounds played since the last tempo change or pattern.</summary>
    public RhythmRounds Rounds => rounds;

    /// <summary>
    /// A verdict of the engine on a stroke (expected id = round × strokes + stroke index, see
    /// <see cref="Expected"/>), or an extra stroke (-1).
    /// </summary>
    public void OnVerdict(int expectedId, GtResult result, double offsetMs)
    {
        if (Pattern is not { } pattern || !IsPlaying)
            return; // listening: the guide plays, nothing is judged
        if (result == GtResult.Extra || expectedId < 0)
        {
            rounds.RecordExtra();
            return;
        }
        int count = pattern.Strokes.Count, strokeIndex = expectedId % count, round = expectedId / count;
        var verdict = result switch
        {
            GtResult.Correct => StrokeVerdict.OnTime,
            GtResult.Missed => StrokeVerdict.Missed,
            _ => StrokeVerdict.OffTime,
        };
        // Coloured by the real offset: the engine's « right » is within the tolerance already.
        bool newRound = round > rounds.Round;
        var color = rounds.Record(round, strokeIndex, verdict, result == GtResult.Correct ? Math.Min(Math.Abs(offsetMs), toleranceMs) : offsetMs);
        if (color == StrokeColor.None)
            return; // too late for its round
        foreach (var slot in Slots)
            if (slot.StrokeIndex == strokeIndex)
                slot.Color = color;
            else if (newRound)
                slot.Color = StrokeColor.None; // a new round: the other strokes wait for their turn
    }

    private void OnRoundFinished(RhythmRound round)
    {
        string text = Lang.F(round.Total == 1 ? Ui.Strum_TourUnCoup : Ui.Strum_TourCoups, round.OnTime, round.Total);
        if (round.Orange > 0)
            text += Lang.F(round.Orange == 1 ? Ui.Strum_UnDecale : Ui.Strum_NDecales, round.Orange);
        if (round.Extras > 0)
            text += Lang.F(round.Extras == 1 ? Ui.Strum_UnEnTrop : Ui.Strum_NEnTrop, round.Extras);
        RoundText = text;
        var recent = rounds.Done.TakeLast(5).Select(r => $"{r.OnTime}/{r.Total}");
        TrendText = Lang.F(Ui.Strum_DerniersTours, string.Join(" · ", recent));
        MasteredVisible = rounds.Mastered;
    }

#if DEBUG
    /// <summary>Debug builds, <c>--demo-rhythm</c>: a round of made-up verdicts, to see the colours without a guitar.</summary>
    public void ShowDemoVerdicts()
    {
        if (Pattern is null)
            return;
        Mode = RhythmMode.Playing;
        double[] offsets = [10, -60, 120, 30, 0, -200, 15, 95, 20, -10, 40, 5];
        int count = Pattern.Strokes.Count;
        for (int round = 0; round < 2; round++)
            for (int i = 0; i < count; i++)
            {
                double offset = offsets[(i + 3 * round) % offsets.Length];
                OnVerdict(round * count + i, Math.Abs(offset) <= toleranceMs ? GtResult.Correct : GtResult.Timing, offset);
            }
        Mode = RhythmMode.Idle;
    }

    /// <summary>Debug builds, <c>--demo-listen</c>: the screen as while listening, a stroke lit.</summary>
    public void ShowDemoListening()
    {
        Mode = RhythmMode.Listening;
        if (Slots.Count > 3)
            Slots[3].IsCurrent = true;
    }
#endif
}
