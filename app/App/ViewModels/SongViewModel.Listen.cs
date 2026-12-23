using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.App.Services;
using GuitarTeacher.Core.Audio;
using GuitarTeacher.Interop;
using GuitarTeacher.App.Resources;

namespace GuitarTeacher.App.ViewModels;

/// <summary>
/// Lot 26: « Écouter le morceau » (the song as it must be played, at the working tempo only), the Space
/// key, « Revenir au début » with its question about the statistics, and keeping the computer awake
/// while a song runs.
/// </summary>
public partial class SongViewModel
{
    // --- Écouter le morceau ------------------------------------------------------------------------

    /// <summary>
    /// The engine plays the song from the current point to its end, as it must be played: no wait mode,
    /// no loop, no evaluation, nothing recorded; only the working tempo counts, and the metronome if asked.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ListenButtonText))]
    private bool isListening;

    /// <summary>« avec métronome » next to « Écouter », kept between sessions.</summary>
    [ObservableProperty] private bool listenWithMetronome;

    public string ListenButtonText => IsListening ? Ui.Listen_Arreter : Ui.Listen_Ecouter;

    /// <summary>Where the listening started: the cursor goes back there when it ends.</summary>
    private double listenStart;

    /// <summary>The accompaniment's volume, or a usual one when it is at 0 (listening must be heard).</summary>
    private int ListeningVolume => GuideVolume > 0 ? GuideVolume : AccompanimentVolume.Default;

    [RelayCommand]
    private void ToggleListen()
    {
        if (IsListening)
            StopListening();
        else
            StartListening();
    }

    private void StartListening()
    {
        if (Song is not { } song || transport is null || EngineLent || IsAskingRestart)
            return;
        if (!isAudioOpen())
        {
            Error = Ui.SongVm_OuvrirAbordPeripheriqueAudioOnglet;
            return;
        }
        Error = null;
        if (IsPlaying)
            transport.Pause();
        // Listening is a break from playing: the session so far is saved (as a rewind does), quietly.
        EndSession();
        Report = null;
        pausedByPlayer = false;

        double start = Position;
        if (start < 0 || start >= song.DurationSeconds - 0.05)
            start = 0;
        listenStart = start;
        IsListening = true;
        evaluator?.SetWaitMode(false);
        transport.SetLoop(0, 0);
        metronome?.SetBeats(song.Beats.Select(b => new BeatTime(b.Time, b.Accent)).ToList());
        metronome?.SetEnabled(ListenWithMetronome);
        ApplyGuide();
        transport.SetTempo(Math.Clamp(TempoPercent, 40, 150) / 100.0);
        transport.Seek(start);
        transport.Play();
        UpdateKeepAwake();
    }

    /// <summary>Stops the listening: the playing settings come back and the cursor returns where it started.</summary>
    private void StopListening()
    {
        if (!IsListening)
            return;
        transport?.Pause();
        IsListening = false;
        IsPlaying = false;
        Position = listenStart;
        clock.Update(listenStart, Math.Clamp(TempoPercent, 40, 150) / 100.0, false, Host.Elapsed.TotalSeconds);
        evaluator?.SetWaitMode(WaitMode);
        metronome?.SetEnabled(MetronomeOn);
        ApplyGuide();
        ApplyLoop();
        DrainListeningVerdicts(listenStart); // lot 27: the verdicts sent before the engine obeyed are dropped
        transport?.Seek(listenStart);
        UpdateKeepAwake();
    }

    partial void OnListenWithMetronomeChanged(bool value)
    {
        if (IsListening)
            metronome?.SetEnabled(value);
        SavePractice();
    }

    // --- Space: pause and go on -----------------------------------------------------------------

    /// <summary>A session paused by the player, waiting to go on where it stopped.</summary>
    public bool IsResumable => sessionStart is not null && pausedByPlayer && !IsPlaying;

    /// <summary>
    /// The Space key on the song screen (lot 26): pauses and goes on, while playing (full screen or not)
    /// and while listening. Returns false when Space has nothing to do here (it is left to the focused control).
    /// </summary>
    public bool HandleSpace()
    {
        if (Song is null || EngineLent)
            return false;
        if (IsAskingRestart)
            return true; // the question waits for its answer
        if (IsListening)
        {
            if (IsPlaying)
                transport?.Pause();
            else
                transport?.Play();
            return true;
        }
        if (IsPlaying || IsFullScreen || sessionStart is not null) // running, or a session paused (moved or not)
        {
            if (PlayPauseCommand.CanExecute(null))
                PlayPauseCommand.Execute(null);
            return true;
        }
        return false;
    }

    // --- Revenir au début --------------------------------------------------------------------------

    /// <summary>« Revenir au début » waits for « Recommencer à zéro » or « Garder les statistiques ».</summary>
    [ObservableProperty] private bool isAskingRestart;

    /// <summary>The song was running when the question came: it starts again once answered.</summary>
    private bool restartPlays;

    /// <summary>The start of the loop to play, or of the song.</summary>
    private double RestartPoint => ActiveLoop is { } span ? span.Start : 0;

    /// <summary>
    /// Back to the start of the loop or of the song. With statistics in the session, the song pauses and
    /// the player chooses; without, it goes there at once. Running, it goes on from there, with the count-in
    /// if it is on, as if just started.
    /// </summary>
    public void RequestRestart()
    {
        if (Song is null || IsAskingRestart) // Home twice: the question already waits
            return;
        if (IsListening)
            StopListening();
        bool running = IsPlaying;
        if (Results.Judged + Results.Extras.Count == 0)
        {
            Restart(running, keepStatistics: false);
            return;
        }
        if (running)
            transport?.Pause();
        restartPlays = running;
        IsAskingRestart = true;
    }

    /// <summary>
    /// « Recommencer à zéro »: the part already played is saved in the history as a session (as a rewind
    /// or another song did before), without its report, and the counts start from zero.
    /// </summary>
    [RelayCommand]
    private void RestartFromZero()
    {
        IsAskingRestart = false;
        Restart(restartPlays, keepStatistics: false);
    }

    /// <summary>« Garder les statistiques »: back to the start, the session and its counts go on.</summary>
    [RelayCommand]
    private void RestartKeepingStatistics()
    {
        IsAskingRestart = false;
        Restart(restartPlays, keepStatistics: true);
    }

    /// <summary>Échap or « Annuler »: nothing moves; a song that was running stays paused.</summary>
    [RelayCommand]
    private void CancelRestart() => IsAskingRestart = false;

    private void Restart(bool play, bool keepStatistics)
    {
        double start = RestartPoint;
        if (!keepStatistics)
        {
            EndSession();
            Report = null; // starting again: the report would stand in the way
            ClearResults();
        }
        pausedByPlayer = false;
        Position = start;
        clock.Update(start, Math.Clamp(TempoPercent, 40, 150) / 100.0, false, Host.Elapsed.TotalSeconds);
        transport?.Seek(start);
        if (!play)
        {
            keepSessionOnStart = keepStatistics;
            return;
        }
        // Running: as if « Jouer » had just been pressed, count-in included.
        keepSessionOnStart = keepStatistics;
        StartRun(start);
    }

    // --- Keeping the computer awake ---------------------------------------------------------------

    /// <summary>Lot 26: set by the app (Windows); does nothing in tests unless replaced.</summary>
    public IKeepAwake KeepAwake { get; set; } = new NoKeepAwake();

    /// <summary>The song screen is the one shown (set by the main window).</summary>
    private bool onSongScreen = true;

    /// <summary>Leaving the song screen pauses the song (or the listening): sleep is allowed again.</summary>
    public void OnSongScreenShown(bool shown)
    {
        onSongScreen = shown;
        if (!shown)
        {
            if (IsListening)
                StopListening();
            else if (IsPlaying)
            {
                transport?.Pause();
                pausedByPlayer = true;
                IsPlaying = false;
            }
        }
        UpdateKeepAwake();
    }

    /// <summary>The app closes: sleep is allowed again (Windows would also drop it with the process).</summary>
    public void OnClosing()
    {
        if (IsListening)
            StopListening();
        KeepAwake.Set(false);
    }

    partial void OnIsPlayingChanged(bool value)
    {
        OnPropertyChanged(nameof(IsResumable));
        OnPropertyChanged(nameof(ShowTimingNotice));
        UpdateKeepAwake();
    }

    /// <summary>Awake while the song runs on its screen: played, counted in, waiting for a note, or listened to.</summary>
    private void UpdateKeepAwake() => KeepAwake.Set(IsPlaying && onSongScreen && !EngineLent);
}
