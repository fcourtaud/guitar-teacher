using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using GuitarTeacher.App.Mcp;
using GuitarTeacher.App.Services;
using GuitarTeacher.App.ViewModels;
using GuitarTeacher.App.Views;
using GuitarTeacher.Core.Audio;
using GuitarTeacher.Core.History;
using GuitarTeacher.Core.Import;
using GuitarTeacher.Core.Settings;
using GuitarTeacher.Interop;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.App;

public partial class App : Application
{
    private EngineEventPump? pump;
    private McpServerHost? mcp;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Lot 20: a newer version found at start-up is installed before anything else opens;
            // if that fails, the app starts as it is.
            if (Program.StartupCheck is { State: UpdateState.Available, Version: { } version })
            {
                AppearanceViewModel.ApplySaved(new SettingsStore(SettingsStore.DefaultPath));
                desktop.MainWindow = new UpdateWindow(Program.Updates, version, () =>
                {
                    StartApp(desktop);
                    desktop.MainWindow?.Show();
                });
            }
            else
            {
                StartApp(desktop);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void StartApp(IClassicDesktopStyleApplicationLifetime desktop)
    {
        var options = CommandLineOptions.Parse(desktop.Args ?? []);
        // Lot 18: the theme derived from the base colour kept in the settings, before anything shows.
        var appearanceStore = new SettingsStore(SettingsStore.DefaultPath);
        AppearanceViewModel.ApplySaved(appearanceStore);
        bool light = Environment.GetCommandLineArgs().Contains("--light");
        if (options.Theme is { } theme)
            Services.ThemeService.Apply(Core.Settings.ThemePalette.From(theme, light));
        var viewModel = CreateMainViewModel();
        viewModel.Appearance = new AppearanceViewModel(appearanceStore);
        // Lot 22: a new language shows after a restart; the new process waits for this one to end.
        viewModel.Appearance.RestartRequested += () =>
        {
            if (Environment.ProcessPath is { } exe)
                System.Diagnostics.Process.Start(exe, Program.RestartArgument);
            desktop.MainWindow?.Close();
        };
        desktop.MainWindow = new MainWindow { DataContext = viewModel };
        _ = StartMcpAsync(viewModel);
        desktop.Exit += (_, _) =>
        {
            pump?.Dispose();
            ShutdownEngine(); // no-op when already done by the Closing handler
        };

        // The plugin and the engine (which frees the VST3 module) must be released from a
        // background thread while this STA thread keeps pumping messages: Guitar Rig can wait
        // on it during its release. So: cancel the first close, release, then close for real.
        bool released = false;
        desktop.MainWindow.Closing += async (_, e) =>
        {
            if (released)
                return;
            e.Cancel = true;
            released = true;
            ExitTrace("close requested");
            if (mcp is not null)
                await mcp.DisposeAsync();
            viewModel.Song.OnClosing(); // lot 26: sleep allowed again, a listening stopped
            viewModel.Song.EndSession(); // a session still open is kept

            async Task ReleaseAsync()
            {
                if (viewModel.Audio?.Effect is { IsLoaded: true } effect)
                    await effect.ReleaseForExitAsync();
                ExitTrace("effect released");
                if (viewModel.Audio?.Instrument is { IsLoaded: true } instrument)
                    await instrument.ReleaseForExitAsync();
                ExitTrace("instrument released");
                pump?.Dispose();
                await Task.Run(ShutdownEngine);
                ExitTrace("engine shut down");
            }

            // A driver or a plugin that never answers (a device scan stuck in Windows Sandbox, a
            // plugin seen hanging on 12/12) must not keep the app alive: it would hold the
            // single-instance lock. Sessions and settings are written by now.
            var release = ReleaseAsync();
            if (await Task.WhenAny(release, Task.Delay(ExitTimeout)) != release)
            {
                ExitTrace("release still waiting: process ended");
                System.Diagnostics.Process.GetCurrentProcess().Kill();
                return;
            }
            desktop.MainWindow.Close();
        };

        // The device scan runs in the background so the window always shows (lot 15); the
        // test options below read the open device right away, so they keep the blocking start.
        if (options.SimulateInput is not null || options.Calibrate || options.Verify || options.Play)
            viewModel.Audio?.Start();
        else if (viewModel.Audio is { } audioSetup)
            _ = audioSetup.StartAsync();
        if (viewModel.Audio?.Effect is { } effect)
            _ = effect.StartAsync();
        if (viewModel.Audio?.Instrument is { } instrument)
            _ = instrument.StartAsync();
        if (options.Tab is { } tab && MainWindowViewModel.TabNames.ToList().IndexOf(tab) is >= 0 and var index)
            viewModel.SelectedTabIndex = index;
        // Song first (loading takes a moment), then the simulated input and the playback together,
        // so the WAV and the song start within a few milliseconds of each other.
        bool songOpen = options.OpenSong is { } songPath && viewModel.Song.Open(Path.GetFullPath(songPath));
        // --wait-mode forces it on; without it, the wait mode kept from the last session stays.
        if (options.WaitMode)
            viewModel.Song.WaitMode = true;
        if (options.SimulateInput is { } wav && viewModel.Audio is { IsOpen: true } audio)
            audio.SimulateInput(Path.GetFullPath(wav));
        if (options.Calibrate)
            viewModel.Audio?.Calibration?.CalibrateCommand.Execute(null);
        if (options.Verify)
            viewModel.Audio?.Calibration?.VerifyCommand.Execute(null);
        if (songOpen && options.FullScreen)
            viewModel.Song.IsFullScreen = true;
#if DEBUG
        if (songOpen && options.DemoResults)
            viewModel.Song.ShowDemoResults();
        if (Environment.GetCommandLineArgs().Contains("--show-appearance"))
            Avalonia.Threading.DispatcherTimer.RunOnce(() =>
            {
                if (desktop.MainWindow is MainWindow { AppearanceButton: { } button })
                    button.Flyout?.ShowAt(button);
            }, TimeSpan.FromSeconds(2));
        // --size 1280x720: the window at that size, to check that no screen needs to scroll.
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "--size") is var at and >= 0
            && Environment.GetCommandLineArgs().ElementAtOrDefault(at + 1)?.Split('x') is [var w, var h]
            && desktop.MainWindow is { } window)
        {
            window.WindowState = Avalonia.Controls.WindowState.Normal;
            window.Width = double.Parse(w, System.Globalization.CultureInfo.InvariantCulture);
            window.Height = double.Parse(h, System.Globalization.CultureInfo.InvariantCulture);
        }
        // --demo-rhythm (lot 28): the rhythm screen on the song, with a round of made-up verdicts.
        if (songOpen && Environment.GetCommandLineArgs().Contains("--rhythm"))
        {
            viewModel.OpenRhythm();
            if (Environment.GetCommandLineArgs().Contains("--demo-rhythm"))
                viewModel.Rhythm.ShowDemoVerdicts();
            else if (Environment.GetCommandLineArgs().Contains("--demo-listen"))
                viewModel.Rhythm.ShowDemoListening();
        }
        // --demo-loop: a loop on bars 1 to 2 (not kept), with --demo-results, the busiest song screen.
        if (songOpen && Environment.GetCommandLineArgs().Contains("--demo-loop"))
        {
            viewModel.Song.LoopFromBar = 1;
            viewModel.Song.LoopToBar = 2;
            viewModel.Song.LoopEnabled = true;
        }
        // --demo-tuner: strings heard in and out of tune and a few recognised notes, to look at the tuner without a guitar.
        if (Environment.GetCommandLineArgs().Contains("--demo-tuner") && viewModel.Tuner is { } demoTuner)
            foreach (var (midi, cents, time) in new[] { (40, -21f, 0.2), (40, -9f, 0.4), (40, -2f, 1.0), (45, 22f, 1.5), (45, 18f, 2.0), (50, -31f, 3.0), (55, 4f, 4.0), (59, 0f, 5.0), (64, 1f, 5.5), (45, 18f, 6.0) })
            {
                demoTuner.OnEngineEvent(new Interop.GtEvent { Type = Interop.GtEventType.NoteOn, Midi = midi, Cents = cents, TimeSeconds = time });
                demoTuner.OnEngineEvent(new Interop.GtEvent { Type = Interop.GtEventType.Pitch, Midi = midi, Cents = cents, TimeSeconds = time,
                                                              FrequencyHz = (float)(440 * Math.Pow(2, (midi + cents / 100.0 - 69) / 12)) });
            }
        // --open-draft file.tex: the editor on a tablature without a sheet, as after a recording.
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "--open-draft") is var draftAt and >= 0
            && Environment.GetCommandLineArgs().ElementAtOrDefault(draftAt + 1) is { } draft)
        {
            viewModel.SelectedTabIndex = MainWindowViewModel.TabNames.ToList().IndexOf("import");
            _ = viewModel.Import.OpenDraftAsync(Path.GetFullPath(draft), Ui.AppCs_BrouillonEnregistrementCorrigerNotesDans);
        }
        if (options.ThemeLater is { } later)
            Avalonia.Threading.DispatcherTimer.RunOnce(
                () => Services.ThemeService.Apply(Core.Settings.ThemePalette.From(later, light)), TimeSpan.FromSeconds(3));
#endif
        if (songOpen && options.Play)
            viewModel.Song.PlayPauseCommand.Execute(null);
        if (options.Import is { } sheet)
        {
            viewModel.SelectedTabIndex = MainWindowViewModel.TabNames.ToList().IndexOf("import");
            _ = ImportFromCommandLineAsync(viewModel.Import, sheet, options.Convert);
        }
        pump?.Start();
        StartUpdateChecks(viewModel);
    }

    /// <summary>Lot 20: a silent check a minute after the start, then every hour; it only shows a button.</summary>
    private static void StartUpdateChecks(MainWindowViewModel viewModel)
    {
        var updates = new UpdatesViewModel(Program.Updates, new SettingsStore(SettingsStore.DefaultPath));
        viewModel.Updates = updates;
        Avalonia.Threading.DispatcherTimer.RunOnce(() => _ = updates.CheckNowAsync(), TimeSpan.FromMinutes(1));
        var hourly = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromHours(1) };
        hourly.Tick += (_, _) => _ = updates.CheckNowAsync();
        hourly.Start();
    }

    /// <summary>The history and library database, for the MCP tools (lot 25).</summary>
    private HistoryStore? historyStore;

    private MainWindowViewModel CreateMainViewModel()
    {
        bool newDatabase = !File.Exists(HistoryStore.DefaultPath);
        var history = new HistoryStore(HistoryStore.DefaultPath);
        historyStore = history;
        // First start with the library: the songs already played join it, with their history.
        try
        {
            history.AdoptPlayedSongs();
            // First start of an installed copy (lot 15): the test songs shipped with it.
            if (newDatabase)
                FirstRunSeed.AddSongs(history, FirstRunSeed.SongsFolder(FirstRunSeed.DefaultFolder));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
        {
            // The library stays as it is; the songs can still be added by hand.
        }
        try
        {
            // The FreePats notes shipped with an installed copy, so the score plays without any download.
            FirstRunSeed.CopySounds(FirstRunSeed.SoundsFolder(FirstRunSeed.DefaultFolder), GuitarSamples.DefaultFolder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The synthesized string plays the score instead.
        }
        try
        {
            Engine.Init();
            var audioEngine = new NativeAudioEngine();
            var audio = new AudioSetupViewModel(audioEngine, new SettingsStore(SettingsStore.DefaultPath));
            var tuner = new TunerViewModel(new SettingsStore(SettingsStore.DefaultPath), audioEngine);
            var transport = new NativeTransport();
            var metronome = new NativeMetronome();
            var evaluator = new NativeEvaluator();
            var song = new SongViewModel(transport, () => audio.IsOpen, metronome, evaluator);
            var keepAwake = new SharedKeepAwake(new WindowsKeepAwake()); // lot 26: no sleep while a song runs
            song.KeepAwake = keepAwake.For(song);
            song.AnnouncementVoice = new WindowsAnnouncementVoice(); // lot 27: « Plus vite : 88 » in the headphones
            var record = new RecordViewModel(audioEngine, transport, metronome, evaluator, () => audio.IsOpen,
                                             () => audio.AppliedLatency);
            audio.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(AudioSetupViewModel.IsOpen) && !audio.IsOpen)
                    record.OnAudioClosed();
                if (e.PropertyName == nameof(AudioSetupViewModel.IsOpen) && audio.IsOpen)
                    song.OnAudioOpened(); // the song opened before the interface: check its tuning now
            };
            audio.Calibration = new CalibrationViewModel(transport, metronome, audio, evaluator);
            audio.Calibration.EngineLent += lent => song.LendEngine(lent);
            audio.Effect = new EffectViewModel(new NativePluginHost(), new SettingsStore(SettingsStore.DefaultPath), history);
            audio.Instrument = new InstrumentViewModel(new NativeInstrumentHost(), new SettingsStore(SettingsStore.DefaultPath));
            _ = audio.ApplyGuitarSoundsAsync(); // the score played with the FreePats guitar notes
            // Lot 17: sessions recorded for the developer (off until the player turns it on, lot 20).
            var contributor = new ContributorViewModel(new SettingsStore(SettingsStore.DefaultPath), audioEngine, () => audio.IsOpen,
                                                       () => audio.CalibratedLatency, () => tuner.CurrentLowestFrequency,
                                                       credentials: Credentials, isPlaying: () => song.IsPlaying,
                                                       appliedLatency: () => audio.AppliedLatency);
            audio.Contributor = contributor;
            StartContributorSending(contributor, song);
            song.Contributor = contributor.Recorder;
            song.Effect = audio.Effect;
            song.Audio = audio;
            song.PracticeStore = new SettingsStore(SettingsStore.DefaultPath); // the last tempo, tolerance, metronome…
            song.History = history;
            song.Library = history;
            pump = new EngineEventPump();
            pump.Subscribe(audio.OnEngineEvent);
            pump.Subscribe(tuner.OnEngineEvent);
            pump.Subscribe(song.OnEngineEvent);
            pump.Subscribe(audio.Calibration.OnEngineEvent);
            pump.Subscribe(record.OnEngineEvent);
            // Lot 28: the rhythm screen, on the same engine.
            var rhythm = new RhythmViewModel(transport, metronome, evaluator, () => audio.IsOpen) { Audio = audio };
            rhythm.KeepAwake = keepAwake.For(rhythm); // nor while its pattern is listened to or played
            pump.Subscribe(rhythm.OnEngineEvent);
            var historyView = new HistoryViewModel(history);
            var library = new LibraryViewModel(history);
            library.FilterStore = new SettingsStore(SettingsStore.DefaultPath); // lot 25: the tags and the collection chosen
            song.SessionSaved += historyView.Refresh;
            song.SessionSaved += library.Refresh;
            return new MainWindowViewModel(Lang.F(Ui.AppCs_MoteurVersion, Engine.Version), audio, tuner, song, historyView, CreateImport(), library, record, CreateAiSettings(), rhythm);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or EngineException)
        {
            // Songs still work without the engine; tuner and audio tabs are disabled.
            var songOnly = new SongViewModel { History = history, Library = history };
            return new MainWindowViewModel(Lang.F(Ui.AppCs_MoteurIndisponible, ex.Message), null, null, songOnly, new HistoryViewModel(history),
                                           CreateImport(), new LibraryViewModel(history), aiSettings: CreateAiSettings());
        }
    }

    // Lot 12: the MCP server through which Claude edits the tablature open in the editor.
    private async Task StartMcpAsync(MainWindowViewModel viewModel)
    {
        var settings = new SettingsStore(SettingsStore.DefaultPath).Load().Mcp;
        if (!settings.Enabled)
            return;
        var tools = new TabTools(viewModel.Import, new AvaloniaUiInvoker(), viewModel.ShowEditor)
        {
            Shelves = historyStore, LibraryChanged = viewModel.Library.Refresh, // lot 25: add_to_library puts the song in its place
        };
        try
        {
            var practice = new PracticeTools(viewModel.Song, new AvaloniaUiInvoker(), viewModel.ShowSong);
            var library = historyStore is { } store
                ? new LibraryTools(store, store, new AvaloniaUiInvoker(), viewModel.Library.Refresh)
                : null;
            mcp = await McpServerHost.StartAsync(settings.Port, tools, practice, library: library);
            viewModel.Import.RemoteControl = Lang.F(Ui.AppCs_PilotableClaude, mcp.Address);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or System.Net.Sockets.SocketException)
        {
            viewModel.Import.RemoteControl = Lang.F(Ui.AppCs_PilotageClaudeIndisponiblePortReglable, ex.Message);
        }
    }

    private static async Task ImportFromCommandLineAsync(ImportViewModel import, string path, bool convert)
    {
        await import.OpenAsync(path);
        if (convert)
            await import.ConvertCommand.ExecuteAsync(null);
    }

    // The service, key and model are looked up at each conversion: they can change while the app runs
    // (« Modèle d'IA » screen, or the GT_ROUTER_* / ANTHROPIC_API_KEY variables as a fallback).
    private static ImportViewModel CreateImport() =>
        new(() => AiSetup.CreateTranscriber(new SettingsStore(SettingsStore.DefaultPath).Load().Ai, Credentials, AiSetup.ReadEnvironment));

    private static readonly WindowsCredentialStore Credentials = new();

    /// <summary>
    /// Lot 21: the sessions go to the developer's depot when the option is on: 10 s after a session,
    /// 30 s after the start, then every 10 minutes while some wait. Never while a song plays: playing
    /// stops a sending at once.
    /// </summary>
    private static void StartContributorSending(ContributorViewModel contributor, SongViewModel song)
    {
        void Later(TimeSpan delay) => Avalonia.Threading.DispatcherTimer.RunOnce(() => _ = contributor.TrySendAsync(), delay);
        contributor.Recorder.SessionsChanged += () => Later(TimeSpan.FromSeconds(10));
        song.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SongViewModel.IsPlaying) && song.IsPlaying)
                contributor.PauseSending();
        };
        Later(TimeSpan.FromSeconds(30));
        var retry = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(10) };
        retry.Tick += (_, _) => _ = contributor.TrySendAsync();
        retry.Start();
    }

    private static AiSettingsViewModel CreateAiSettings() => new(new SettingsStore(SettingsStore.DefaultPath), Credentials);

    // Exit steps, written when GT_EXIT_TRACE is set (diagnosing a hang on close).
    /// <summary>How long the plugins and the engine get to let go when the app closes.</summary>
    private static readonly TimeSpan ExitTimeout = TimeSpan.FromSeconds(10);

    private static void ExitTrace(string step)
    {
        if (Environment.GetEnvironmentVariable("GT_EXIT_TRACE") is { Length: > 0 } file)
            File.AppendAllText(file, $"{DateTime.Now:HH:mm:ss.fff} {step}{Environment.NewLine}");
    }

    // May run on a background thread (see the Closing handler): no UI object here.
    private static void ShutdownEngine()
    {
        try
        {
            Engine.Shutdown();
        }
        catch (DllNotFoundException)
        {
            // Engine never loaded.
        }
    }
}
