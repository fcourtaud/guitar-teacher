using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.App.Resources;
using GuitarTeacher.App.Services;
using GuitarTeacher.Core.Evaluation;
using GuitarTeacher.Core.Localization;
using GuitarTeacher.Core.Songs;
using GuitarTeacher.Interop;

namespace GuitarTeacher.App.ViewModels;

/// <summary>
/// Lot 27: the laps of the practice loop (the score of each pass, live, in the report and the history),
/// the tempo that rises as the loop is mastered (never while there are faults, in proportion to the
/// success), announced on screen and by a voice in the headphones.
/// </summary>
public partial class SongViewModel
{
    /// <summary>The laps of the loop in the session under way.</summary>
    public LoopLapTracker LapTracker { get; } = new();

    private TempoRamp? ramp;
    private TempoRamp Ramp => ramp ??= new TempoRamp(RampSettings());

    /// <summary>« Tour 7 — 80 % (tour 6 : 70 %) » while a loop is played; empty otherwise.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLapText))]
    private string lapText = "";

    public bool HasLapText => LapText.Length > 0;

    /// <summary>The automatic rise of the tempo in a loop (off by default).</summary>
    [ObservableProperty] private bool autoTempo;

    /// <summary>The rise announced by a voice in the headphones.</summary>
    [ObservableProperty] private bool autoTempoVoice = true;

    /// <summary>Faultless laps in a row before the tempo goes up.</summary>
    [ObservableProperty] private int autoTempoLaps = 2;

    /// <summary>The largest rise, in points of tempo percent.</summary>
    [ObservableProperty] private int autoTempoMaxStep = 5;

    /// <summary>The ceiling of the rise (percent of the song's tempo).</summary>
    [ObservableProperty] private int autoTempoMax = 100;

    /// <summary>« La prochaine boucle sera plus rapide : 84 → 88 », shown a few seconds.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRampMessage))]
    private string rampMessage = "";

    public bool HasRampMessage => RampMessage.Length > 0;

    /// <summary>« Revenir au tempo précédent » is possible (the ramp raised the tempo).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BackTempoText), nameof(CanGoBackTempo))]
    private int? previousTempo;

    public bool CanGoBackTempo => PreviousTempo is not null;

    public string BackTempoText => PreviousTempo is { } p ? Lang.F(Ui.Laps_RevenirTempo, p) : "";

    /// <summary>How long the announcement stays on screen.</summary>
    public const double RampMessageSeconds = 4;

    /// <summary>The voice of the announcements (Windows' speech synthesis in the app; a fake in tests; null: a chime only).</summary>
    public IAnnouncementVoice? AnnouncementVoice { get; set; }

    private int? pendingTempo;
    private int applyAtLap;
    private bool rampChanging;
    private double rampMessageAt;

    // The clips sent to the engine: 0 is the chime, the others the phrases (text → index), with their length.
    private readonly Dictionary<string, int> phraseClips = [];
    private readonly List<double> clipSeconds = [];
    private int clipsVersion;

    // A new set of clips replaces the old one in the engine, which stops the one playing: while an
    // announcement is said, the new set waits for its end.
    private double voiceBusyUntil;
    private Action? heldClips;

    private TempoRampSettings RampSettings() => new()
    {
        Enabled = AutoTempo,
        Voice = AutoTempoVoice,
        PerfectLaps = Math.Clamp(AutoTempoLaps, 1, 10),
        MaxStep = Math.Clamp(AutoTempoMaxStep, 2, 20),
        MaxTempoPercent = Math.Clamp(AutoTempoMax, 40, 150),
        MinStep = rampMinStep,
        FailedLaps = rampFailedLaps,
        FailedBelow = rampFailedBelow,
    };

    // Kept in the settings file, not shown on screen.
    private int rampMinStep = 2, rampFailedLaps = 3;
    private double rampFailedBelow = 60;

    partial void OnAutoTempoChanged(bool value) => OnRampSettingsChanged();
    partial void OnAutoTempoVoiceChanged(bool value) => OnRampSettingsChanged();
    partial void OnAutoTempoLapsChanged(int value) => OnRampSettingsChanged();
    partial void OnAutoTempoMaxStepChanged(int value) => OnRampSettingsChanged();
    partial void OnAutoTempoMaxChanged(int value) => OnRampSettingsChanged();

    private void OnRampSettingsChanged()
    {
        Ramp.Settings = RampSettings();
        if (!AutoTempo)
            pendingTempo = null;
        PrepareAnnouncements();
        SavePractice();
    }

    private void HookLaps()
    {
        LapTracker.LapStarted += OnLapStarted;
        LapTracker.LapSettled += OnLapSettled;
        LapTracker.LapClosed += _ => UpdateLapText();
    }

    /// <summary>The loop as the tracker sees it, from the active loop (null without one).</summary>
    private void UpdateLapSpan()
    {
        if (Song is not { } song || ActiveLoop is not { } loop || IsListening)
        {
            LapTracker.SetLoop(null);
            UpdateLapText();
            return;
        }
        var times = song.Events.Where(e => e.TimeSeconds >= loop.Start - 1e-6 && e.TimeSeconds < loop.End - 1e-6)
            .ToDictionary(e => e.Id, e => e.TimeSeconds);
        LoopSpan span;
        if (PointLoop is { } p)
        {
            var (fromBar, fromBeat) = BarAndBeatOf(song, song.Events[p.FirstEvent].TimeSeconds);
            var (toBar, toBeat) = BarAndBeatOf(song, song.Events[p.LastEvent].TimeSeconds);
            span = new LoopSpan(loop.Start, loop.End, times, fromBar, toBar, fromBeat, toBeat);
        }
        else
        {
            span = new LoopSpan(loop.Start, loop.End, times, LoopFromBar, LoopToBar);
        }
        if (LapTracker.Span is { } before && (before.Start != span.Start || before.End != span.End))
            Ramp.Reset(); // another passage: its tempo is learned again
        LapTracker.SetLoop(span);
        PreviousTempo = Ramp.Previous;
        UpdateLapText();
    }

    private static (int Bar, int Beat) BarAndBeatOf(Song song, double time)
    {
        int bar = song.Bars.FirstOrDefault(b => time >= b.StartSeconds - 1e-6 && time < b.EndSeconds - 1e-6)?.BarIndex ?? 0;
        int beat = song.Beats.Count(b => b.Time >= song.Bars[Math.Clamp(bar, 0, song.Bars.Count - 1)].StartSeconds - 1e-6 && b.Time <= time + 1e-6);
        return (bar + 1, Math.Max(1, beat));
    }

    private void OnLapStarted(int number)
    {
        if (pendingTempo is { } tempo && number >= applyAtLap)
        {
            pendingTempo = null;
            SetTempoByRamp(tempo);
        }
        UpdateLapText();
    }

    private void OnLapSettled(LapRecord lap)
    {
        UpdateLapText();
        if (!AutoTempo || pendingTempo is not null)
            return;
        if (Ramp.OnLap(lap, TempoPercent) is not { } change)
            return;
        // The lap after the one under way is played at the new tempo: the next one when this lap is
        // still being played (its last note just judged), the one after when it already ended.
        int playing = LapTracker.Current?.Number ?? lap.Number;
        applyAtLap = Math.Max(playing, lap.Number) + 1;
        pendingTempo = change.To; // « Revenir au tempo précédent » once it is applied
        Announce(change);
    }

    private void SetTempoByRamp(int tempo)
    {
        rampChanging = true;
        try
        {
            TempoPercent = Math.Clamp(tempo, 40, 150);
        }
        finally
        {
            rampChanging = false;
        }
        PreviousTempo = Ramp.Previous;
        PrepareAnnouncements();
    }

    /// <summary>Called when the tempo changes: a change by hand starts the ramp again.</summary>
    private void OnTempoChangedForLaps(int value)
    {
        LapTracker.SetTempo(value);
        if (!rampChanging)
        {
            Ramp.Reset();
            pendingTempo = null;
            PreviousTempo = null;
            PrepareAnnouncements();
        }
    }

    /// <summary>« Revenir au tempo précédent »: the tempo before the last rise, at once.</summary>
    [RelayCommand]
    private void BackTempo()
    {
        if (Ramp.Back() is not { } tempo)
            return;
        pendingTempo = null;
        SetTempoByRamp(tempo);
        RampMessage = "";
    }

    /// <summary>The tempo in bpm at the loop's start (a song may change tempo), at <paramref name="percent"/> %.</summary>
    private int Bpm(int percent)
    {
        if (Song is not { InitialTempo: > 0 } song)
            return percent;
        double tempo = song.InitialTempo;
        double at = LapTracker.Span?.Start ?? 0;
        double BeatAt(double t)
        {
            var next = song.Beats.FirstOrDefault(b => b.Time >= t - 1e-6);
            var after = next is null ? null : song.Beats.FirstOrDefault(b => b.Time > next.Time + 1e-6);
            return next is null || after is null ? 0 : after.Time - next.Time;
        }
        double first = BeatAt(0), here = BeatAt(at);
        if (first > 0 && here > 0)
            tempo *= first / here;
        return (int)Math.Round(tempo * percent / 100.0, MidpointRounding.AwayFromZero);
    }

    private void Announce(TempoChange change)
    {
        RampMessage = Lang.F(change.Faster ? Ui.Laps_PlusRapide : Ui.Laps_PlusLente, Bpm(change.From), Bpm(change.To));
        rampMessageAt = Host.Elapsed.TotalSeconds;
        if (!AutoTempoVoice)
            return;
        string phrase = Phrase(change);
        int index = phraseClips.TryGetValue(phrase, out int known) ? known : ChimeClip;
        metronome?.PlayVoiceClip(index);
        voiceBusyUntil = Host.Elapsed.TotalSeconds + (index < clipSeconds.Count ? clipSeconds[index] : 0.5) + 0.1;
    }

    /// <summary>Hides the announcement after a few seconds (called with each frame).</summary>
    private void UpdateRampMessage()
    {
        if (heldClips is { } held && Host.Elapsed.TotalSeconds >= voiceBusyUntil)
        {
            heldClips = null;
            held();
        }
        if (HasRampMessage && Host.Elapsed.TotalSeconds - rampMessageAt > RampMessageSeconds)
            RampMessage = "";
    }

    private string Phrase(TempoChange change) => Lang.F(change.Faster ? Ui.Laps_VoixPlusVite : Ui.Laps_VoixMoinsVite, Bpm(change.To));

    /// <summary>Index of the chime among the clips: the announcement when no voice says it.</summary>
    public const int ChimeClip = 0;

    /// <summary>
    /// Synthesizes, ahead of time, the phrases the next decision can need (each possible rise, the
    /// way back), so the announcement plays at once: the voice is made off the audio thread, then
    /// handed to the engine as clips. Without a voice for the language: the chime only.
    /// </summary>
    private void PrepareAnnouncements()
    {
        if (metronome is null || !AutoTempo || !AutoTempoVoice)
            return;
        int version = ++clipsVersion;
        var phrases = Ramp.PossibleRises(TempoPercent).Select(t => Phrase(new TempoChange(TempoPercent, t))).ToList();
        if (Ramp.Previous is { } back)
            phrases.Add(Phrase(new TempoChange(TempoPercent, back)));
        string language = Lang.Current;
        var voice = AnnouncementVoice;
        var chime = Chime.Make();

        void Send(IReadOnlyList<(string Text, (int Rate, float[] Data)? Clip)> spoken)
        {
            if (version != clipsVersion)
                return;
            if (Host.Elapsed.TotalSeconds < voiceBusyUntil)
            {
                heldClips = () => Send(spoken); // after the announcement being said
                return;
            }
            phraseClips.Clear();
            clipSeconds.Clear();
            var clips = new List<(int SampleRate, float[] Data)> { chime };
            foreach (var (text, clip) in spoken)
                if (clip is { } c)
                {
                    phraseClips[text] = clips.Count;
                    clips.Add((c.Rate, c.Data));
                }
            clipSeconds.AddRange(clips.Select(c => c.Data.Length / (double)c.SampleRate));
            metronome?.SetVoiceClips(clips);
        }

        if (voice is null)
        {
            Send([]);
            return;
        }
        var task = Task.WhenAll(phrases.Select(async p => (p, await voice.SpeakAsync(p, language).ConfigureAwait(false))));
        if (task.IsCompletedSuccessfully)
            Send(task.Result.Select(x => (x.p, x.Item2)).ToList());
        else
            task.ContinueWith(t =>
            {
                var spoken = t.IsCompletedSuccessfully ? t.Result.Select(x => (x.p, x.Item2)).ToList() : [];
                Avalonia.Threading.Dispatcher.UIThread.Post(() => Send(spoken));
            }, TaskScheduler.Default);
    }

    private void UpdateLapText()
    {
        if (LapTracker.Span is null || sessionStart is null)
        {
            LapText = "";
            return;
        }
        var current = LapTracker.Current;
        var last = LapTracker.LastComplete;
        if (current is null && last is null)
        {
            LapText = "";
            return;
        }
        string now = current is null ? ""
            : current.Judged == 0 ? Lang.F(Ui.Laps_Tour, current.Number)
            : Lang.F(Ui.Laps_TourScore, current.Number, current.Score);
        string before = last is null ? "" : Lang.F(Ui.Laps_TourPrecedent, last.Number, last.Score);
        LapText = now.Length == 0 ? Lang.F(Ui.Laps_TourScore, last!.Number, last.Score) : $"{now}{before}";
    }

    // --- The report: the laps of the session ---------------------------------------------------

    /// <summary>A lap in the report: a bar of its score, its tempo under it.</summary>
    public sealed record LapLine(string Number, string Score, string Tempo, double Height, bool IsComplete, string Tip);

    /// <summary>Height of the bars of the laps' curve, in pixels.</summary>
    public const double LapChartHeight = 56;

    public IReadOnlyList<LapLine> ReportLaps => Report?.Session.Laps
        .Select(l => new LapLine(l.Number.ToString(French), string.Create(French, $"{l.Score:0}"), Bpm(l.TempoPercent).ToString(French),
                                 l.Complete ? Math.Max(2, LapChartHeight * Math.Clamp(l.Score / 100, 0, 1)) : 2, l.Complete,
                                 Lang.F(l.Complete ? Ui.Laps_InfobulleTour : Ui.Laps_InfobulleTourIncomplet, l.Number, l.Score, Bpm(l.TempoPercent))))
        .ToList() ?? [];

    public bool HasReportLaps => ReportLaps.Count > 0;

    /// <summary>« 8 tours complets, de 50 % à 85 % (meilleur : 90 %) ».</summary>
    public string ReportLapsText
    {
        get
        {
            var complete = Report?.Session.Laps.Where(l => l.Complete).ToList() ?? [];
            if (complete.Count == 0)
                return Report?.Session.Laps.Count > 0 ? Ui.Laps_AucunTourComplet : "";
            return Lang.F(complete.Count > 1 ? Ui.Laps_ToursComplets : Ui.Laps_TourComplet, complete.Count,
                          complete[0].Score, complete[^1].Score, complete.Max(l => l.Score));
        }
    }

    // --- Lot 26's leftover: verdicts of the listening counted after it --------------------------

    // After a listening stops, the engine may still send verdicts it gave before it obeyed (it judged
    // the notes while it played them). They are dropped until the engine reports the seek back to
    // where the listening started: every event after that echo comes from after the stop.
    private double? drainUntilSeekTo;

    private double drainSince;

    /// <summary>How long the leftovers are waited for at most (the echo comes within a block or two).</summary>
    public const double DrainSeconds = 1.0;

    private void DrainListeningVerdicts(double seekTo)
    {
        drainUntilSeekTo = seekTo;
        drainSince = Host.Elapsed.TotalSeconds;
    }

    /// <summary>GT_TRANSPORT_SEEK, in the Midi field of a Transport event.</summary>
    private const int TransportSeek = 3;

    /// <summary>True when the event is a leftover of the listening (dropped).</summary>
    private bool IsListeningLeftover(in GtEvent e)
    {
        if (drainUntilSeekTo is not { } target)
            return false;
        if (Host.Elapsed.TotalSeconds - drainSince > DrainSeconds)
        {
            drainUntilSeekTo = null; // the echo never came (the device stopped): judge again
            return false;
        }
        if (e.Type == GtEventType.Transport && e.Midi == TransportSeek && Math.Abs(e.PositionSeconds - target) < 1e-6)
        {
            drainUntilSeekTo = null;
            return false;
        }
        return e.Type is GtEventType.Evaluation or GtEventType.NoteOn or GtEventType.Onset;
    }
}
