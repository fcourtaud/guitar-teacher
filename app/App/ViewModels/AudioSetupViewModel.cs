using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.Core.Audio;
using GuitarTeacher.Core.Settings;
using GuitarTeacher.Interop;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.App.ViewModels;

/// <summary>Lot 1 screen: pick the driver, the guitar input and the headphone output, monitor, meter.</summary>
public partial class AudioSetupViewModel : ViewModelBase
{
    private readonly IAudioEngine engine;
    private readonly SettingsStore store;
    private AppSettings settings;
    private readonly LevelDisplay inputLevel = new();
    private readonly LevelDisplay outputLevel = new();
    private double lastStateRefresh;
    private string? shownState;

    public AudioSetupViewModel(IAudioEngine engine, SettingsStore store)
    {
        this.engine = engine;
        this.store = store;
        settings = store.Load();
        monitoring = settings.Audio.Monitoring;
    }

    public ObservableCollection<DeviceTypeInfo> DeviceTypes { get; } = [];
    public ObservableCollection<string> Inputs { get; } = [];
    public ObservableCollection<string> Outputs { get; } = [];
    public ObservableCollection<Choice<int>> InputChannels { get; } = [];
    public ObservableCollection<Choice<int>> SampleRates { get; } = [];
    public ObservableCollection<Choice<int>> BufferSizes { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OutputSelectable))]
    [NotifyCanExecuteChangedFor(nameof(ShowDriverPanelCommand))]
    private DeviceTypeInfo? selectedType;

    [ObservableProperty] private string? selectedInput;
    [ObservableProperty] private string? selectedOutput;
    [ObservableProperty] private Choice<int>? selectedInputChannel;
    [ObservableProperty] private Choice<int>? selectedSampleRate;
    [ObservableProperty] private Choice<int>? selectedBufferSize;
    [ObservableProperty] private bool monitoring;

    [ObservableProperty] private bool isOpen;
    [ObservableProperty] private string status = Ui.AudioSetupVm_AucunPeripheriqueOuvert;
    [ObservableProperty] private bool hasError;
    [ObservableProperty] private string latencyText = "";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InputLevelPercent))]
    private double inputLevelFraction;

    /// <summary>The input level, 0 to 100 (the width of the meter's bar).</summary>
    public double InputLevelPercent => InputLevelFraction * 100;
    [ObservableProperty] private double outputLevelFraction;
    [ObservableProperty] private string inputLevelText = "–∞ dB";
    [ObservableProperty] private string outputLevelText = "–∞ dB";
    [ObservableProperty] private string clockText = "";

    /// <summary>Latency calibration panel shown under the device settings (set by the app).</summary>
    public CalibrationViewModel? Calibration { get; set; }

    /// <summary>Effect plugin panel (Guitar Rig), set by the app.</summary>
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
            OnPropertyChanged();
            OnChainChanged();
        }
    }

    private EffectViewModel? effect;

    private void OnEffectChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => OnChainChanged();

    // --- Lot 19: the « Ton matériel » screen ---------------------------------------------------------

    /// <summary>How long the loudest attack is held for the gain advice, in seconds.</summary>
    public const double PeakHoldSeconds = 5;

    private readonly Queue<(double Time, double Db)> peaks = new();

    /// <summary>The loudest input level of the last seconds (dBFS), null while the audio is closed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GainAdvice), nameof(PeakFraction), nameof(PeakPercent), nameof(HasPeak))]
    private double? peakDb;

    /// <summary>Where the held peak sits on the level meter (0 to 1).</summary>
    public double PeakFraction => PeakDb is { } db ? (db - LevelDisplay.FloorDb) / -LevelDisplay.FloorDb : 0;

    public string GainAdvice => AdviseGain(IsOpen ? PeakDb : null, IsOpen);

    public double PeakPercent => PeakFraction * 100;

    public bool HasPeak => PeakDb is > LevelDisplay.FloorDb;

    /// <summary>
    /// The gain advice, from the loudest attack of the last seconds: the detection wants a clear
    /// signal that never clips.
    /// </summary>
    public static string AdviseGain(double? peakDb, bool open = true)
    {
        if (!open)
            return Ui.AudioSetupVm_OuvreInterfaceAudioVoirNiveau;
        if (peakDb is not { } db || db <= -50)
            return Ui.AudioSetupVm_PasSonGuitareJoueQuelques;
        string level = string.Create(CultureInfo.CurrentCulture, $"{db:0} dB").Replace("-", "−");
        if (db < -30)
            return Lang.F(Ui.AudioSetupVm_NiveauFaibleTesAttaquesMontent, level);
        if (db <= -6)
            return Lang.F(Ui.AudioSetupVm_BonNiveauTesAttaquesMontent, level);
        if (db < -1)
            return Lang.F(Ui.AudioSetupVm_PeuFortTesAttaquesMontent, level);
        return Lang.F(Ui.AudioSetupVm_TropFortCaSatureBaisse, level);
    }

    /// <summary>The input as the sound path shows it: the device, then the channel of the guitar.</summary>
    public string ChainInput => SelectedInput is { Length: > 0 } input ? input : Ui.AudioSetupVm_AucuneEntree;

    public string ChainInputNote => !IsOpen ? Ui.AudioSetupVm_AudioFerme : SelectedInputChannel is { } c ? Lang.F(Ui.AudioSetupVm_CanalN, c.Label) : Ui.AudioSetupVm_EntreeChoisie;

    public string ChainEffect => Effect is { IsLoaded: true } e ? e.PluginName : Ui.AudioSetupVm_PasEffet;

    public string ChainEffectNote => Effect is { IsLoaded: true, Bypass: true } ? Ui.AudioSetupVm_ContourneSonClair
        : !Monitoring ? Ui.AudioSetupVm_EcouteCasqueCoupee
        : Effect is { IsLoaded: true } ? Ui.AudioSetupVm_Casque : Ui.AudioSetupVm_GuitareEntendueSansTraitement;

    public string ChainOutput => SelectedOutput is { Length: > 0 } output ? output : Ui.AudioSetupVm_AucuneSortie;

    /// <summary>Set when the open interface has no latency calibration: say it plainly.</summary>
    public bool NeedsCalibration => IsOpen && CalibratedLatency is null;

    public string CalibrationWarning =>
        Lang.F(Ui.AudioSetupVm_PasEncoreCaleAvecCette, DeviceSummary)
        + Ui.AudioSetupVm_SansLuiAppliPeutTe;

    /// <summary>The pill of the header: « Prête · … » or closed.</summary>
    public string HeaderStatus => IsOpen ? Lang.F(Ui.AudioSetupVm_Prete, DeviceSummary) : Ui.AudioSetupVm_AudioFermee;

    private void OnChainChanged()
    {
        OnPropertyChanged(nameof(ChainInput));
        OnPropertyChanged(nameof(ChainInputNote));
        OnPropertyChanged(nameof(ChainEffect));
        OnPropertyChanged(nameof(ChainEffectNote));
        OnPropertyChanged(nameof(ChainOutput));
        OnPropertyChanged(nameof(NeedsCalibration));
        OnPropertyChanged(nameof(CalibrationWarning));
        OnPropertyChanged(nameof(HeaderStatus));
        OnPropertyChanged(nameof(GainAdvice));
    }


    partial void OnSelectedInputChannelChanged(Choice<int>? value) => OnChainChanged();

    partial void OnSelectedOutputChanged(string? value) => OnChainChanged();

    partial void OnDeviceSummaryChanged(string value) => OnChainChanged();

    partial void OnCalibratedLatencyChanged(double? value) => OnChainChanged();

    private void HoldPeak(double time, double db)
    {
        peaks.Enqueue((time, db));
        while (peaks.Count > 0 && time - peaks.Peek().Time > PeakHoldSeconds)
            peaks.Dequeue();
        PeakDb = peaks.Max(p => p.Db);
    }

    /// <summary>Lot 17: the contributor mode (sessions recorded for the developer), set by the app.</summary>
    public ContributorViewModel? Contributor { get; set; }

    /// <summary>Lot 13: the instrument that plays the song (Kontakt).</summary>
    public InstrumentViewModel? Instrument { get; set; }

    /// <summary>Calibrated round-trip latency of the open configuration, if any (seconds).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LatencyStatus), nameof(LatencySummary))]
    private double? calibratedLatency;

    /// <summary>One line for the window header: driver, rate and buffer of the open device.</summary>
    [ObservableProperty] private string deviceSummary = Ui.AudioSetupVm_AudioFerme2;

    /// <summary>Short form of <see cref="LatencyStatus"/>, for the window header.</summary>
    public string LatencySummary => CalibratedLatency is { } l
        ? Lang.F(Ui.AudioSetupVm_LatenceCalibreeMs, l * 1000)
        : Ui.AudioSetupVm_LatenceNonCalibree;

    private string? deviceKey;
    private double driverLatency;

    /// <summary>
    /// Lot 29: the latency taken off the notes (seconds): the calibrated one, else the round trip the
    /// driver announces. The driver's leaves out converters and detection, but is closer than 0.
    /// </summary>
    [ObservableProperty] private double appliedLatency;

    /// <summary>
    /// The calibration measured less than the driver's round trip, which no hardware can do: the player
    /// strikes ahead of the clicks. The driver's latency is used, or playing in time would be judged late.
    /// </summary>
    public bool IsCalibrationLimited { get; private set; }

    /// <summary>A driver announcing more than this is not believed (seconds).</summary>
    public const double MaxDriverLatency = 0.25;

    public string LatencyStatus => CalibratedLatency is { } l
        ? Lang.F(Ui.AudioSetupVm_LatenceCalibreeMsCompenseeNotes, l * 1000)
        : Ui.AudioSetupVm_LatenceNonCalibreeCetteConfiguration;

    /// <summary>Stores and applies a calibrated latency for the open configuration.</summary>
    public void SaveLatency(double seconds)
    {
        if (deviceKey is null)
            return;
        var table = new Dictionary<string, double>(settings.Audio.LatencyMs) { [deviceKey] = Math.Round(seconds * 1000, 1) };
        Save(settings.Audio with { LatencyMs = table });
        ApplyLatency();
    }

    private void ApplyLatency()
    {
        // The measure is kept as it is in the settings; only what is applied is limited.
        double? measured = deviceKey is not null && settings.Audio.LatencyMs.TryGetValue(deviceKey, out var ms) ? ms / 1000.0 : null;
        IsCalibrationLimited = measured < driverLatency;
        CalibratedLatency = measured is { } m ? Math.Max(m, driverLatency) : null;
        AppliedLatency = CalibratedLatency ?? driverLatency;
        engine.SetLatencyCompensation(AppliedLatency);
    }

    /// <summary>
    /// The configuration really open: the driver's own panel can change the buffer while it is open, and
    /// each buffer has its calibration.
    /// </summary>
    private void TrackConfiguration(AudioState state)
    {
        string key = AudioSettings.DeviceKey(state.Type, state.Input, state.Output, (int)Math.Round(state.SampleRate), state.BufferSize);
        double announced = state.RoundTripMs / 1000;
        if (!(announced >= 0 && announced <= MaxDriverLatency))
            announced = 0;
        if (key == deviceKey && announced == driverLatency)
            return;
        deviceKey = key;
        driverLatency = announced;
        ApplyLatency();
    }

    /// <summary>ASIO drives input and output with one device: the output then follows the input.</summary>
    public bool OutputSelectable => SelectedType?.SeparateInputsAndOutputs ?? true;

    /// <summary>Lists the devices, restores the saved choice and reopens it if there is one.</summary>
    public void Start()
    {
        Refresh();
        ReopenSaved();
    }

    /// <summary>
    /// Same as <see cref="Start"/>, with the device scan on a background thread (the engine runs it on
    /// its own message thread): the window shows at once, even when a driver is slow to answer or
    /// never does (seen with the redirected sound card of Windows Sandbox, lot 15).
    /// </summary>
    public async Task StartAsync()
    {
        DeviceSummary = Ui.AudioSetupVm_RecherchePeripheriquesAudio;
        Status = Ui.AudioSetupVm_RecherchePeripheriquesAudio;
        IReadOnlyList<DeviceTypeInfo> types;
        try
        {
            types = await Task.Run(engine.ListDevices);
        }
        catch (EngineException ex)
        {
            DeviceSummary = Ui.AudioSetupVm_AudioFerme2;
            ShowError(Lang.F(Ui.AudioSetupVm_RecherchePeripheriquesImpossible, ex.Message));
            return;
        }
        DeviceSummary = Ui.AudioSetupVm_AudioFerme2;
        Status = Ui.AudioSetupVm_AucunPeripheriqueOuvert;
        ShowDevices(types);
        ReopenSaved();
    }

    private void ReopenSaved()
    {
        if (settings.Audio.HasDevice && SelectedType?.Type == settings.Audio.DeviceType)
            Apply();
    }

    [RelayCommand]
    private void Refresh() => ShowDevices(engine.ListDevices());

    private void ShowDevices(IReadOnlyList<DeviceTypeInfo> types)
    {
        var saved = settings.Audio;
        DeviceTypes.Clear();
        foreach (var type in types)
            DeviceTypes.Add(type);

        SelectedType = DeviceTypes.FirstOrDefault(t => t.Type == saved.DeviceType) ?? DeviceTypes.FirstOrDefault();
        SelectIfPresent(Inputs, saved.InputDevice, v => SelectedInput = v);
        SelectIfPresent(Outputs, saved.OutputDevice, v => SelectedOutput = v);
        ResetDeviceChoices(saved.InputChannel, saved.SampleRate, saved.BufferSize);
    }

    [RelayCommand]
    private void Apply()
    {
        if (SelectedType is null || string.IsNullOrEmpty(SelectedInput) || string.IsNullOrEmpty(SelectedOutput))
        {
            ShowError(Ui.AudioSetupVm_ChoisirTypePiloteEntreeSortie);
            return;
        }

        try
        {
            engine.OpenAudio(SelectedType.Type, SelectedInput, SelectedOutput,
                             SelectedInputChannel?.Value ?? 0, SelectedSampleRate?.Value ?? 0, SelectedBufferSize?.Value ?? 0);
            engine.SetMonitoring(Monitoring);
            lastStateRefresh = 0;
            shownState = null;
            var state = engine.GetAudioState();
            ShowOpenState(state);
            Save(settings.Audio with
            {
                DeviceType = state.Type,
                InputDevice = state.Input,
                OutputDevice = state.Output,
                InputChannel = state.InputChannel,
                SampleRate = (int)Math.Round(state.SampleRate),
                BufferSize = state.BufferSize,
            });
            TrackConfiguration(state);
            ApplyLatency(); // the engine was reopened: tell it again even when nothing changed
        }
        catch (EngineException ex)
        {
            IsOpen = false;
            LatencyText = "";
            DeviceSummary = Ui.AudioSetupVm_AudioFerme2;
            ShowError(Lang.F(Ui.AudioSetupVm_OuvertureImpossible, Explain(ex.Message)));
        }
    }

    // JUCE's messages are in English; the ones a user can fix get a French explanation.
    private static string Explain(string message) =>
        message.Contains("common sample rate", StringComparison.OrdinalIgnoreCase)
            ? Ui.AudioSetupVm_EntreeSortieNeFonctionnentPas
              + Ui.AudioSetupVm_ParametresWindowsSystemeSonSortie
            : message;

    [RelayCommand]
    private void Close()
    {
        engine.CloseAudio();
        deviceKey = null;
        driverLatency = 0;
        IsCalibrationLimited = false;
        CalibratedLatency = null;
        AppliedLatency = 0;
        IsOpen = false;
        LatencyText = "";
        DeviceSummary = Ui.AudioSetupVm_AudioFerme2;
        HasError = false;
        Status = Ui.AudioSetupVm_AucunPeripheriqueOuvert;
        inputLevel.Reset();
        outputLevel.Reset();
        PublishLevels();
    }

    [ObservableProperty] private bool isSimulating;
    [ObservableProperty] private string simulationText = "";

    /// <summary>Plays a WAV file as if it were the guitar (the device stays open for timing and output).</summary>
    public void SimulateInput(string wavPath)
    {
        try
        {
            engine.SimulateInput(wavPath);
            IsSimulating = true;
            SimulationText = Lang.F(Ui.AudioSetupVm_EntreeSimulee, Path.GetFileName(wavPath));
            HasError = false;
        }
        catch (EngineException ex)
        {
            ShowError(Lang.F(Ui.AudioSetupVm_LectureFichierImpossible, ex.Message));
        }
    }

    [RelayCommand]
    private void StopSimulation()
    {
        engine.SimulateInput(null);
        IsSimulating = false;
        SimulationText = "";
    }

    // Lot 2: recordings of the real guitar for the test set (assets/test-audio/real).
    public const double MaxRecordingSeconds = 600;

    /// <summary>Where recordings go (one WAV per take, named by date and time).</summary>
    public string RecordingDirectory { get; init; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GuitarTeacher", "enregistrements");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RecordButtonText))]
    [NotifyCanExecuteChangedFor(nameof(ReplayLastRecordingCommand))]
    private bool isRecording;

    /// <summary>The take just recorded (else the newest file of the folder is replayed).</summary>
    public string? LastRecordingPath { get; private set; }

    private bool CanReplay() => IsOpen && !IsRecording;

    /// <summary>
    /// Plays the last take back as if it were the guitar: heard in the headphones through the
    /// effect, like the guitar itself. A second call stops it.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanReplay))]
    private void ReplayLastRecording()
    {
        if (IsSimulating)
        {
            StopSimulation();
            return;
        }
        var path = LastRecordingPath is { } last && File.Exists(last)
            ? last
            : Directory.Exists(RecordingDirectory)
                ? new DirectoryInfo(RecordingDirectory).GetFiles("guitare-*.wav").OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault()?.FullName
                : null;
        if (path is null)
        {
            RecordingText = Ui.AudioSetupVm_AucunEnregistrementReecouter;
            return;
        }
        SimulateInput(path);
        if (IsSimulating)
            SimulationText = Monitoring
                ? Lang.F(Ui.AudioSetupVm_Reecoute, Path.GetFileName(path))
                : Lang.F(Ui.AudioSetupVm_ReecouteEcouteCasqueEstCoupee, Path.GetFileName(path));
    }

    [ObservableProperty] private string recordingText = "";

    public string RecordButtonText => IsRecording ? Ui.AudioSetupVm_ArreterEnregistrement : Ui.AudioSetupVm_EnregistrerGuitare;

    private string? recordingPath;

    [RelayCommand(CanExecute = nameof(IsOpen))]
    private void ToggleRecording()
    {
        if (!IsRecording)
        {
            if (Contributor?.Recorder.IsActive == true)
            {
                ShowError(Ui.AudioSetupVm_ModeContributeurEnregistreDejaCette);
                return;
            }
            if (engine.GetAudioState().Recording)
            {
                ShowError(Ui.AudioSetupVm_EnregistrementEstDejaCoursEcran);
                return;
            }
            recordingPath = Path.Combine(RecordingDirectory, $"guitare-{DateTime.Now:yyyyMMdd-HHmmss}.wav");
            try
            {
                engine.StartRecording(recordingPath, MaxRecordingSeconds);
                IsRecording = true;
                RecordingText = Ui.AudioSetupVm_Enregistrement0GuitareBruteSans;
                HasError = false;
            }
            catch (EngineException ex)
            {
                ShowError(Lang.F(Ui.AudioSetupVm_EnregistrementImpossible, ex.Message));
            }
            return;
        }

        try
        {
            double seconds = engine.StopRecording();
            LastRecordingPath = recordingPath;
            RecordingText = Lang.F(Ui.AudioSetupVm_Enregistre, Path.GetFileName(recordingPath), seconds);
        }
        catch (EngineException ex)
        {
            ShowError(Lang.F(Ui.AudioSetupVm_EnregistrementNonEcrit, ex.Message));
            RecordingText = "";
        }
        IsRecording = false;
    }

    // The score played with guitar notes ("Entendre la partition"): the FreePats bank.

    /// <summary>Where the notes of the score are kept (one WAV per pitch).</summary>
    public string GuitarSoundsDirectory { get; init; } = GuitarSamples.DefaultFolder;

    /// <summary>Where the downloaded FreePats bank is unpacked.</summary>
    public string GuitarBankDirectory { get; init; } = GuitarSamples.BankFolder;

    [ObservableProperty] private string guitarSoundsText = "";

    /// <summary>
    /// Sends the notes to the engine (at start-up); imports them from the unpacked bank the first
    /// time. Says what is used.
    /// </summary>
    public async Task ApplyGuitarSoundsAsync()
    {
        IReadOnlyList<GuitarSample> samples;
        try
        {
            samples = await Task.Run(() =>
            {
                GuitarSamples.ImportIfMissing(GuitarBankDirectory, GuitarSoundsDirectory);
                return GuitarSamples.Load(GuitarSoundsDirectory);
            });
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            GuitarSoundsText = Lang.F(Ui.AudioSetupVm_BanqueFreepatsNonLue, ex.Message);
            return;
        }
        try
        {
            engine.SetGuideSamples(samples.Select(s => (s.Midi, s.SampleRate, s.Data)).ToList());
        }
        catch (EngineException ex)
        {
            ShowError(Lang.F(Ui.AudioSetupVm_SonsPartitionNonCharges, ex.Message));
        }
        GuitarSoundsText = GuitarSamples.Describe(samples);
    }

    [RelayCommand]
    private void OpenRecordingFolder()
    {
        Directory.CreateDirectory(RecordingDirectory);
        Process.Start(new ProcessStartInfo { FileName = RecordingDirectory, UseShellExecute = true });
    }

    [RelayCommand(CanExecute = nameof(CanShowDriverPanel))]
    private void ShowDriverPanel()
    {
        try
        {
            engine.ShowDriverPanel();
        }
        catch (EngineException ex)
        {
            ShowError(ex.Message);
        }
    }

    private bool CanShowDriverPanel() => IsOpen && SelectedType?.Type == "ASIO";

    partial void OnIsOpenChanged(bool value)
    {
        ShowDriverPanelCommand.NotifyCanExecuteChanged();
        ToggleRecordingCommand.NotifyCanExecuteChanged();
        ReplayLastRecordingCommand.NotifyCanExecuteChanged();
        if (!value && IsRecording)
        {
            IsRecording = false; // the engine drops a recording with its device
            RecordingText = Ui.AudioSetupVm_EnregistrementPerduPeripheriqueEteFerme;
        }
        if (!value)
        {
            peaks.Clear();
            PeakDb = null;
        }
        OnChainChanged();
    }

    /// <summary>Called by the event pump for every engine event.</summary>
    public void OnEngineEvent(in GtEvent e)
    {
        if (e.Type != GtEventType.Level)
            return;

        // The driver panel or the driver itself can change the buffer: re-read the state now and then.
        if (IsOpen && e.TimeSeconds - lastStateRefresh >= 2.0)
        {
            lastStateRefresh = e.TimeSeconds;
            var state = engine.GetAudioState();
            if (state.Open)
            {
                ShowOpenState(state);
                TrackConfiguration(state);
            }
            if (IsRecording && state.Recording)
                RecordingText = Lang.F(Ui.AudioSetupVm_EnregistrementGuitareBruteSansEffet, state.RecordedSeconds);
        }
        inputLevel.Update(e.InputPeak);
        outputLevel.Update(e.OutputPeak);
        HoldPeak(e.TimeSeconds, LevelDisplay.ToDb(e.InputPeak));
        PublishLevels();
        ClockText = Lang.F(Ui.AudioSetupVm_AudioCours, e.TimeSeconds);
    }

    partial void OnSelectedTypeChanged(DeviceTypeInfo? value)
    {
        Inputs.Clear();
        Outputs.Clear();
        if (value is null)
            return;
        foreach (var name in value.Inputs)
            Inputs.Add(name);
        foreach (var name in value.Outputs)
            Outputs.Add(name);
        SelectedInput = Inputs.FirstOrDefault();
        SelectedOutput = OutputSelectable ? Outputs.FirstOrDefault() : SelectedInput;
        ResetDeviceChoices(0, 0, 0);
    }

    partial void OnSelectedInputChanged(string? value)
    {
        if (!OutputSelectable)
            SelectedOutput = value;
        OnChainChanged();
    }

    partial void OnMonitoringChanged(bool value)
    {
        OnChainChanged();
        engine.SetMonitoring(value);
        Save(settings.Audio with { Monitoring = value });
    }

    private void ShowOpenState(AudioState state)
    {
        IsOpen = state.Open;
        if (IsSimulating && !state.Simulating)
        {
            IsSimulating = false;
            SimulationText = "";
        }
        HasError = false;
        Status = Lang.F(Ui.AudioSetupVm_Ouvert, state.Type, state.Input, state.Output);
        DeviceSummary = Lang.F(Ui.AudioSetupVm_DeviceSummary, state.Type == "ASIO" ? state.Input : state.Type, state.SampleRate / 1000, state.BufferSize);
        LatencyText = Lang.F(Ui.AudioSetupVm_AllerRetourAnnoncePiloteMs, state.RoundTripMs, state.InputLatencyMs, state.OutputLatencyMs, state.BufferMs);

        // The periodic re-read must not undo a choice the user is making: the lists and selections
        // are only reset when the device itself changed (after "Appliquer", or from its driver panel).
        string shown = string.Join('|', state.Type, state.Input, state.Output, state.InputChannel, state.SampleRate,
                                   state.BufferSize, string.Join(',', state.InputChannels), string.Join(',', state.SampleRates),
                                   string.Join(',', state.BufferSizes));
        if (shown == shownState)
            return;
        shownState = shown;

        Replace(InputChannels, state.InputChannels.Select((name, i) => new Choice<int>(i, $"{i + 1} · {name}")));
        SelectedInputChannel = InputChannels.FirstOrDefault(c => c.Value == state.InputChannel);

        int rate = (int)Math.Round(state.SampleRate);
        Replace(SampleRates, state.SampleRates.Select(r => (int)Math.Round(r)).Distinct()
                                              .Select(r => new Choice<int>(r, $"{r} Hz")));
        SelectedSampleRate = SampleRates.FirstOrDefault(c => c.Value == rate);

        Replace(BufferSizes, state.BufferSizes.Select(b => new Choice<int>(b, FormatBuffer(b, state.SampleRate))));
        SelectedBufferSize = BufferSizes.FirstOrDefault(c => c.Value == state.BufferSize);
    }

    private void ResetDeviceChoices(int channel, int sampleRate, int bufferSize)
    {
        Replace(InputChannels, [new Choice<int>(channel, $"{channel + 1}")]);
        SelectedInputChannel = InputChannels[0];
        Replace(SampleRates, [new Choice<int>(sampleRate, sampleRate > 0 ? $"{sampleRate} Hz" : Ui.AudioSetupVm_Defaut)]);
        SelectedSampleRate = SampleRates[0];
        Replace(BufferSizes, [new Choice<int>(bufferSize, bufferSize > 0 ? Lang.F(Ui.AudioSetupVm_Echantillons, bufferSize) : Ui.AudioSetupVm_Defaut)]);
        SelectedBufferSize = BufferSizes[0];
    }

    private void PublishLevels()
    {
        InputLevelFraction = inputLevel.Fraction;
        OutputLevelFraction = outputLevel.Fraction;
        InputLevelText = FormatDb(inputLevel.Db);
        OutputLevelText = FormatDb(outputLevel.Db);
    }

    private void ShowError(string message)
    {
        HasError = true;
        Status = message;
    }

    private void Save(AudioSettings audio)
    {
        // Reload first: the effect section is saved by another screen.
        settings = store.Load() with { Audio = audio };
        store.Save(settings);
    }

    private static string FormatBuffer(int samples, double sampleRate) =>
        Lang.F(Ui.AudioSetupVm_EchantillonsMs, samples, 1000.0 * samples / sampleRate);

    private static string FormatDb(double db) =>
        db <= LevelDisplay.FloorDb ? "–∞ dB" : string.Create(CultureInfo.CurrentCulture, $"{db:0} dB");

    private static void SelectIfPresent(IEnumerable<string> items, string? wanted, Action<string> select)
    {
        if (wanted is not null && items.Contains(wanted))
            select(wanted);
    }

    private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        target.Clear();
        foreach (var item in items)
            target.Add(item);
    }
}
