using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.Core.Import;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.App.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    public MainWindowViewModel(string engineVersion, AudioSetupViewModel? audio, TunerViewModel? tuner, SongViewModel? song = null,
                               HistoryViewModel? history = null, ImportViewModel? import = null, LibraryViewModel? library = null,
                               RecordViewModel? record = null, AiSettingsViewModel? aiSettings = null, RhythmViewModel? rhythm = null)
    {
        EngineVersion = engineVersion;
        Audio = audio;
        Tuner = tuner;
        Song = song ?? new SongViewModel();
        History = history;
        Import = import ?? new ImportViewModel();
        Library = library ?? new LibraryViewModel();
        // A corrected transcription joins the library and opens in the song screen, ready to play.
        Import.PlayRequested += path =>
        {
            if (Song.OpenAndKeep(path))
                SelectedTabIndex = TabNames.ToList().IndexOf("song");
        };
        Library.PlayRequested += path =>
        {
            if (Song.Open(path))
                SelectedTabIndex = TabNames.ToList().IndexOf("song");
        };
        AiSettings = aiSettings ?? new AiSettingsViewModel(null, new MemoryCredentialStore());
        Import.AiSettingsRequested += () =>
        {
            AiSettings.Reload();
            SelectedTabIndex = TabNames.ToList().IndexOf("ai");
        };
        AiSettings.BackRequested += () => SelectedTabIndex = TabNames.ToList().IndexOf("import");
        Library.ContinueRequested += (path, from, to) => PlayFrom(path, from, to);
        // Lot 23: a song deleted with its history: the song screen drops its session, the history screen forgets it.
        Library.SongDeleted += (path, origin) =>
        {
            Song.ForgetHistoryOf(path, origin);
            History?.Refresh();
        };
        if (History is { } h)
            h.PlayRequested += (path, from, to) => PlayFrom(path, from, to, play: false);
        Record = record ?? new RecordViewModel();
        // Recording borrows the transport from the song, then gives it back.
        Record.EngineLent += lent => Song.LendEngine(lent);
        // Lot 28: the rhythm screen borrows the engine too while it listens or plays.
        Rhythm = rhythm ?? new RhythmViewModel();
        Rhythm.EngineLent += lent => Song.LendEngine(lent);
        Rhythm.BackRequested += () => SelectedTabIndex = TabNames.ToList().IndexOf("song");
        Song.RhythmRequested += OpenRhythm;
        Record.DraftReady += path => _ = EditAsync(path, Ui.MainWindowVm_BrouillonEnregistrementCorrigerNotesDans);
        Song.EditRequested += path => _ = EditAsync(path, null);
        Song.LibraryRequested += () => SelectedTabIndex = TabNames.ToList().IndexOf("library");
        Song.LibraryChanged += Library.Refresh;
        Song.CalibrationRequested += () => SelectedTabIndex = TabNames.ToList().IndexOf("audio");
        Rhythm.CalibrationRequested += () => SelectedTabIndex = TabNames.ToList().IndexOf("audio");
        Song.PropertyChanged += OnSongChanged;
        if (Tuner is { } t)
        {
            // A string out of tune when checking the song's tuning: the tuner, on that tuning.
            Song.TuneRequested += tuning =>
            {
                t.SelectedTuning = t.Choice(tuning);
                SelectedTabIndex = TabNames.ToList().IndexOf("tuner");
            };
            // All strings in tune: the guitar is in the song's tuning.
            Song.TuningVerified += tuning => t.SelectedTuning = t.Choice(tuning);
        }
    }

    /// <summary>
    /// Lot 19: opens a song on the song screen, on a loop of bars if given (clamped to the song), and
    /// with <paramref name="play"/> plays it full screen (« Continuer » of the library).
    /// </summary>
    public void PlayFrom(string path, int? fromBar, int? toBar, bool play = true)
    {
        if (!Song.Open(path))
        {
            SelectedTabIndex = TabNames.ToList().IndexOf("song"); // the song screen says why
            return;
        }
        SelectedTabIndex = TabNames.ToList().IndexOf("song"); // first: leaving a tab leaves full screen
        if (fromBar is { } from && Song.BarCount > 0)
        {
            int start = Math.Clamp(from, 1, Song.BarCount);
            int end = Math.Clamp(toBar ?? from, start, Song.BarCount);
            Song.LoopFromBar = start;
            Song.LoopToBar = end;
            Song.LoopEnabled = true;
        }
        if (play)
            Song.StartPlayingCommand.Execute(null);
    }

    /// <summary>Recording a tablature by playing (lot 11).</summary>
    public RecordViewModel Record { get; }

    /// <summary>Lot 28: the strum pattern of the passage, its rhythm worked strings muted (opened from the song screen).</summary>
    public RhythmViewModel Rhythm { get; }

    /// <summary>Lot 28: the rhythm screen on the song's passage (its loop, or the first strummed bars).</summary>
    public void OpenRhythm()
    {
        if (Song.Song is not { } song)
            return;
        (int? from, int? to) = Song.LoopEnabled ? (Song.LoopFromBar - 1, Song.LoopToBar - 1) : ((int?)null, (int?)null);
        Rhythm.Load(song, from, to, Song.Tolerance);
        SelectedTabIndex = TabNames.ToList().IndexOf("rhythm");
    }

    private async Task EditAsync(string texPath, string? status)
    {
        await Import.OpenDraftAsync(texPath, status);
        SelectedTabIndex = TabNames.ToList().IndexOf("import");
    }

    /// <summary>
    /// Lot 12: brings the editor up when Claude edits the tablature, so the change is seen as it
    /// happens; not while a take is recorded or a song plays (that screen keeps the hand).
    /// </summary>
    public void ShowEditor()
    {
        if (Record.IsRecording || Song.IsPlaying)
            return;
        SelectedTabIndex = TabNames.ToList().IndexOf("import");
    }

    /// <summary>Lot 12: brings the song screen up when Claude sets the passage to work on (not during a take).</summary>
    public void ShowSong()
    {
        if (Record.IsRecording)
            return;
        SelectedTabIndex = TabNames.ToList().IndexOf("song");
    }

    /// <summary>Import of the teacher's PDF (lot 10).</summary>
    public ImportViewModel Import { get; }

    /// <summary>The « Modèle d'IA » screen, opened from the editor (not on the rail).</summary>
    public AiSettingsViewModel AiSettings { get; }

    /// <summary>The song library, kept in the local database.</summary>
    public LibraryViewModel Library { get; }

    /// <summary>Sessions and progress (lot 9). Null in the XAML previewer.</summary>
    public HistoryViewModel? History { get; }

    partial void OnSelectedTabIndexChanged(int value)
    {
        if (value == TabNames.ToList().IndexOf("history"))
            History?.Refresh();
        if (value == TabNames.ToList().IndexOf("library"))
            Library.Refresh();
        // A take belongs to its screen: leaving it ends the take (the song screen must not move the transport meanwhile).
        if (Record.IsRecording && value != TabNames.ToList().IndexOf("record"))
            _ = Record.RecordCommand.ExecuteAsync(null);
        // Lot 28: the rhythm screen stops listening or playing when left (the song gets its engine back).
        if (value != TabNames.ToList().IndexOf("rhythm"))
            Rhythm.Stop();
        // Full screen belongs to the song: leaving it leaves full screen.
        if (value != 0)
            Song.IsFullScreen = false;
        // Lot 26: a song runs on its screen only; elsewhere it pauses and sleep is allowed again.
        Song.OnSongScreenShown(value == 0);
    }

    /// <summary>Parameterless constructor for the XAML previewer.</summary>
    public MainWindowViewModel() : this(Ui.MainWindowVm_MoteurApercu, null, null) { }

    public string EngineVersion { get; }

    /// <summary>Lot 18: the base colour of the theme (the logo of the rail opens its picker).</summary>
    public AppearanceViewModel Appearance { get; set; } = new(null);

    /// <summary>Lot 20: version, update button and privacy notice.</summary>
    [ObservableProperty] private UpdatesViewModel updates = new(new NoUpdates(), null);

    /// <summary>Null when the engine could not be loaded.</summary>
    public AudioSetupViewModel? Audio { get; }

    public TunerViewModel? Tuner { get; }

    /// <summary>Songs open without the engine; playing them needs an open audio device.</summary>
    public SongViewModel Song { get; }

    public bool EngineAvailable => Audio is not null;

    /// <summary>Screen order, used by the --tab command-line option.</summary>
    public static IReadOnlyList<string> TabNames { get; } = ["song", "tuner", "audio", "history", "import", "library", "record", "ai", "rhythm"];

    /// <summary>Screen names, in the order of <see cref="TabNames"/>, as the header menu shows them.</summary>
    public static IReadOnlyList<string> ScreenNames =>
        [Ui.Main_Morceau, Ui.Main_Accordeur, Ui.Main_Audio, Ui.Main_Historique, Ui.Main_Editeur, Ui.Main_Bibliotheque, Ui.Main_Enregistrer, Ui.Main_ModeleIa, Ui.Main_Rythme];

    /// <summary>Lot 22: the help page of the current screen (the play screen in full screen too), in the language of the app.</summary>
    public string HelpUrl => HelpLinks.Url(SelectedTabIndex >= 0 && SelectedTabIndex < TabNames.Count ? TabNames[SelectedTabIndex] : "library", Lang.Current);

    /// <summary>Opens <see cref="HelpUrl"/> in the browser (the rail's « Aide », or F1).</summary>
    [RelayCommand]
    private void OpenHelp()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(HelpUrl) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // No browser: nothing else to do.
        }
    }

    private static readonly string[] ViewIds = ["SongView", "TunerView", "AudioSetupView", "HistoryView", "ImportView", "LibraryView", "RecordView", "AiSettingsView", "RhythmView"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentScreenName), nameof(CurrentViewId), nameof(IsSongScreen), nameof(IsTunerScreen),
                              nameof(IsAudioScreen), nameof(IsHistoryScreen), nameof(IsImportScreen), nameof(IsLibraryScreen), nameof(IsRecordScreen))]
    private int selectedTabIndex;

    public string CurrentScreenName => SelectedTabIndex >= 0 && SelectedTabIndex < ScreenNames.Count ? ScreenNames[SelectedTabIndex] : "";

    /// <summary>The view's class name, shown in a corner to find a screen from a screenshot.</summary>
    public string CurrentViewId => SelectedTabIndex >= 0 && SelectedTabIndex < ViewIds.Length ? ViewIds[SelectedTabIndex] : "";

    public bool IsSongScreen => SelectedTabIndex == 0;
    public bool IsTunerScreen => SelectedTabIndex == 1;
    public bool IsAudioScreen => SelectedTabIndex == 2;
    public bool IsHistoryScreen => SelectedTabIndex == 3;
    /// <summary>The editor, or the « Modèle d'IA » screen it opens.</summary>
    public bool IsImportScreen => SelectedTabIndex is 4 or 7;
    public bool IsLibraryScreen => SelectedTabIndex == 5;
    public bool IsRecordScreen => SelectedTabIndex == 6;

    /// <summary>Opens a screen from the header menu. The tuner and audio screens need the engine.</summary>
    [RelayCommand]
    private void SelectScreen(string index)
    {
        if (!int.TryParse(index, out int value) || value < 0 || value >= ScreenNames.Count)
            return;
        if (!EngineAvailable && value is 1 or 2 or 6)
            return;
        SelectedTabIndex = value;
    }

    /// <summary>The song is played full screen: the window drops its header and footer.</summary>
    public bool IsFullScreen => Song.IsFullScreen;

    public bool IsNotFullScreen => !Song.IsFullScreen;

    private void OnSongChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SongViewModel.Song))
            Tuner?.SetSongTuning(Song.SongTuning); // the detector hears the song's lowest string
        if (e.PropertyName == nameof(SongViewModel.IsFullScreen))
        {
            OnPropertyChanged(nameof(IsFullScreen));
            OnPropertyChanged(nameof(IsNotFullScreen));
        }
    }
}

/// <summary>The XAML previewer and the tests: never installed, never updated.</summary>
internal sealed class NoUpdates : GuitarTeacher.App.Services.IUpdateService
{
    public bool IsInstalled => false;
    public string CurrentVersion => GuitarTeacher.App.Services.VelopackUpdateService.AssemblyVersion;
    public Task<GuitarTeacher.App.Services.UpdateCheck> CheckAsync(CancellationToken cancellation = default) =>
        Task.FromResult(new GuitarTeacher.App.Services.UpdateCheck(GuitarTeacher.App.Services.UpdateState.Unavailable));
    public Task DownloadAsync(Action<int>? progress, CancellationToken cancellation = default) => Task.CompletedTask;
    public void ApplyAndRestart() { }
}
