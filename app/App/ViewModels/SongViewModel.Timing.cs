using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.Evaluation;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.App.ViewModels;

/// <summary>
/// Lot 29: the song screen says when the open interface was never calibrated, or when every note comes
/// late by the same delay, and leads to the calibration. Never while the song runs: the score must not move.
/// </summary>
public partial class SongViewModel
{
    private readonly TimingDrift drift = new();
    private AudioSetupViewModel? audio;
    private bool timingNoticeDismissed;

    /// <summary>The audio screen: recording a take while playing, and listening to it again. Null without the engine.</summary>
    public AudioSetupViewModel? Audio
    {
        get => audio;
        set
        {
            if (audio is not null)
                audio.PropertyChanged -= OnAudioChanged;
            audio = value;
            if (audio is not null)
                audio.PropertyChanged += OnAudioChanged;
            OnPropertyChanged();
            RefreshTimingNotice();
        }
    }

    /// <summary>The constant delay found while playing (ms); kept until calibrated or dismissed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TimingNotice), nameof(ShowTimingNotice))]
    private double? constantDelayMs;

    public string TimingNotice =>
        ConstantDelayMs is { } delay ? Lang.F(Ui.SongVm_RetardConstant, delay)
        : Audio?.NeedsCalibration == true ? Ui.SongVm_PasEncoreCale
        : "";

    /// <summary>After the tuning check, which uses the same place.</summary>
    public bool ShowTimingNotice => !timingNoticeDismissed && !IsPlaying && !IsCheckingTuning && TimingNotice.Length > 0;

    /// <summary>Raised to open the audio screen on its calibration.</summary>
    public event Action? CalibrationRequested;

    [RelayCommand]
    private void OpenCalibration()
    {
        if (IsPlaying)
            transport?.Pause();
        CalibrationRequested?.Invoke();
    }

    [RelayCommand]
    private void DismissTimingNotice()
    {
        timingNoticeDismissed = true;
        RefreshTimingNotice();
    }

    partial void OnIsCheckingTuningChanged(bool value) => RefreshTimingNotice();

    private void OnAudioChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AudioSetupViewModel.AppliedLatency))
        {
            // Another latency (calibrated, or another device): what was measured no longer holds.
            drift.Clear();
            ConstantDelayMs = null;
            timingNoticeDismissed = false;
            RefreshTimingNotice();
        }
        else if (e.PropertyName == nameof(AudioSetupViewModel.NeedsCalibration))
            RefreshTimingNotice();
    }

    private void RefreshTimingNotice()
    {
        OnPropertyChanged(nameof(TimingNotice));
        OnPropertyChanged(nameof(ShowTimingNotice));
    }

    /// <summary>In wait mode the song waits for the player: the offsets are always 0 and say nothing.</summary>
    private void WatchDelay(NoteResult result)
    {
        if (WaitMode)
            return;
        drift.Add(result.Kind, result.OffsetMs);
        if (drift.ConstantDelayMs is { } delay)
            ConstantDelayMs = delay;
    }
}
