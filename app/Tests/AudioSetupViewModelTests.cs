using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Settings;
using GuitarTeacher.Interop;

namespace GuitarTeacher.Tests;

public sealed class AudioSetupViewModelTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "gt-tests-" + Guid.NewGuid().ToString("N"));
    private readonly FakeAudioEngine engine = new();
    private SettingsStore Store => new(Path.Combine(dir, "settings.json"));

    public void Dispose()
    {
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }

    [Fact]
    public void Start_WithoutSavedChoice_ListsDevicesButOpensNothing()
    {
        var vm = new AudioSetupViewModel(engine, Store);
        vm.Start();

        Assert.Equal(2, vm.DeviceTypes.Count);
        Assert.Null(engine.Opened);
        Assert.False(vm.IsOpen);
    }

    [Fact]
    public void Start_ReopensTheSavedChoice()
    {
        Store.Save(new AppSettings
        {
            Audio = new AudioSettings
            {
                DeviceType = "Windows Audio (Exclusive Mode)", InputDevice = "Rocksmith", OutputDevice = "Realtek",
                InputChannel = 0, SampleRate = 48000, BufferSize = 480,
            },
        });

        var vm = new AudioSetupViewModel(engine, Store);
        vm.Start();

        Assert.Equal(("Windows Audio (Exclusive Mode)", "Rocksmith", "Realtek", 0, 48000, 480), engine.Opened);
        Assert.True(vm.IsOpen);
        Assert.Contains("ms", vm.LatencyText);
    }

    [Fact]
    public async Task StartAsync_ScansInTheBackground_ThenReopensTheSavedChoice()
    {
        Store.Save(new AppSettings
        {
            Audio = new AudioSettings
            {
                DeviceType = "ASIO", InputDevice = "Other ASIO", OutputDevice = "Other ASIO",
                InputChannel = 1, SampleRate = 48000, BufferSize = 128,
            },
        });
        using var gate = new ManualResetEventSlim(false);
        engine.ListGate = gate;
        var vm = new AudioSetupViewModel(engine, Store);

        var start = vm.StartAsync();

        // The caller (the window being shown) is not held by the scan.
        Assert.False(start.IsCompleted);
        Assert.Equal("Recherche des périphériques audio…", vm.DeviceSummary);
        gate.Set();
        await start;
        Assert.Equal(("ASIO", "Other ASIO", "Other ASIO", 1, 48000, 128), engine.Opened);
        Assert.True(vm.IsOpen);
        Assert.Equal(2, vm.DeviceTypes.Count);
    }

    [Fact]
    public void Asio_OutputFollowsInput()
    {
        var vm = new AudioSetupViewModel(engine, Store);
        vm.Start();
        vm.SelectedType = vm.DeviceTypes.Single(t => t.Type == "ASIO");

        Assert.False(vm.OutputSelectable);
        vm.SelectedInput = "Other ASIO";
        Assert.Equal("Other ASIO", vm.SelectedOutput);
    }

    [Fact]
    public void Apply_SavesWhatTheDeviceActuallyUses()
    {
        var vm = new AudioSetupViewModel(engine, Store);
        vm.Start();
        vm.SelectedType = vm.DeviceTypes.Single(t => t.Type == "ASIO");
        vm.ApplyCommand.Execute(null);

        var saved = Store.Load().Audio;
        Assert.Equal("ASIO", saved.DeviceType);
        Assert.Equal("ASIO4ALL v2", saved.InputDevice);
        Assert.Equal(44100, saved.SampleRate); // the fake device's real rate, not "default"
        Assert.Equal(256, saved.BufferSize);
        Assert.Equal(2, vm.InputChannels.Count);
    }

    [Fact]
    public void DriverPanel_IsOnlyOfferedForAnOpenAsioDevice()
    {
        var vm = new AudioSetupViewModel(engine, Store);
        vm.Start();
        vm.SelectedType = vm.DeviceTypes.Single(t => t.Type == "ASIO");
        Assert.False(vm.ShowDriverPanelCommand.CanExecute(null));

        vm.ApplyCommand.Execute(null);
        Assert.True(vm.ShowDriverPanelCommand.CanExecute(null));
        vm.ShowDriverPanelCommand.Execute(null);
        Assert.Equal(1, engine.PanelShown);
    }

    [Fact]
    public void PeriodicRefresh_KeepsTheChoiceBeingMade()
    {
        var vm = new AudioSetupViewModel(engine, Store);
        vm.Start();
        vm.SelectedType = vm.DeviceTypes.Single(t => t.Type == "ASIO");
        vm.ApplyCommand.Execute(null);
        Assert.Equal(256, vm.SelectedBufferSize!.Value);

        // The user picks a smaller buffer; level events keep coming before "Appliquer".
        vm.SelectedBufferSize = vm.BufferSizes.Single(b => b.Value == 128);
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Level, TimeSeconds = 5 });
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Level, TimeSeconds = 9 });
        Assert.Equal(128, vm.SelectedBufferSize!.Value);

        vm.ApplyCommand.Execute(null);
        Assert.Equal(128, engine.Opened!.Value.Item6);
        Assert.Equal(128, vm.SelectedBufferSize!.Value);
    }

    [Fact]
    public void SampleRateMismatch_IsExplainedInFrench()
    {
        engine.OpenError = "The input and output devices don't share a common sample rate!";
        var vm = new AudioSetupViewModel(engine, Store);
        vm.Start();
        vm.ApplyCommand.Execute(null);

        Assert.Contains("48 000 Hz", vm.Status);
    }

    [Fact]
    public void DriverPanel_FollowsTheTypeWhileOpen()
    {
        var vm = new AudioSetupViewModel(engine, Store);
        vm.Start();
        vm.ApplyCommand.Execute(null); // opens the first type (not ASIO)
        Assert.False(vm.ShowDriverPanelCommand.CanExecute(null));

        vm.SelectedType = vm.DeviceTypes.Single(t => t.Type == "ASIO");
        Assert.True(vm.ShowDriverPanelCommand.CanExecute(null));
    }

    [Fact]
    public void Recording_StartsAndStopsIntoTheRecordingFolder()
    {
        var vm = new AudioSetupViewModel(engine, Store) { RecordingDirectory = Path.Combine(dir, "rec") };
        vm.Start();
        Assert.False(vm.ToggleRecordingCommand.CanExecute(null)); // no device yet

        vm.ApplyCommand.Execute(null);
        vm.ToggleRecordingCommand.Execute(null);
        Assert.True(vm.IsRecording);
        Assert.Equal("Arrêter l'enregistrement", vm.RecordButtonText);
        Assert.StartsWith(Path.Combine(dir, "rec", "guitare-"), engine.Recording);
        Assert.EndsWith(".wav", engine.Recording);

        vm.ToggleRecordingCommand.Execute(null);
        Assert.False(vm.IsRecording);
        Assert.Null(engine.Recording);
        Assert.Contains("12,5 s", vm.RecordingText);
    }

    [Fact]
    public void LastTake_IsPlayedBackAsTheGuitar_AndStopsOnTheSecondPress()
    {
        var vm = new AudioSetupViewModel(engine, Store) { RecordingDirectory = Path.Combine(dir, "rec") };
        vm.Start();
        vm.ApplyCommand.Execute(null);
        vm.ToggleRecordingCommand.Execute(null);
        Assert.False(vm.ReplayLastRecordingCommand.CanExecute(null)); // not while recording
        vm.ToggleRecordingCommand.Execute(null);
        Directory.CreateDirectory(Path.Combine(dir, "rec"));
        File.WriteAllText(vm.LastRecordingPath!, "take"); // the engine writes it

        vm.ReplayLastRecordingCommand.Execute(null);
        Assert.Equal(vm.LastRecordingPath, engine.Simulated);
        Assert.True(vm.IsSimulating);
        Assert.StartsWith("Réécoute : guitare-", vm.SimulationText);

        vm.ReplayLastRecordingCommand.Execute(null);
        Assert.Null(engine.Simulated);
        Assert.False(vm.IsSimulating);
    }

    [Fact]
    public void Recording_IsLostWhenTheDeviceCloses()
    {
        var vm = new AudioSetupViewModel(engine, Store) { RecordingDirectory = Path.Combine(dir, "rec") };
        vm.Start();
        vm.ApplyCommand.Execute(null);
        vm.ToggleRecordingCommand.Execute(null);

        vm.CloseCommand.Execute(null);
        Assert.False(vm.IsRecording);
        Assert.Contains("perdu", vm.RecordingText);
    }

    [Fact]
    public void Apply_ShowsTheEngineError()
    {
        engine.OpenError = "Device busy";
        var vm = new AudioSetupViewModel(engine, Store);
        vm.Start();
        vm.ApplyCommand.Execute(null);

        Assert.True(vm.HasError);
        Assert.Contains("Device busy", vm.Status);
        Assert.False(vm.IsOpen);
    }

    [Fact]
    public void LevelEvents_MoveTheMeters()
    {
        var vm = new AudioSetupViewModel(engine, Store);
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Level, InputPeak = 1.0f, OutputPeak = 0.1f });

        Assert.Equal(1.0, vm.InputLevelFraction, precision: 6);
        Assert.Equal("-20 dB", vm.OutputLevelText.Replace('−', '-'));
    }

    [Fact]
    public void GainAdvice_HoldsTheLoudestAttackOfTheLastSeconds()
    {
        Store.Save(new AppSettings
        {
            Audio = new AudioSettings
            {
                DeviceType = "Windows Audio (Exclusive Mode)", InputDevice = "Rocksmith", OutputDevice = "Realtek",
                InputChannel = 0, SampleRate = 48000, BufferSize = 480,
            },
        });
        var vm = new AudioSetupViewModel(engine, Store);
        Assert.Equal("Ouvre l'interface audio pour voir le niveau de la guitare.", vm.GainAdvice);
        vm.Start();
        Assert.StartsWith("Pas de son de la guitare", vm.GainAdvice);
        Assert.True(vm.NeedsCalibration);
        Assert.Contains("Pas encore calé avec cette interface", vm.CalibrationWarning);

        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Level, InputPeak = 0.355f, TimeSeconds = 1 }); // −9 dB
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Level, InputPeak = 0.01f, TimeSeconds = 2 });
        Assert.Equal(-9, vm.PeakDb!.Value, precision: 0);
        Assert.Equal("Bon niveau : tes attaques montent à −9 dB.", vm.GainAdvice);
        Assert.Equal(85, vm.PeakPercent, precision: 0);

        // Past the hold, the quiet playing is what counts.
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Level, InputPeak = 0.01f, TimeSeconds = 1 + AudioSetupViewModel.PeakHoldSeconds + 0.5 });
        Assert.Equal("Niveau faible : tes attaques montent à −40 dB. Monte le gain de l'interface.", vm.GainAdvice);

        vm.SaveLatency(0.012);
        Assert.False(vm.NeedsCalibration);
        vm.CloseCommand.Execute(null);
        Assert.Null(vm.PeakDb);
        Assert.Equal("Audio fermée", vm.HeaderStatus);
    }

    [Theory]
    [InlineData(-55.0, "Pas de son de la guitare")]
    [InlineData(-35.0, "Niveau faible : tes attaques montent à −35 dB")]
    [InlineData(-6.0, "Bon niveau : tes attaques montent à −6 dB")]
    [InlineData(-3.0, "Un peu fort : tes attaques montent à −3 dB")]
    [InlineData(0.0, "Trop fort : ça sature (0 dB)")]
    public void GainAdvice_FromTheLoudestAttack(double db, string start) =>
        Assert.StartsWith(start, AudioSetupViewModel.AdviseGain(db));

    [Fact]
    public void SoundPath_NamesTheInputTheEffectAndTheOutput()
    {
        var vm = new AudioSetupViewModel(engine, Store);
        Assert.Equal("Pas d'effet", vm.ChainEffect);
        Assert.Equal("audio fermé", vm.ChainInputNote);
        vm.Start();
        vm.SelectedInput = vm.Inputs[0];
        Assert.Equal(vm.Inputs[0], vm.ChainInput);
        vm.Monitoring = false;
        Assert.Equal("écoute au casque coupée", vm.ChainEffectNote);
    }

    [Fact]
    public void Monitoring_IsSentToTheEngineAndRemembered()
    {
        var vm = new AudioSetupViewModel(engine, Store);
        vm.Monitoring = false;

        Assert.False(engine.Monitoring);
        Assert.False(Store.Load().Audio.Monitoring);
    }

    [Fact]
    public void Latency_IsRememberedPerConfigurationAndApplied()
    {
        var vm = new AudioSetupViewModel(engine, Store);
        vm.Start();
        vm.ApplyCommand.Execute(null);
        Assert.Null(vm.CalibratedLatency);
        // Lot 29: not calibrated, the round trip announced by the driver is taken off (8 + 9 ms).
        Assert.True(vm.NeedsCalibration);
        Assert.Equal(0.017, engine.Latency, precision: 6);

        vm.SaveLatency(0.0423);
        Assert.Equal(0.0423, vm.CalibratedLatency!.Value, precision: 6);
        Assert.Equal(0.0423, engine.Latency, precision: 6);

        // Reopened later: the calibration comes back with the same configuration.
        var again = new AudioSetupViewModel(engine, Store);
        again.Start();
        again.ApplyCommand.Execute(null);
        Assert.Equal(0.0423, again.CalibratedLatency!.Value, precision: 6);
    }

    [Fact]
    public void BufferChangedInTheDriverPanel_TakesTheLatencyOfThatBuffer()
    {
        var vm = new AudioSetupViewModel(engine, Store);
        vm.Start();
        vm.ApplyCommand.Execute(null);
        vm.SaveLatency(0.050);

        var o = engine.Opened!.Value;
        engine.Opened = (o.Item1, o.Item2, o.Item3, o.Item4, o.Item5, 128);
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Level, TimeSeconds = 10 });
        Assert.True(vm.NeedsCalibration);
        Assert.Equal(0.017, engine.Latency, precision: 6);

        engine.Opened = o;
        vm.OnEngineEvent(new GtEvent { Type = GtEventType.Level, TimeSeconds = 20 });
        Assert.Equal(0.050, engine.Latency, precision: 6);
    }

    [Fact]
    public void UnlikelyDriverLatency_IsIgnored()
    {
        engine.InputLatencyMs = 4000;
        var vm = new AudioSetupViewModel(engine, Store);
        vm.Start();
        vm.ApplyCommand.Execute(null);
        Assert.Equal(0, engine.Latency);
    }

    internal sealed class FakeAudioEngine : IAudioEngine
    {
        public (string, string, string, int, int, int)? Opened;
        public string? OpenError;
        public bool Monitoring = true;

        /// <summary>When set, the scan waits for it (a driver slow to answer).</summary>
        public ManualResetEventSlim? ListGate;

        public IReadOnlyList<DeviceTypeInfo> ListDevices()
        {
            ListGate?.Wait();
            return Devices;
        }

        private static readonly IReadOnlyList<DeviceTypeInfo> Devices =
        [
            new("Windows Audio (Exclusive Mode)", true, ["Rocksmith", "Micro"], ["Realtek", "Casque USB"]),
            new("ASIO", false, ["ASIO4ALL v2", "Other ASIO"], ["ASIO4ALL v2", "Other ASIO"]),
        ];

        public void OpenAudio(string type, string input, string output, int inputChannel, int sampleRate, int bufferSize)
        {
            if (OpenError is not null)
                throw new EngineException(OpenError);
            Opened = (type, input, output, inputChannel, sampleRate, bufferSize);
        }

        public void CloseAudio() => Opened = null;

        public AudioState GetAudioState() => Opened is not { } o
            ? new AudioState()
            : new AudioState
            {
                Open = true, Type = o.Item1, Input = o.Item2, Output = o.Item3, InputChannel = o.Item4,
                InputChannels = ["In 1", "In 2"],
                SampleRate = o.Item5 > 0 ? o.Item5 : 44100, BufferSize = o.Item6 > 0 ? o.Item6 : 256,
                SampleRates = [44100, 48000], BufferSizes = [128, 256, 480],
                InputLatencyMs = InputLatencyMs, OutputLatencyMs = 9, BufferMs = 5,
            };

        public void SetMonitoring(bool on) => Monitoring = on;

        public int PanelShown;

        public void ShowDriverPanel() => PanelShown++;

        public string? Simulated;

        public void SimulateInput(string? wavPath) => Simulated = wavPath;

        public string? Recording;
        public double RecordedSeconds = 12.5;

        public void StartRecording(string wavPath, double maxSeconds)
        {
            if (Opened is null)
                throw new EngineException("Open an audio device first");
            Recording = wavPath;
        }

        public double StopRecording()
        {
            Recording = null;
            return RecordedSeconds;
        }

        public double Latency;
        public double InputLatencyMs = 8;

        public void SetLatencyCompensation(double seconds) => Latency = seconds;
    }
}
