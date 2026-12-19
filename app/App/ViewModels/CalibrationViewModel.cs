using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.Core.Audio;
using GuitarTeacher.Interop;

namespace GuitarTeacher.App.ViewModels;

/// <summary>
/// Lot 5: latency calibration. The engine plays 4 count-in clicks then 16 clicks at 100 bpm; the
/// player strikes the strings (a muted strum is enough) on each click. The median delay between
/// clicks and attacks is the round trip, then compensated on every detected note.
/// "Vérifier" plays the same run with the compensation applied: the mean deviation (signed: the offset
/// left by the compensation) must stay under 20 ms (decided with the user on 2026-11-28: a player does not
/// repeat their own timing to 10 ms from one run to the next). A player's own spread of a few tens of ms is normal
/// and shown apart as "régularité": it says nothing about the compensation.
/// </summary>
public partial class CalibrationViewModel : ViewModelBase
{
    public const int CountInClicks = 4, MeasuredClicks = 16;
    public const double Interval = 0.6, Lead = 0.5, PassThreshold = 0.020;

    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private readonly ITransport transport;
    private readonly IMetronome metronome;
    private readonly AudioSetupViewModel audio;
    private readonly IEvaluator? evaluator;
    private readonly List<double> clicks = [];
    private readonly List<double> onsets = [];
    private bool verifying;

    public CalibrationViewModel(ITransport transport, IMetronome metronome, AudioSetupViewModel audio, IEvaluator? evaluator = null)
    {
        this.transport = transport;
        this.metronome = metronome;
        this.audio = audio;
        this.evaluator = evaluator;
    }

    /// <summary>
    /// The run borrows the transport from the song (true), then gives it back (false), like the
    /// recording screen: the song's notes and wait mode must not hold the transport on its first
    /// note (06/12: in wait mode the calibration never started).
    /// </summary>
    public event Action<bool>? EngineLent;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CalibrateCommand), nameof(VerifyCommand))]
    private bool isRunning;

    [ObservableProperty] private string status = "Jouer sur chaque clic, cordes étouffées : 4 clics de décompte, puis 16 clics mesurés.";
    [ObservableProperty] private string result = "";
    [ObservableProperty] private bool? passed;
    [ObservableProperty] private string clickProgress = "";

    /// <summary>Beats of a run, in song seconds: count-in then measured clicks, an accent every 4.</summary>
    public static IReadOnlyList<BeatTime> RunBeats() =>
        Enumerable.Range(0, CountInClicks + MeasuredClicks).Select(i => new BeatTime(Lead + i * Interval, i % 4 == 0)).ToList();

    [RelayCommand(CanExecute = nameof(CanStart))]
    private void Calibrate() => Start(verify: false);

    [RelayCommand(CanExecute = nameof(CanVerify))]
    private void Verify() => Start(verify: true);

    private bool CanStart() => !IsRunning;
    private bool CanVerify() => !IsRunning && audio.CalibratedLatency is not null;

    private void Start(bool verify)
    {
        if (!audio.IsOpen)
        {
            Status = "Ouvrir d'abord le périphérique audio (en haut de cet onglet).";
            return;
        }
        verifying = verify;
        clicks.Clear();
        onsets.Clear();
        Result = "";
        Passed = null;
        ClickProgress = "";

        EngineLent?.Invoke(true);
        transport.Pause();
        evaluator?.LoadExpected([]);
        evaluator?.SetWaitMode(false);
        transport.SetLoop(0, 0);
        transport.SetTempo(1.0);
        metronome.SetBeats(RunBeats());
        metronome.SetEnabled(true);
        metronome.SetGuide(false); // the song's notes would play over the clicks
        transport.Seek(0);
        transport.Play();
        IsRunning = true;
        Status = verify ? "Vérification : jouer sur chaque clic…" : "Calibration : jouer sur chaque clic…";
    }

    public void OnEngineEvent(in GtEvent e)
    {
        if (!IsRunning)
            return;
        switch (e.Type)
        {
            case GtEventType.Click:
                clicks.Add(e.TimeSeconds);
                int measured = clicks.Count - CountInClicks;
                ClickProgress = measured <= 0 ? $"décompte {clicks.Count}/{CountInClicks}" : $"clic {measured}/{MeasuredClicks}";
                break;
            case GtEventType.Onset:
                onsets.Add(e.TimeSeconds);
                break;
            case GtEventType.Position when clicks.Count == CountInClicks + MeasuredClicks
                                          && e.TimeSeconds > clicks[^1] + LatencyCalibration.WindowAfter + 0.1:
                Finish();
                break;
        }
    }

    /// <summary>Where the last runs are kept (clicks and attacks heard), to look into a calibration that fails.</summary>
    public string? RunLogDirectory { get; init; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GuitarTeacher", "calibration");

    private void SaveRun(double compensation)
    {
        if (RunLogDirectory is null)
            return;
        try
        {
            Directory.CreateDirectory(RunLogDirectory);
            var lines = new List<string> { $"# {(verifying ? "verify" : "calibrate")} compensation={compensation.ToString("0.0000", CultureInfo.InvariantCulture)}", "kind;time_s" };
            lines.AddRange(clicks.Select(c => "click;" + c.ToString("0.00000", CultureInfo.InvariantCulture)));
            lines.AddRange(onsets.Select(o => "onset;" + o.ToString("0.00000", CultureInfo.InvariantCulture)));
            File.WriteAllLines(Path.Combine(RunLogDirectory, $"{DateTime.Now:yyyyMMdd-HHmmss}-{(verifying ? "verify" : "calibrate")}.csv"), lines);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A diagnostic only: never block the calibration.
        }
    }

    private void Finish()
    {
        transport.Pause();
        metronome.SetEnabled(false);
        IsRunning = false;
        EngineLent?.Invoke(false); // the song takes its notes, wait mode and loop back
        ClickProgress = "";

        double compensation = verifying ? audio.CalibratedLatency ?? 0 : 0;
        var run = LatencyCalibration.Analyse(clicks.Skip(CountInClicks).ToList(), onsets, compensation);
        SaveRun(compensation);
        if (run.Matched < MeasuredClicks / 2)
        {
            Status = $"Trop peu d'attaques entendues ({run.Matched}/{MeasuredClicks}) : vérifier le niveau de la guitare et recommencer.";
            Passed = false;
            return;
        }

        string matched = $"{run.Matched}/{MeasuredClicks} clics joués";
        if (!verifying)
        {
            audio.SaveLatency(run.Median!.Value);
            VerifyCommand.NotifyCanExecuteChanged();
            Status = "Calibration terminée. Lancer « Vérifier » pour contrôler.";
            Result = string.Create(French,
                $"Latence mesurée : {run.Median * 1000:0} ms · régularité ±{run.MeanAbsoluteDeviation * 1000:0} ms · {matched}");
            Passed = null;
        }
        else
        {
            double mean = run.MeanDelay!.Value;
            Passed = Math.Abs(mean) < PassThreshold;
            Status = Passed == true ? "Vérification réussie." : "Écart trop grand : recalibrer, en jouant bien sur les clics.";
            Result = string.Create(French,
                $"Écart moyen après compensation : {mean * 1000:+0.0;-0.0;0.0} ms (objectif < {PassThreshold * 1000:0} ms) · régularité ±{run.MeanAbsoluteDeviation * 1000:0} ms · {matched}");
        }
    }
}
