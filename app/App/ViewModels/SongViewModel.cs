using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.App.Services;
using GuitarTeacher.Core.Audio;
using GuitarTeacher.Core.Editing;
using GuitarTeacher.Core.Evaluation;
using GuitarTeacher.Core.History;
using GuitarTeacher.Core.Music;
using GuitarTeacher.Core.Settings;
using GuitarTeacher.Core.Songs;
using GuitarTeacher.Interop;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.App.ViewModels;

/// <summary>
/// Lots 3 to 6: open a song, show its tablature, play it (cursor, fretboard, tempo, A-B loop,
/// metronome) and show how it was played (evaluation by the engine, colours, score, wait mode).
/// The song clock comes from the engine (audio clock); <see cref="UpdateFrame"/> runs at the screen rate.
/// </summary>
public partial class SongViewModel : ViewModelBase
{
    private static CultureInfo French => CultureInfo.CurrentCulture;
    private static readonly Stopwatch Host = Stopwatch.StartNew();

    private readonly ITransport? transport;
    private readonly IMetronome? metronome;
    private readonly IEvaluator? evaluator;

    /// <summary>Effect panel (lot 8): the sound kept for each song. Set by the app.</summary>
    public EffectViewModel? Effect
    {
        get => effect;
        set
        {
            if (effect is not null)
                effect.PropertyChanged -= OnEffectChanged;
            effect = value;
            if (effect is not null)
                effect.PropertyChanged += OnEffectChanged;
        }
    }

    private EffectViewModel? effect;

    /// <summary>The audio screen: recording a take while playing, and listening to it again. Null without the engine.</summary>
    public AudioSetupViewModel? Audio { get; set; }

    /// <summary>Plays the last take back in the headphones; the song pauses so the take is not judged.</summary>
    [RelayCommand]
    private void ReplayTake()
    {
        if (Audio is null || Audio.IsRecording)
            return; // the take would replace the guitar in the recording
        if (IsPlaying && !Audio.IsSimulating)
            transport?.Pause();
        Audio.ReplayLastRecordingCommand.Execute(null);
    }

    /// <summary>History of sessions (lot 9). Set by the app; no history when null.</summary>
    public IHistory? History { get; set; }

    /// <summary>Raised when a session was saved (the history tab refreshes).</summary>
    public event Action? SessionSaved;

    private DateTime? sessionStart;

    /// <summary>Playing time of the session in progress, saved as its duration. Replaced by tests (fake clock).</summary>
    public PlayTimeMeter PlayTime { get; set; } = new(() => Host.Elapsed.TotalSeconds);

    private readonly Func<bool> isAudioOpen;
    private readonly SongClock clock = new();
    private double renderedWidth;

    public SongViewModel(ITransport? transport = null, Func<bool>? isAudioOpen = null, IMetronome? metronome = null,
                         IEvaluator? evaluator = null)
    {
        this.transport = transport;
        this.metronome = metronome;
        this.evaluator = evaluator;
        this.isAudioOpen = isAudioOpen ?? (() => false);
        ApplyTolerances();
        ThemeService.Changed += OnThemeChanged;
        HookLaps();
    }

    /// <summary>Feedback of the latest evaluation, shown on the fretboard for a moment.</summary>
    public sealed record Feedback(FaultKind Kind, IReadOnlyList<ExpectedNote> Notes, ExpectedNote? Played, double OffsetMs, double ShownAt)
    {
        /// <summary>Incomplete chord: the strings not heard (drawn red; the others green).</summary>
        public IReadOnlyList<ExpectedNote> Missing { get; init; } = [];
    }

    /// <summary>How long a result stays on the fretboard, in seconds.</summary>
    public const double FeedbackSeconds = 1.0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSong), nameof(ShowRenderingHint), nameof(FretboardVisible), nameof(IsEditable), nameof(PlayFretboardVisible), nameof(HasStrumming), nameof(WorkRhythmTip))]
    [NotifyCanExecuteChangedFor(nameof(EditTabCommand))]
    private Song? song;

    /// <summary>An alphaTex song (a recording's draft, an imported sheet) can be corrected in the editor.</summary>
    public bool IsEditable => Song is { } s && string.Equals(Path.GetExtension(s.SourcePath), ".tex", StringComparison.OrdinalIgnoreCase);

    /// <summary>Raised with the song's .tex file to correct it in the editor.</summary>
    public event Action<string>? EditRequested;

    [RelayCommand(CanExecute = nameof(IsEditable))]
    private void EditTab()
    {
        if (IsPlaying)
            transport?.Pause();
        if (Song is { } s)
            EditRequested?.Invoke(s.SourcePath);
    }

    /// <summary>The guitar track's tuning, from string 1 (high) to the lowest; null without a 6-string track.</summary>
    public IReadOnlyList<int>? SongTuning { get; private set; }

    /// <summary>
    /// When a song opens, its open strings are played one by one from the lowest to check the
    /// guitar's tuning; a string out of tune opens the tuner on the song's tuning.
    /// </summary>
    private TuningCheck? tuningCheck;

    [ObservableProperty] private bool isCheckingTuning;
    [ObservableProperty] private bool tuningCheckFailed;
    [ObservableProperty] private string tuningCheckText = "";

    /// <summary>The strings to play, from the lowest: done (in tune), the one to play, the one out of tune.</summary>
    public ObservableCollection<CheckString> CheckStrings { get; } = [];

    /// <summary>Raised with the song's tuning (from string 1) once the guitar is checked in tune with it.</summary>
    public event Action<IReadOnlyList<int>>? TuningVerified;

    private string SongTuningName => SongTuning is { } t ? (Tunings.NameOf(t) is { } known ? Tunings.Display(known) : null) ?? string.Join(' ', t.Select(NoteNames.Name)) : "";

    /// <summary>The tuning of the open song was checked or skipped: not asked again until another song opens.</summary>
    private bool tuningSettled;

    /// <summary>
    /// The audio interface opened after the song (at start-up, the last song opens first): the check
    /// the song could not start then starts now, unless it was already done or skipped.
    /// </summary>
    public void OnAudioOpened()
    {
        if (Song is not null && !tuningSettled && tuningCheck is null)
            StartTuningCheck();
    }

    private void StartTuningCheck()
    {
        IsCheckingTuning = false;
        tuningCheck = null;
        CheckStrings.Clear();
        if (SongTuning is not { } tuning || !isAudioOpen())
            return;
        tuningCheck = new TuningCheck(tuning.Reverse().ToList());
        foreach (int midi in tuningCheck.LowToHigh)
            CheckStrings.Add(new CheckString(NoteNames.Name(midi)));
        ShowTuningCheck();
        IsCheckingTuning = true;
    }

    private void ShowTuningCheck()
    {
        if (tuningCheck is not { } check)
            return;
        for (int i = 0; i < CheckStrings.Count; i++)
        {
            CheckStrings[i].IsDone = i < check.Current;
            CheckStrings[i].IsCurrent = i == check.Current && check.Faulty is null;
            CheckStrings[i].IsFaulty = i == check.Faulty;
        }
        int count = check.LowToHigh.Count;
        TuningCheckFailed = check.Faulty is not null;
        if (check.Faulty is { } faulty)
        {
            int cents = (int)Math.Round(Math.Abs(check.FaultyCents));
            TuningCheckText = Lang.F(check.FaultyCents > 0 ? Ui.SongVm_CordeTropHaute : Ui.SongVm_CordeTropBasse,
                                     count - faulty, NoteNames.Name(check.LowToHigh[faulty]), cents);
        }
        else if (!check.Done)
            TuningCheckText = Lang.F(Ui.SongVm_AvantJouerAccordage, SongTuningName, count - check.Current,
                                     NoteNames.Name(check.LowToHigh[check.Current]));
    }

    private void OnTuningPitch(in GtEvent e)
    {
        if (tuningCheck is not { } check || !check.OnPitch(e.Midi, e.Cents))
            return;
        ShowTuningCheck();
        if (check.Done)
        {
            IsCheckingTuning = false;
            tuningSettled = true;
            if (SongTuning is { } tuning)
                TuningVerified?.Invoke(tuning);
        }
        else if (check.Faulty is not null && SongTuning is { } tuning)
            TuneRequested?.Invoke(tuning);
    }

    [RelayCommand]
    private void SkipTuningCheck()
    {
        IsCheckingTuning = false;
        tuningSettled = true;
    }

    [RelayCommand]
    private void RecheckTuning()
    {
        tuningCheck?.Restart();
        ShowTuningCheck();
    }

    /// <summary>Raised with the song's tuning (from string 1) to tune the guitar to it.</summary>
    public event Action<IReadOnlyList<int>>? TuneRequested;

    [RelayCommand]
    private void TuneForSong()
    {
        if (IsPlaying)
            transport?.Pause();
        if (SongTuning is { } tuning)
            TuneRequested?.Invoke(tuning);
    }

    /// <summary>Raised to choose a song in the library (the « Ouvrir un morceau » button).</summary>
    public event Action? LibraryRequested;

    [RelayCommand]
    private void OpenLibrary()
    {
        if (IsPlaying)
            transport?.Pause();
        LibraryRequested?.Invoke();
    }

    [ObservableProperty] private string title = Ui.SongVm_AucunMorceau;
    [ObservableProperty] private string details = Ui.SongVm_OuvrirFichierGuitarProGp;
    [ObservableProperty] private string? error;
    [ObservableProperty] private bool isRendering;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowRenderingHint))]
    private RenderedScore? rendered;

    /// <summary>A song is open but its tablature is not drawn yet.</summary>
    public bool ShowRenderingHint => Song is not null && Rendered is null;

    // --- Playback state -------------------------------------------------------------------------
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlayLabel), nameof(PlayWord))]
    private bool isPlaying;

    public string PlayLabel => IsPlaying ? Ui.SongVm_PauseIcone : Ui.SongVm_LectureIcone;

    /// <summary><see cref="PlayLabel"/> without its symbol (the button draws an icon: the font has no symbols).</summary>
    public string PlayWord => IsPlaying ? Ui.SongVm_Pause : Ui.SongVm_Lecture;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SettingsSummary))]
    private int tempoPercent = 100;
    [ObservableProperty][NotifyPropertyChangedFor(nameof(PlayButtonText))] private bool loopEnabled;
    [ObservableProperty][NotifyPropertyChangedFor(nameof(PlayButtonText))] private int loopFromBar = 1;
    [ObservableProperty][NotifyPropertyChangedFor(nameof(PlayButtonText))] private int loopToBar = 1;
    [ObservableProperty] private int barCount = 1;
    [ObservableProperty] private string positionText = "";
    [ObservableProperty] private int currentEventIndex = -1;
    [ObservableProperty] private IReadOnlyList<ExpectedNote>? currentNotes;
    [ObservableProperty] private IReadOnlyList<ExpectedNote>? nextNotes;
    [ObservableProperty] private double nextProgress;
    [ObservableProperty] private int fretCount = 15;
    [ObservableProperty] private string fpsText = "";
    [ObservableProperty] private bool metronomeOn = true;

    /// <summary>« Jouer accompagné »: the engine plays the song (plucked strings) while the player plays it, at the chosen tempo.</summary>
    [ObservableProperty] private bool guideOn;

    /// <summary>
    /// Volume of the song played by the engine, 0 to 100 % of the player's guitar level (lot 26: in
    /// decibels, see <see cref="AccompanimentVolume"/>; 0 % is off).
    /// </summary>
    [ObservableProperty] private int guideVolume = AccompanimentVolume.Default;
    [ObservableProperty] private bool countIn = true;

    // --- Evaluation (lot 6) ---------------------------------------------------------------------
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SettingsSummary), nameof(IsBeginner), nameof(IsNormal), nameof(IsDemanding), nameof(ToleranceHint))]
    private ToleranceProfile tolerance = ToleranceProfile.Normal;
    [ObservableProperty] private bool waitMode;
    [ObservableProperty] private bool isWaiting;
    [ObservableProperty] private string scoreText = "";

    /// <summary>The score of <see cref="ScoreText"/> alone ("67 %"), shown large.</summary>
    [ObservableProperty] private string scorePercentText = "";

    /// <summary>The counts of <see cref="ScoreText"/> without the score.</summary>
    [ObservableProperty] private string scoreCountsText = "";

    /// <summary>The first part of <see cref="PositionText"/> (time, or the note awaited), shown large.</summary>
    [ObservableProperty] private string positionMain = "";

    /// <summary>The second part of <see cref="PositionText"/> (the bar, or the waiting state).</summary>
    [ObservableProperty] private string positionDetail = "";

    // --- Layout of the song screen (design of 29/11) ----------------------------------------------
    /// <summary>The list of expected events: folded by default, opened on demand.</summary>
    [ObservableProperty] private bool showEvents;

    /// <summary>Tempo and accuracy: folded by default, their summary stays visible.</summary>
    [ObservableProperty] private bool showSettings;

    /// <summary>Play mode: only the tablature and, if wanted, the fretboard.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotFullScreen), nameof(FretboardVisible), nameof(PlayFretboardVisible))]
    private bool isFullScreen;

    public bool IsNotFullScreen => !IsFullScreen;

    /// <summary>Fretboard shown in full screen (it is always shown otherwise).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FretboardVisible), nameof(PlayFretboardVisible))]
    private bool showFretboard = true;

    public bool FretboardVisible => HasSong && (!IsFullScreen || ShowFretboard);

    /// <summary>Songs written with a capo are played without it: every note expected (and heard from
    /// « Entendre la partition ») is lower by the capo's frets, the strings and frets stay the same.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SettingsSummary), nameof(CapoText))]
    private bool withoutCapo;

    /// <summary>The open song as loaded, capo included (<see cref="Song"/> may be its version without capo).</summary>
    private Song? fileSong;

    /// <summary>The open song is written with a capo: « Sans capo » is offered.</summary>
    public bool HasCapo => fileSong is { Capo: > 0 };

    /// <summary>Next to « Sans capo »: where the capo goes, or what playing without it changes.</summary>
    public string CapoText => fileSong is not { Capo: > 0 } s ? ""
        : WithoutCapo ? Lang.F(Ui.SongVm_MorceauSonnePlusBas, Semitones(s.Capo))
        : Lang.F(Ui.SongVm_CapoCase2, s.Capo);

    private static string Semitones(int n) => n == 1 ? Ui.SongVm_DemiTon : Lang.F(Ui.SongVm_NDemiTons, n);

    /// <summary>What the folded settings are set to.</summary>
    public string SettingsSummary => Lang.F(Ui.SongVm_TempoResume, TempoPercent, ToleranceProfiles.Label(Tolerance))
                                     + (HasCapo && WithoutCapo ? Ui.SongVm_SansCapo : "");

    [RelayCommand]
    private void ToggleEvents() => ShowEvents = !ShowEvents;

    [RelayCommand]
    private void ToggleSettings() => ShowSettings = !ShowSettings;

    [RelayCommand]
    private void ToggleFullScreen() => IsFullScreen = Song is not null && !IsFullScreen;

    [RelayCommand]
    private void ToggleFretboard() => ShowFretboard = !ShowFretboard;
    [ObservableProperty] private Feedback? lastFeedback;
    [ObservableProperty] private string soundText = "";

    /// <summary>End-of-session report on screen, if any.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReportVisible))]
    private SessionReport? report;

    public bool IsReportVisible => Report is not null;

    public sealed record WorstBarLine(int Bar, string Label);

    public string ReportTitle => Report is { } r
        ? Lang.F(Ui.SongVm_ReportTitre, r.SongTitle, r.Session.TempoPercent, r.Session.DurationSeconds / 60)
          + (r.Session.LoopFromBar is { } from ? Lang.F(Ui.SongVm_BoucleMesures, from, r.Session.LoopToBar) : "")
        : "";

    public string ReportScore => Report is { } r ? string.Create(French, $"{r.Session.Score:0} %") : "";

    public string ReportCounts => Report is { } r
        ? Lang.F(Ui.SongVm_JustesFaussesDecaleesOublieesTrop, r.Session.Correct, r.Session.Wrong, r.Session.Timing, r.Session.Missed, r.Session.Extra)
          + (r.Session.Incomplete > 0 ? Lang.F(Ui.SongVm_AccordsIncomplets, r.Session.Incomplete) : "")
        : "";

    public string ReportComparison => Report switch
    {
        null => "",
        { PreviousBest: null } => Ui.SongVm_PremiereSeanceEnregistreeMorceau,
        { PreviousBest: { } best } r => Lang.F(r.PreviousSessions > 1 ? Ui.SongVm_MeilleurScoreAvantSeances : Ui.SongVm_MeilleurScoreAvantSeance,
            best, Difference(r.Session.Score - best), r.PreviousSessions),
    };

    private static string Difference(double points) => Math.Round(points) switch
    {
        0 => Ui.SongVm_ScoreEgale,
        > 0 => Lang.F(Ui.SongVm_PlusPoints, points),
        _ => Lang.F(Ui.SongVm_Points, points),
    };

    public IReadOnlyList<WorstBarLine> ReportWorstBars =>
        Report?.WorstBars.Select(b => new WorstBarLine(b.Bar, HistoryViewModel.Describe(b))).ToList() ?? [];

    partial void OnReportChanged(SessionReport? value)
    {
        OnPropertyChanged(nameof(ReportTitle));
        OnPropertyChanged(nameof(ReportScore));
        OnPropertyChanged(nameof(ReportCounts));
        OnPropertyChanged(nameof(ReportComparison));
        OnPropertyChanged(nameof(ReportWorstBars));
        OnPropertyChanged(nameof(ReportLaps));
        OnPropertyChanged(nameof(HasReportLaps));
        OnPropertyChanged(nameof(ReportLapsText));
    }

    public IReadOnlyList<ToleranceProfile> ToleranceProfilesList { get; } = Enum.GetValues<ToleranceProfile>();

    /// <summary>Results of the current playing session.</summary>
    public SessionResults Results { get; } = new();

    /// <summary>Raised when a result arrives (the view redraws its marks on the tablature).</summary>
    public event Action? ResultsChanged;

    public bool HasSong => Song is not null;

    /// <summary>Song position drawn in the last frame.</summary>
    public double Position { get; private set; }

    /// <summary>Expected events, one line each, for checking what the engine will compare against.</summary>
    public ObservableCollection<string> EventLines { get; } = [];

    /// <summary>The song library (local database). Set by the app; without it, files are opened where they are.</summary>
    public ISongLibrary? Library { get; set; }

    /// <summary>Raised when a song joined the library (the library screen refreshes).</summary>
    public event Action? LibraryChanged;

    /// <summary>
    /// Opens a song chosen by the user: it is first stored in the library, then played from there,
    /// so it stays available (with its history) even if the original file moves.
    /// </summary>
    public bool OpenAndKeep(string path)
    {
        if (Library is null)
            return Open(path);
        Song checkedSong;
        try
        {
            checkedSong = SongLoader.Load(path);
        }
        catch (Exception ex) when (ex is SongLoadException or IOException or UnauthorizedAccessException)
        {
            Error = ex.Message;
            return false;
        }
        string kept;
        try
        {
            kept = Library.Add(path, checkedSong.Title, checkedSong.Artist);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
        {
            // The song still plays from its file; only the library copy failed.
            bool opened = Open(path);
            Error = Lang.F(Ui.SongVm_MorceauOuvertMaisPasAjoute, ex.Message);
            return opened;
        }
        LibraryChanged?.Invoke();
        return Open(kept);
    }

    /// <summary>Loads a song; returns false and shows the error when the file cannot be read.</summary>
    public bool Open(string path)
    {
        Song loaded;
        try
        {
            loaded = SongLoader.Load(path);
        }
        catch (Exception ex) when (ex is SongLoadException or IOException or UnauthorizedAccessException)
        {
            Error = ex.Message;
            return false;
        }

        if (IsListening)
            StopListening();
        EndSession();
        pausedByPlayer = false;
        keepSessionOnStart = false;
        IsAskingRestart = false;
        fileSong = loaded;
        if (WithoutCapo)
            loaded = loaded.WithoutCapo();
        OnPropertyChanged(nameof(HasCapo));
        OnPropertyChanged(nameof(CapoText));
        OnPropertyChanged(nameof(SettingsSummary));
        transport?.Pause();
        transport?.SetLoop(0, 0);
        transport?.Seek(0);
        evaluator?.LoadExpected(ExpectedOf(loaded));
        ClearResults();
        // The points of a loop are notes of the previous song.
        PointLoop = null;
        pendingLoopIndex = null;
        LoopHint = "";
        LoopEnabled = false;
        Rendered = null;
        renderedWidth = 0;
        Error = null;
        var staff = loaded.Score.Tracks[loaded.TrackIndex].Staves[0];
        SongTuning = staff.Tuning.Count == 6 ? staff.Tuning.Select(m => (int)m).ToList() : null;
        Song = loaded;
        tuningSettled = false;
        StartTuningCheck();
        Title = string.IsNullOrEmpty(loaded.Artist) ? loaded.Title : $"{loaded.Title} — {loaded.Artist}";
        SetSongHeader(loaded);
        Details = Lang.F(Ui.SongVm_TempoEvenements, Path.GetFileName(path), loaded.InitialTempo, loaded.Events.Count, loaded.DurationSeconds);
        BarCount = Math.Max(1, loaded.Bars.Count == 0 ? 1 : loaded.Bars.Max(b => b.BarIndex) + 1);
        LoopFromBar = 1;
        LoopToBar = BarCount;
        int maxFret = loaded.Events.SelectMany(e => e.Notes).Select(n => n.Fret).DefaultIfEmpty(0).Max();
        FretCount = Math.Clamp(maxFret + 2, 12, 24);

        EventLines.Clear();
        foreach (var e in loaded.Events)
            EventLines.Add(Describe(e));
        UpdateFrame(0);
        _ = ApplySongSoundAsync(path);
        return true;
    }

    /// <summary>Renders the tablature for the available width (no-op when already rendered at that width).</summary>
    public async Task RenderAsync(double width, double renderScaling)
    {
        if (Song is not { } song || width < 200 || Math.Abs(width - renderedWidth) < 40)
            return;
        if (IsRendering)
        {
            // Another song or width while rendering: done once the current render ends.
            pendingRender = (width, renderScaling);
            return;
        }
        IsRendering = true;
        try
        {
            renderedWidth = width;
            var rendered = await Task.Run(() => TabRenderer.Render(song.Score, song.TrackIndex, width, renderScaling, ThemeService.Current));
            if (ReferenceEquals(song, Song))
                Rendered = rendered; // a render of the previous song never replaces the new one
        }
        catch (InvalidOperationException ex)
        {
            Error = ex.Message;
        }
        finally
        {
            IsRendering = false;
        }
        if (pendingRender is { } next)
        {
            pendingRender = null;
            await RenderAsync(next.Width, next.Scaling);
        }
    }

    private (double Width, double Scaling)? pendingRender;

    // --- Sound of the song (lot 8) ----------------------------------------------------------------

    /// <summary>A sound of the list: a ready-made one, or the one kept with the song (Sound null).</summary>
    public sealed record SoundChoice(string Label, GuitarSound? Sound)
    {
        public override string ToString() => Label;
    }

    private static readonly SoundChoice SavedSound = new(Ui.SongVm_SonMemorise, null);

    /// <summary>Lot 14: the ready-made sounds, plus "Son mémorisé" when the song has its own.</summary>
    public ObservableCollection<SoundChoice> SoundChoices { get; } =
        new(GuitarSounds.All.Select(s => new SoundChoice(GuitarSounds.Label(s), s)));

    [ObservableProperty] private SoundChoice? selectedSound;
    private bool settingSound;

    partial void OnSelectedSoundChanged(SoundChoice? value)
    {
        if (!settingSound && value is not null)
            _ = ApplySoundAsync(value, keep: true);
    }

    /// <summary>Shows <paramref name="choice"/> in the list without applying it.</summary>
    private void ShowSound(SoundChoice choice)
    {
        settingSound = true;
        try
        {
            SelectedSound = choice;
        }
        finally
        {
            settingSound = false;
        }
    }

    /// <summary>
    /// The entry of the list for a sound kept with the song: the ready-made sound it came from (by its
    /// preset name), else "Son mémorisé", added to the list.
    /// </summary>
    private SoundChoice ChoiceForKeptSound(byte[] state)
    {
        var ready = ReadyChoiceFor(state);
        if (ready is null && !SoundChoices.Contains(SavedSound))
            SoundChoices.Add(SavedSound);
        else if (ready is not null)
            SoundChoices.Remove(SavedSound);
        return ready ?? SavedSound;
    }

    /// <summary>The ready-made sound a kept state came from (by its preset name), or null.</summary>
    private SoundChoice? ReadyChoiceFor(byte[] state)
    {
        string? name = GuitarRigState.PresetName(state);
        return SoundChoices.FirstOrDefault(c => c.Sound is { } s && GuitarSounds.PresetName(s) == name);
    }

    /// <summary>
    /// The sound of a song just opened: the one kept with it, else the ready-made sound its score asks
    /// for (distortion guitar → « Saturé »...). Applied when Guitar Rig is loaded, only shown otherwise.
    /// </summary>
    private async Task ApplySongSoundAsync(string path)
    {
        if (Effect is null || Song is null)
            return;
        var kept = Effect.KeptSound(path);
        SoundChoice choice;
        if (kept is not null)
        {
            choice = ChoiceForKeptSound(kept);
        }
        else
        {
            SoundChoices.Remove(SavedSound);
            var suggested = GuitarSounds.ForTrack((int)Song.Track.PlaybackInfo.Program, Song.Track.Name);
            choice = SoundChoices.First(c => c.Sound == suggested);
        }
        ShowSound(choice);
        if (!Effect.IsLoaded)
        {
            // Guitar Rig still loading (at start-up): the sound goes in once it is there.
            soundPending = (choice, kept is not null);
            SoundText = "";
            return;
        }
        soundPending = null;
        await ApplySoundAsync(choice, fromSong: kept is not null);
    }

    private (SoundChoice Choice, bool FromSong)? soundPending;

    private void OnEffectChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EffectViewModel.IsLoaded) && Effect is { IsLoaded: true } && soundPending is { } pending)
        {
            soundPending = null;
            _ = ApplySoundAsync(pending.Choice, pending.FromSong);
        }
    }

    /// <summary>
    /// Puts a sound in Guitar Rig, loading Guitar Rig first if needed: the one kept with the song
    /// (<paramref name="fromSong"/>, or "Son mémorisé"), else a ready-made one, then kept with the song
    /// when the player chose it (<paramref name="keep"/>).
    /// </summary>
    private async Task ApplySoundAsync(SoundChoice choice, bool fromSong = false, bool keep = false)
    {
        if (Effect is null)
            return;
        soundPending = null; // applied here, not again when Guitar Rig is loaded below
        if (!Effect.IsLoaded)
        {
            SoundText = Ui.SongVm_ChargementGuitarRig;
            await Effect.LoadCommand.ExecuteAsync(null);
            if (!Effect.IsLoaded)
            {
                SoundText = Lang.F(Ui.SongVm_ReglageDansEcranAudio, Effect.Status);
                return;
            }
        }
        try
        {
            if (fromSong || choice.Sound is null)
            {
                if (Song is not null)
                    SoundText = await Effect.ApplyPresetAsync(Song.SourcePath) ? Ui.SongVm_SonMemoriseMorceau : "";
            }
            else
            {
                await Effect.ApplySoundAsync(choice.Sound.Value);
                SoundText = Lang.F(Ui.SongVm_Text, GuitarSounds.PresetName(choice.Sound.Value));
                // Kept with the song, unless the song keeps a sound tuned by hand ("Son mémorisé"):
                // only "Mémoriser" replaces that one.
                bool tunedKept = Song is not null && Effect.KeptSound(Song.SourcePath) is { } kept && ReadyChoiceFor(kept) is null;
                if (keep && !tunedKept && Song is not null && await Effect.SavePresetAsync(Song.SourcePath, Song.Title))
                    SoundText += Ui.SongVm_GardeMorceau;
                else if (keep && tunedKept)
                    SoundText += Ui.SongVm_SonMemoriseGarde;
            }
        }
        catch (Exception ex) when (ex is EngineException or IOException or FormatException)
        {
            SoundText = Lang.F(Ui.SongVm_SonNonApplique, ex.Message);
        }
    }

    /// <summary>
    /// Guitar Rig from the song: loads it if needed (then applies the sound kept for this song) and
    /// shows its window. "Mémoriser ce son" then keeps the tweak with the song.
    /// </summary>
    [RelayCommand]
    private async Task OpenEffect()
    {
        if (Effect is null)
            return;
        bool wasLoaded = Effect.IsLoaded;
        if (!wasLoaded)
        {
            soundPending = null; // the song's sound is applied below, once loaded
            SoundText = Ui.SongVm_ChargementEffet;
            await Effect.LoadCommand.ExecuteAsync(null);
            if (!Effect.IsLoaded)
            {
                SoundText = Lang.F(Ui.SongVm_ReglageDansEcranAudio, Effect.Status);
                return;
            }
            SoundText = "";
            if (Song is not null)
                await ApplySongSoundAsync(Song.SourcePath);
        }
        await Effect.ShowEditorCommand.ExecuteAsync(null);
        if (Effect.HasError)
            SoundText = Effect.Status;
        else if (string.IsNullOrEmpty(SoundText) || wasLoaded)
            SoundText = HasSong ? Ui.SongVm_MemoriserGardeMorceau : Lang.F(Ui.SongVm_PluginOuvert, Effect.PluginName);
    }

    [RelayCommand]
    private async Task SaveSongSound()
    {
        if (Song is null || Effect is null)
            return;
        try
        {
            if (await Effect.SavePresetAsync(Song.SourcePath, Song.Title))
            {
                if (Effect.KeptSound(Song.SourcePath) is { } kept)
                    ShowSound(ChoiceForKeptSound(kept));
                SoundText = Ui.SongVm_SonMemoriseMorceauIlReviendra;
            }
            else
            {
                SoundText = Ui.SongVm_OuvrirAbordGuitarRigBouton;
            }
        }
        catch (EngineException ex)
        {
            SoundText = Lang.F(Ui.SongVm_SonNonMemorise, ex.Message);
        }
    }

    // --- Transport ------------------------------------------------------------------------------

    [RelayCommand]
    private void PlayPause()
    {
        if (Song is null || transport is null || startPending || IsAskingRestart)
            return;
        if (IsListening)
        {
            // Lot 26: « Jouer » ends the listening; the session starts where the listening started.
            StopListening();
        }
        else if (IsPlaying)
        {
            transport.Pause();
            pausedByPlayer = true;
            return;
        }
        double start = Position;
        if (start >= Song.DurationSeconds - 0.05 || start < 0)
        {
            start = ActiveLoop is { } span ? span.Start : 0;
            pausedByPlayer = false; // paused in the count-in or at the end: a fresh start, count-in included
        }
        StartRun(start);
    }

    /// <summary>Starts the song from <paramref name="start"/>: a new session, or the one going on.</summary>
    private void StartRun(double start)
    {
        if (Song is null || transport is null)
            return;
        if (!isAudioOpen())
        {
            Error = Ui.SongVm_OuvrirAbordPeripheriqueAudioOnglet;
            return;
        }
        Error = null;
        IsCheckingTuning = false; // playing means the guitar is ready

        // Lot 26: paused by the player and not moved since: it goes on where the engine stopped, without a
        // count-in (a count-in bar would play the notes before the pause again, and judge them twice).
        bool resume = sessionStart is not null && pausedByPlayer;
        pausedByPlayer = false;

        // A run from the start (or the loop start) begins a new session, unless « Revenir au début »
        // was told to keep the session's statistics.
        if (!resume && !keepSessionOnStart
            && (start <= (Song.Events.Count > 0 ? Song.Events[0].TimeSeconds : 0) + 1e-6
                || (ActiveLoop is { } loop && Math.Abs(start - loop.Start) < 1e-6)))
        {
            EndSession();
            ClearResults();
        }
        keepSessionOnStart = false;
        bool preRoll = false;
        if (sessionStart is null)
        {
            sessionStart = DateTime.Now;
            PlayTime.Reset();
            // Lot 17: before the transport commands below, so the recording holds them all.
            Contributor?.SessionStarted(ContributorSnapshotOf(Song));
            preRoll = Contributor?.IsActive == true;
        }
        Report = null;
        if (preRoll)
        {
            // The recording starts a moment before the song: replayed, the detector settles on what
            // already rings (a string still sounding) without judging it, as it did live.
            startPending = true;
            Avalonia.Threading.DispatcherTimer.RunOnce(() =>
            {
                startPending = false;
                StartTransport(start, CountIn);
            }, TimeSpan.FromSeconds(ContributorRecorder.PreRollSeconds));
            return;
        }
        StartTransport(start, CountIn && !resume);
    }

    private bool startPending;

    /// <summary>
    /// Lot 26: the player paused (Space or the button) and has not moved the song since: it goes on where
    /// the engine stopped, without a count-in. Any seek (a click on the tablature, the loop, a rewind) clears it.
    /// </summary>
    private bool pausedByPlayer;

    /// <summary>Lot 26: « Revenir au début » keeping the statistics: the next run goes on with the same session.</summary>
    private bool keepSessionOnStart;

    private void StartTransport(double start, bool countIn)
    {
        if (Song is null || transport is null)
            return;

        // The calibration may have replaced the beat grid: always send the song's own.
        metronome?.SetBeats(Song.Beats.Select(b => new BeatTime(b.Time, b.Accent)).ToList());
        metronome?.SetEnabled(MetronomeOn);
        ApplyGuide(); // the calibration may have silenced it
        // Count-in: start one bar earlier; the clicks of that bar announce the tempo.
        transport.Seek(countIn ? start - Song.BarDurationAt(start) : start);
        transport.Play();
    }

    partial void OnMetronomeOnChanged(bool value)
    {
        if (!IsListening) // listening follows « avec métronome »; StopListening applies this one again
            metronome?.SetEnabled(value);
        SavePractice();
    }

    partial void OnGuideOnChanged(bool value)
    {
        ApplyGuide();
        SavePractice();
    }

    partial void OnGuideVolumeChanged(int value)
    {
        ApplyGuide();
        SavePractice();
    }

    partial void OnCountInChanged(bool value) => SavePractice();
    partial void OnShowFretboardChanged(bool value) => SavePractice();

    // --- Playing settings kept between songs and sessions ---------------------------------------------

    private SettingsStore? practiceStore;
    private bool loadingPractice;

    /// <summary>Where the playing settings are kept; setting it brings back the last ones. Null: not kept (tests).</summary>
    public SettingsStore? PracticeStore
    {
        get => practiceStore;
        set
        {
            practiceStore = value;
            LoadPractice();
        }
    }

    private void LoadPractice()
    {
        if (practiceStore is null)
            return;
        var p = practiceStore.Load().Practice;
        loadingPractice = true;
        try
        {
            TempoPercent = Math.Clamp(p.TempoPercent, 40, 150);
            Tolerance = Enum.TryParse<ToleranceProfile>(p.Tolerance, out var tolerance) ? tolerance : ToleranceProfile.Normal;
            MetronomeOn = p.Metronome;
            CountIn = p.CountIn;
            WaitMode = p.WaitMode;
            GuideOn = p.Guide;
            GuideVolume = Math.Clamp(p.AccompanimentVolume, 0, 100);
            ListenWithMetronome = p.ListenWithMetronome;
            ShowFretboard = p.FullScreenFretboard;
            WithoutCapo = p.WithoutCapo;
            var r = p.TempoRamp;
            rampMinStep = Math.Clamp(r.MinStep, 1, 20); // first: the properties below save the settings
            rampFailedLaps = Math.Clamp(r.FailedLaps, 1, 20);
            rampFailedBelow = Math.Clamp(r.FailedBelow, 0, 100);
            AutoTempoVoice = r.Voice;
            AutoTempoLaps = Math.Clamp(r.PerfectLaps, 1, 10);
            AutoTempoMaxStep = Math.Clamp(r.MaxStep, 2, 20);
            AutoTempoMax = Math.Clamp(r.MaxTempoPercent, 40, 150);
            AutoTempo = r.Enabled;
            Ramp.Settings = RampSettings();
        }
        finally
        {
            loadingPractice = false;
        }
    }

    private void SavePractice()
    {
        if (practiceStore is null || loadingPractice)
            return;
        var current = practiceStore.Load();
        practiceStore.Save(current with
        {
            Practice = new PracticeSettings
            {
                TempoPercent = TempoPercent,
                Tolerance = Tolerance.ToString(),
                Metronome = MetronomeOn,
                CountIn = CountIn,
                WaitMode = WaitMode,
                Guide = GuideOn,
                AccompanimentVolume = GuideVolume,
                ListenWithMetronome = ListenWithMetronome,
                FullScreenFretboard = ShowFretboard,
                WithoutCapo = WithoutCapo,
                TempoRamp = RampSettings(),
            },
        });
    }

    /// <summary>Lot 26: the volume in decibels of the guitar's level; 0 % switches the guide off (a real silence).</summary>
    private void ApplyGuide()
    {
        if (IsListening)
            metronome?.SetGuide(true, AccompanimentVolume.Gain(ListeningVolume));
        else
            metronome?.SetGuide(GuideOn && GuideVolume > 0, AccompanimentVolume.Gain(GuideVolume));
    }

    /// <summary>
    /// « Revenir au début » (lot 26): to the loop start, or the song's start. While a session has
    /// statistics, asks first whether to start again from zero or keep them (see <see cref="IsAskingRestart"/>).
    /// </summary>
    [RelayCommand]
    private void Rewind() => RequestRestart();

    /// <summary>
    /// Ends the current session: saves it (if a note was judged) and shows its report.
    /// Called at the end of the song, on rewind, when another song opens, by the "Bilan" button and at exit.
    /// </summary>
    [RelayCommand]
    public void EndSession()
    {
        var started = sessionStart;
        sessionStart = null;
        keepSessionOnStart = false; // « Garder les statistiques » belongs to the session that ends here
        LapTracker.Finish(); // lot 27: the lap being played ends with the session (incomplete)
        UpdateLapText();
        if (Song is not { } song || started is null || Results.Judged + Results.Extras.Count == 0)
        {
            Contributor?.SessionEnded(null);
            return;
        }
        if (IsPlaying)
            transport?.Pause();

        (int, int)? loop = LoopEnabled ? (LoopFromBar, LoopToBar) : null;
        var record = SessionReports.Record(Results, song, started.Value, PlayTime.Elapsed,
                                           TempoPercent, Tolerance.ToString(), WaitMode, loop)
            with { Laps = LapTracker.Laps.ToList() };
        double? previousBest = null;
        int previousSessions = 0;
        if (History is { } history)
        {
            long songId = history.EnsureSong(song.SourcePath, song.Title, Path.GetExtension(song.SourcePath).TrimStart('.'));
            var before = history.Sessions(songId);
            previousSessions = before.Count;
            previousBest = before.Count > 0 ? before.Max(s => s.Score) : null;
            history.SaveSession(songId, record);
            SessionSaved?.Invoke();
        }
        Report = new SessionReport(song.Title, record, SessionReports.WorstBars(record, 3), previousBest, previousSessions);
        Contributor?.SessionEnded(record);
    }

    /// <summary>
    /// Lot 23: a song was deleted from the library with its history. When it is the one open here, the
    /// session under way is dropped (never saved into a history that is gone); the song stays open, its
    /// file still on the disk, and a new session starts a new history.
    /// </summary>
    public void ForgetHistoryOf(params string?[] paths)
    {
        if (Song is not { } song || !paths.Any(p => p is not null && string.Equals(Path.GetFullPath(p), Path.GetFullPath(song.SourcePath), StringComparison.OrdinalIgnoreCase)))
            return;
        if (IsPlaying)
            transport?.Pause();
        sessionStart = null;
        Report = null;
        ClearResults();
        Contributor?.SessionEnded(null);
    }

    /// <summary>Lot 17: records each session for the developer when the contributor mode is on.</summary>
    public ContributorRecorder? Contributor { get; set; }

    private ContributorSnapshot ContributorSnapshotOf(Song song)
    {
        var (timing, pitch) = ToleranceProfiles.Values(Tolerance);
        return new ContributorSnapshot(song, ExpectedOf(song), TempoPercent, Tolerance.ToString(), timing, pitch, WaitMode,
                                       CountIn, MetronomeOn, GuideOn, WithoutCapo,
                                       LoopEnabled ? LoopFromBar : null, LoopEnabled ? LoopToBar : null);
    }

    private void TellContributorOptions()
    {
        var (timing, pitch) = ToleranceProfiles.Values(Tolerance);
        Contributor?.OptionsChanged(WaitMode, timing, pitch);
    }

    [RelayCommand]
    private void CloseReport() => Report = null;

    /// <summary>Loops on one bar of the report to work on it.</summary>
    [RelayCommand]
    private void PracticeBar(int bar)
    {
        Report = null;
        LoopFromBar = bar;
        LoopToBar = bar;
        LoopEnabled = true;
    }

    partial void OnToleranceChanged(ToleranceProfile value)
    {
        ApplyTolerances();
        TellContributorOptions();
        SavePractice();
    }

    partial void OnWaitModeChanged(bool value)
    {
        if (!IsListening) // listening never waits; StopListening applies it again
            evaluator?.SetWaitMode(value);
        LapTracker.SetWaitMode(value);
        TellContributorOptions();
        SavePractice();
    }

    partial void OnWithoutCapoChanged(bool value)
    {
        SavePractice();
        if (fileSong is not { Capo: > 0 } file)
            return;
        // Same song, other pitches: the session so far was judged on the other ones.
        if (IsPlaying)
            transport?.Pause();
        EndSession();
        var played = value ? file.WithoutCapo() : file;
        Song = played;
        if (!EngineLent)
        {
            // Given back, the engine reloads the song's notes anyway (LendEngine).
            evaluator?.LoadExpected(ExpectedOf(played));
            transport?.Seek(Math.Max(0, Position));
            ApplyLoop();
        }
        pausedByPlayer = false;
        ClearResults();
        EventLines.Clear();
        foreach (var e in played.Events)
            EventLines.Add(Describe(e));
        UpdateFrame(Math.Max(0, Position));
    }

    private void ApplyTolerances()
    {
        var (timing, pitch) = ToleranceProfiles.Values(Tolerance);
        evaluator?.SetTolerances(timing, pitch);
    }

    private void ClearResults()
    {
        Results.Clear();
        LapTracker.Reset();
        LapText = "";
        LastFeedback = null;
        UpdateScoreText();
        ResultsChanged?.Invoke();
    }

    private void OnEvaluation(in GtEvent e)
    {
        var kind = e.Result switch
        {
            GtResult.Correct => FaultKind.Correct,
            GtResult.WrongNote => FaultKind.WrongNote,
            GtResult.Timing => e.OffsetMs < 0 ? FaultKind.Early : FaultKind.Late,
            GtResult.Missed => FaultKind.Missed,
            GtResult.Extra => FaultKind.Extra,
            GtResult.IncompleteChord => FaultKind.IncompleteChord,
            _ => (FaultKind?)null,
        };
        if (kind is null || Song is not { } song)
            return;
        var result = new NoteResult(e.ExpectedId, kind.Value, e.OffsetMs, e.Midi, e.PositionSeconds);
        Results.Record(result, WaitMode);
        LapTracker.OnVerdict(result, WaitMode); // lot 27: the lap of the loop it belongs to
        UpdateLapText();

        int expectedId = e.ExpectedId;
        var expected = expectedId >= 0 ? song.Events.FirstOrDefault(x => x.Id == expectedId) : null;
        ExpectedNote? played = null;
        IReadOnlyList<ExpectedNote> missing = [];
        if (expected is { Notes.Count: > 1 })
        {
            // A chord: the engine's Midi field is the mask of the expected notes not heard.
            int mask = e.Midi;
            missing = expected.Notes.Where((_, i) => (mask & (1 << i)) != 0).ToList();
        }
        else if (expected is { Notes.Count: 1 } && e.Midi >= 0)
        {
            // Where the played note would be on the expected string (for the outline of a wrong note).
            var reference = expected.Notes[0];
            int fret = reference.Fret + (e.Midi - reference.Midi);
            if (fret is >= 0 and <= 24)
                played = new ExpectedNote(reference.String, fret, e.Midi);
        }
        LastFeedback = new Feedback(kind.Value, expected?.Notes ?? [], played, e.OffsetMs, Host.Elapsed.TotalSeconds) { Missing = missing };
        AddRecentVerdict(kind.Value, expected, e.Midi, missing, e.OffsetMs);
        UpdateScoreText();
        ResultsChanged?.Invoke();
    }

    private void UpdateScoreText()
    {
        RefreshStage();
        if (Results.Judged == 0 && Results.Extras.Count == 0)
        {
            ScoreText = "";
            ScorePercentText = "";
            ScoreCountsText = "";
            return;
        }
        int timing = Results.Count(FaultKind.Early) + Results.Count(FaultKind.Late);
        ScorePercentText = string.Create(French, $"{Results.ScorePercent:0} %");
        ScoreCountsText = Lang.F(Ui.SongVm_ScoreCounts, Results.Count(FaultKind.Correct), Results.WrongAttempts, timing,
                                 Results.Count(FaultKind.Missed), Results.Extras.Count)
            + (Results.Count(FaultKind.IncompleteChord) > 0 ? Lang.F(Ui.SongVm_AccordsIncomplets, Results.Count(FaultKind.IncompleteChord)) : "");
        ScoreText = $"{ScorePercentText} · {ScoreCountsText}";
    }

    /// <summary>Moves the song to an event (click on the tablature).</summary>
    public void SeekToEvent(int index)
    {
        if (Song is { } song && index >= 0 && index < song.Events.Count)
        {
            pausedByPlayer = false; // moved: the next run starts here, count-in included
            transport?.Seek(song.Events[index].TimeSeconds);
        }
    }

    partial void OnTempoPercentChanged(int value)
    {
        transport?.SetTempo(Math.Clamp(value, 40, 150) / 100.0);
        OnTempoChangedForLaps(value);
        SavePractice();
    }

    partial void OnLoopEnabledChanged(bool value) => ApplyLoop();
    partial void OnLoopFromBarChanged(int value) => OnBarsChanged();
    partial void OnLoopToBarChanged(int value) => OnBarsChanged();

    // Choosing bars by hand replaces a loop between two points.
    private void OnBarsChanged()
    {
        if (!settingBarsFromPoints)
            ClearPointLoop();
        ApplyLoop();
    }

    // --- Loop between two points chosen on the tablature (Shift + click) -----------------------
    private bool settingBarsFromPoints;
    private int? pendingLoopIndex;

    /// <summary>Loop between two notes chosen on the tablature; it replaces the bars while set.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPointLoop), nameof(HasBarLoop), nameof(LoopPointsText), nameof(LoopPointsShort))]
    private (int FirstEvent, int LastEvent)? pointLoop;

    public bool HasPointLoop => PointLoop is not null;
    public bool HasBarLoop => PointLoop is null;

    /// <summary>Where the loop between two points goes, in bars and beats: "mesure 3, temps 4 → mesure 4, temps 2".</summary>
    public string LoopPointsText => PointLoop is { } p && Song is { } song
        ? $"{BarAndBeat(song, song.Events[p.FirstEvent].TimeSeconds)} → {BarAndBeat(song, song.Events[p.LastEvent].TimeSeconds)}"
        : "";

    /// <summary>Short form of <see cref="LoopPointsText"/>, bar.beat: "3.4 → 4.2".</summary>
    public string LoopPointsShort => PointLoop is { } p && Song is { } song
        ? $"{BarDotBeat(song, song.Events[p.FirstEvent].TimeSeconds)} → {BarDotBeat(song, song.Events[p.LastEvent].TimeSeconds)}"
        : "";

    /// <summary>What to do next while choosing the two points (empty otherwise).</summary>
    [ObservableProperty] private string loopHint = "";

    /// <summary>The first point chosen, waiting for the second; with <see cref="PointLoop"/>, drawn on the tablature.</summary>
    public int? PendingLoopIndex => pendingLoopIndex;

    /// <summary>Raised when the points of the loop change (the view redraws its marks).</summary>
    public event Action? LoopPointsChanged;

    /// <summary>The span the transport loops on: the points if set, else the bars; null without a loop.</summary>
    public (double Start, double End)? ActiveLoop => !LoopEnabled || Song is not { } song
        ? null
        : PointLoop is { } p ? (song.Events[p.FirstEvent].TimeSeconds, EndOfEvent(song, p.LastEvent)) : song.LoopSpan(LoopFromBar, LoopToBar);

    /// <summary>
    /// One end of a loop between two points: the first call marks the start, the second the end (in
    /// either order). The loop runs from the first note to the end of the last one, and is switched on.
    /// </summary>
    public void PickLoopPoint(int eventIndex)
    {
        if (Song is not { } song || eventIndex < 0 || eventIndex >= song.Events.Count)
            return;
        if (pendingLoopIndex is not { } first)
        {
            pendingLoopIndex = eventIndex;
            LoopHint = Lang.F(Ui.SongVm_DebutBoucleMajClicSa, BarAndBeat(song, song.Events[eventIndex].TimeSeconds));
            LoopPointsChanged?.Invoke();
            return;
        }
        pendingLoopIndex = null;
        LoopHint = "";
        int from = Math.Min(first, eventIndex), to = Math.Max(first, eventIndex);
        settingBarsFromPoints = true;
        try
        {
            LoopFromBar = song.Events[from].BarIndex + 1;
            LoopToBar = song.Events[to].BarIndex + 1;
        }
        finally
        {
            settingBarsFromPoints = false;
        }
        PointLoop = (from, to);
        LoopPointsChanged?.Invoke();
        if (LoopEnabled)
            ApplyLoop();
        else
            LoopEnabled = true;
    }

    /// <summary>
    /// Lot 12: the passage to work on, asked by command (Claude, through the MCP server). Whole bars
    /// use the bar loop; with beats ("bar 2 to beat 1 of bar 3", to work a transition) the loop runs
    /// between two notes, as with Shift + click. Bars and beats from 1, beats in the time signature's
    /// unit (2.5 = "and" of 2); the note on the last beat is included. Returns what is looped.
    /// </summary>
    public string SetPracticeLoop(int fromBar, double? fromBeat, int toBar, double? toBeat, int? tempoPercent)
    {
        if (Song is not { } song)
            throw new TabEditException(Ui.SongVm_AucunMorceauOuvertDansEcran);
        RequireTransport();
        if (fromBar < 1 || toBar > BarCount || toBar < fromBar)
            throw new TabEditException(Lang.F(Ui.SongVm_MesuresMesures1PremiereAvant, fromBar, toBar, song.Title, BarCount, BarCount));
        if (tempoPercent is < 40 or > 150)
            throw new TabEditException(Lang.F(Ui.SongVm_TempoEntre, tempoPercent));

        // Everything is checked before anything changes: a refused loop leaves the screen as it was.
        if (fromBeat is null && toBeat is null)
        {
            if (tempoPercent is { } wholeBarsTempo)
                TempoPercent = wholeBarsTempo;
            ClearPointLoop();
            LoopToBar = Math.Max(toBar, LoopFromBar);
            LoopFromBar = fromBar;
            LoopToBar = toBar;
            LoopEnabled = true;
            ApplyLoop();
            return Lang.F(Ui.SongVm_BoucleMesuresTempo, fromBar, toBar, song.Title, TempoPercent);
        }

        int first = song.Bars.ToList().FindIndex(b => b.BarIndex == fromBar - 1);
        int last = first < 0 ? -1 : song.Bars.ToList().FindIndex(first, b => b.BarIndex == toBar - 1);
        if (first < 0 || last < 0)
            throw new TabEditException(Lang.F(Ui.SongVm_MesuresNeSeSuiventPas, fromBar, toBar, song.Title));
        double start = TimeOfBeat(song, song.Bars[first], fromBar, fromBeat ?? 1);
        double end = toBeat is { } beat ? TimeOfBeat(song, song.Bars[last], toBar, beat) + 1e-3 : song.Bars[last].EndSeconds - 1e-3;
        int firstEvent = -1, lastEvent = -1;
        for (int i = 0; i < song.Events.Count; i++)
        {
            double time = song.Events[i].TimeSeconds;
            if (time >= start - 1e-3 && time <= end)
            {
                if (firstEvent < 0)
                    firstEvent = i;
                lastEvent = i;
            }
        }
        if (firstEvent < 0)
            throw new TabEditException(Ui.SongVm_AucuneNoteJouerDansPassage);

        if (tempoPercent is { } percent)
            TempoPercent = percent;
        pendingLoopIndex = null;
        PickLoopPoint(firstEvent);
        PickLoopPoint(lastEvent);
        return Lang.F(Ui.SongVm_BoucleDansTempo, LoopPointsText, song.Title, TempoPercent);
    }

    /// <summary>Stops looping (the loop settings stay, off).</summary>
    public string ClearPracticeLoop()
    {
        RequireTransport();
        ClearPointLoop();
        LoopEnabled = false;
        return Song is { } song ? Lang.F(Ui.SongVm_PlusBoucleSeJoueEntier, song.Title) : Ui.SongVm_PlusBoucle;
    }

    // While a take is recorded, the transport belongs to the recorder: the loop must not move it.
    private void RequireTransport()
    {
        if (EngineLent)
            throw new TabEditException(Ui.SongVm_EnregistrementEstCoursEcranEnregistrer);
    }

    // Time of beat `position` (from 1, may be fractional) in one play of a bar, on the metronome grid.
    private static double TimeOfBeat(Song song, BarTime bar, int number, double position)
    {
        var grid = song.Beats.Where(b => b.Time >= bar.StartSeconds - 1e-6 && b.Time < bar.EndSeconds - 1e-6).Select(b => b.Time).ToList();
        int beat = (int)Math.Floor(position);
        if (beat < 1 || beat > grid.Count)
            throw new TabEditException(Lang.F(Ui.SongVm_TempsMesureTemps, position.ToString(System.Globalization.CultureInfo.InvariantCulture), number, grid.Count));
        double next = beat < grid.Count ? grid[beat] : bar.EndSeconds;
        return grid[beat - 1] + (position - beat) * (next - grid[beat - 1]);
    }

    /// <summary>Drops the loop between two points: the bars apply again.</summary>
    [RelayCommand]
    private void ClearPointLoop()
    {
        if (PointLoop is null && pendingLoopIndex is null)
            return;
        PointLoop = null;
        pendingLoopIndex = null;
        LoopHint = "";
        LoopPointsChanged?.Invoke();
        ApplyLoop();
    }

    private static double EndOfEvent(Song song, int index)
    {
        double time = song.Events[index].TimeSeconds;
        for (int i = index + 1; i < song.Events.Count; i++)
            if (song.Events[i].TimeSeconds > time + 1e-6)
                return song.Events[i].TimeSeconds;
        return song.DurationSeconds;
    }

    // "mesure 3, temps 4": the beat counted from the metronome grid of the song.
    private static string BarAndBeat(Song song, double time)
    {
        var (bar, beat) = Locate(song, time);
        return bar < 0 ? string.Create(French, $"{time:0.0} s")
             : beat > 0 ? Lang.F(Ui.SongVm_MesureTemps, bar + 1, beat) : Lang.F(Ui.SongVm_MesureMin, bar + 1);
    }

    private static string BarDotBeat(Song song, double time)
    {
        var (bar, beat) = Locate(song, time);
        return bar < 0 ? string.Create(French, $"{time:0.0} s") : beat > 0 ? $"{bar + 1}.{beat}" : $"{bar + 1}";
    }

    private static (int Bar, int Beat) Locate(Song song, double time)
    {
        int bar = song.Bars.FirstOrDefault(b => time >= b.StartSeconds - 1e-6 && time < b.EndSeconds)?.BarIndex ?? -1;
        int beat = 0;
        foreach (var b in song.Beats)
        {
            if (b.Time > time + 1e-6)
                break;
            beat = b.Accent ? 1 : beat + 1;
        }
        return (bar, beat);
    }

    private void ApplyLoop()
    {
        UpdateLapSpan(); // lot 27
        if (transport is null || IsListening) // listening plays to the end; StopListening applies the loop again
            return;
        if (ActiveLoop is { } span)
        {
            transport.SetLoop(span.Start, span.End);
            if (Position < span.Start || Position >= span.End)
            {
                pausedByPlayer = false;
                transport.Seek(span.Start);
            }
        }
        else
        {
            transport.SetLoop(0, 0);
        }
    }

    private static List<ExpectedForEngine> ExpectedOf(Song song) => song.Events.Select(e => new ExpectedForEngine(
        e.Id, e.TimeSeconds, e.DurationSeconds, e.Notes.Select(n => n.Midi).ToList(), (int)e.Techniques)).ToList();

    /// <summary>True while another screen (the recorder) uses the transport: the song ignores its events and never stops it.</summary>
    public bool EngineLent { get; private set; }

    /// <summary>
    /// Lends the transport to another screen (the session in progress ends), or takes it back:
    /// the song's notes, tempo, loop and settings are sent to the engine again.
    /// </summary>
    public void LendEngine(bool lent)
    {
        if (lent)
        {
            if (IsListening)
                StopListening();
            if (IsPlaying)
                transport?.Pause();
            EndSession();
            EngineLent = true;
            IsPlaying = false;
            UpdateKeepAwake();
            return;
        }
        EngineLent = false;
        drainUntilSeekTo = null; // lot 27: the echo was missed while lent
        if (Song is { } song)
            evaluator?.LoadExpected(ExpectedOf(song));
        transport?.Pause();
        transport?.SetTempo(Math.Clamp(TempoPercent, 40, 150) / 100.0);
        evaluator?.SetWaitMode(WaitMode);
        ApplyTolerances();
        transport?.Seek(Math.Max(0, Position));
        ApplyLoop();
        ApplyGuide();
        metronome?.SetEnabled(MetronomeOn);
    }

    /// <summary>Called by the event pump for every engine event.</summary>
    public void OnEngineEvent(in GtEvent e)
    {
        if (EngineLent)
            return;
        if (IsListening)
        {
            // Lot 26: listening is not playing: nothing is judged, recorded or counted.
            if (e.Type == GtEventType.Position)
            {
                clock.Update(e.PositionSeconds, e.TempoRatio, e.IsPlaying, Host.Elapsed.TotalSeconds);
                IsPlaying = e.IsPlaying;
                IsWaiting = false;
            }
            return;
        }
        if (IsListeningLeftover(e))
            return; // lot 27: a verdict of the listening, sent before the engine obeyed its stop
        Contributor?.OnEngineEvent(e);
        if (e.Type == GtEventType.Transport && e.Midi == TransportSeek)
            LapTracker.OnSeek(e.PositionSeconds); // a seek elsewhere (count-in, rewind, click) cuts the lap; a resume after Space does not
        if (e.Type == GtEventType.Pitch)
        {
            if (IsCheckingTuning && !IsPlaying)
                OnTuningPitch(e);
            return;
        }
        if (e.Type == GtEventType.Evaluation)
        {
            if (e.Result != GtResult.Missed)
                PlayTime.Heard();
            OnEvaluation(e);
            return;
        }
        if (e.Type is GtEventType.NoteOn or GtEventType.Onset)
            PlayTime.Heard();
        if (e.Type != GtEventType.Position)
            return;
        PlayTime.Update(e.IsPlaying, e.IsWaiting);
        if (!IsListening) // lot 27: a listening plays no lap
            LapTracker.OnPosition(e.PositionSeconds, e.IsPlaying, Host.Elapsed.TotalSeconds);
        clock.Update(e.PositionSeconds, e.TempoRatio, e.IsPlaying, Host.Elapsed.TotalSeconds);
        IsPlaying = e.IsPlaying;
        IsWaiting = e.IsWaiting;
    }

    /// <summary>Current song position from the smoothed engine clock.</summary>
    public double ClockPosition => clock.Position(Host.Elapsed.TotalSeconds);

    /// <summary>Updates what the frame shows for this song position (called at the screen rate).</summary>
    public void UpdateFrame(double position)
    {
        if (EngineLent)
            return;
        Position = position;
        if (Song is not { } song)
            return;

        if (IsListening && position > song.DurationSeconds + 0.3)
        {
            StopListening(); // the end of the song: the cursor goes back where the listening started
            return;
        }
        if (IsPlaying && !IsListening && position > song.DurationSeconds + 0.3 && !LoopEnabled)
        {
            transport?.Pause();
            EndSession(); // the end of the song closes the session and shows its report
        }
        if (LastFeedback is { } feedback && Host.Elapsed.TotalSeconds - feedback.ShownAt > FeedbackSeconds)
            LastFeedback = null;
        UpdateRampMessage();

        int index = song.EventIndexAt(position);
        if (index != CurrentEventIndex)
        {
            CurrentEventIndex = index;
            CurrentNotes = index >= 0 ? song.Events[index].Notes : null;
            NextNotes = index + 1 < song.Events.Count ? song.Events[index + 1].Notes : null;
            UpdateNowNext(song, index);
        }

        double from = index >= 0 ? song.Events[index].TimeSeconds : 0;
        double to = index + 1 < song.Events.Count ? song.Events[index + 1].TimeSeconds : song.DurationSeconds;
        NextProgress = to > from ? Math.Clamp((position - from) / (to - from), 0, 1) : 0;

        int bar = song.Bars.FirstOrDefault(b => position >= b.StartSeconds && position < b.EndSeconds)?.BarIndex ?? -1;
        string barText = bar >= 0 ? Lang.F(Ui.SongVm_MesureSur, bar + 1, BarCount) : "";
        if (IsWaiting && index + 1 < song.Events.Count)
        {
            string awaited = string.Join(" + ", song.Events[Math.Max(0, song.EventIndexAt(position + 1e-6))].Notes.Select(n => NoteNames.Name(n.Midi)));
            PositionText = Lang.F(Ui.SongVm_AttenteJouer, awaited);
            PositionMain = Lang.F(Ui.SongVm_JouerNotes, awaited);
            PositionDetail = bar >= 0 ? Lang.F(Ui.SongVm_Attente, barText) : Ui.SongVm_Attente2;
        }
        else if (position < 0 && IsPlaying)
        {
            PositionText = Ui.SongVm_Decompte;
            PositionMain = Ui.SongVm_Decompte;
            PositionDetail = "";
        }
        else
        {
            PositionMain = string.Create(French, $"{Math.Max(0, position):0.0} s / {song.DurationSeconds:0.0} s");
            PositionText = PositionMain + (bar >= 0 ? Lang.F(Ui.SongVm_PointMesure, bar + 1) : "");
            PositionDetail = barText;
        }
    }

    public static string Describe(ExpectedEvent e)
    {
        var notes = string.Join(" + ", e.Notes.Select(n => Lang.F(Ui.SongVm_NoteCordeCase, NoteNames.Name(n.Midi), n.String, n.Fret)));
        var techniques = e.Techniques == Technique.None ? "" : $" · {TechniqueNames(e.Techniques)}";
        return Lang.F(Ui.SongVm_EvenementLigne, e.Id + 1, e.TimeSeconds, e.BarIndex + 1, notes, techniques);
    }

    private static string TechniqueNames(Technique t)
    {
        var names = new List<string>();
        if (t.HasFlag(Technique.HammerPull)) names.Add("hammer/pull");
        if (t.HasFlag(Technique.Slide)) names.Add(Ui.SongVm_Glisse2);
        if (t.HasFlag(Technique.Bend)) names.Add(Ui.SongVm_Tire2);
        if (t.HasFlag(Technique.PalmMute)) names.Add(Ui.SongVm_Etouffe);
        if (t.HasFlag(Technique.MutedStrum)) names.Add(Ui.Strum_CoupEtouffe);
        if (t.HasFlag(Technique.StrumDown)) names.Add("↓");
        if (t.HasFlag(Technique.StrumUp)) names.Add("↑");
        return string.Join(", ", names);
    }
}

/// <summary>A string of the tuning check: in tune already, the one to play, or the one out of tune.</summary>
public sealed partial class CheckString(string name) : ObservableObject
{
    public string Name { get; } = name;
    [ObservableProperty] private bool isDone;
    [ObservableProperty] private bool isCurrent;
    [ObservableProperty] private bool isFaulty;
}
