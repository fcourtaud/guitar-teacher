using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.Core.Recording;
using GuitarTeacher.Interop;

namespace GuitarTeacher.App.ViewModels;

/// <summary>
/// Lot 11: play to the metronome, and the app writes the tablature of what it heard, to correct in
/// the editor. The raw guitar is recorded (a WAV kept next to the draft), placed on the beats
/// through the engine's anchor, transcribed (single notes and chords), snapped to the grid and
/// written as alphaTex.
/// </summary>
public partial class RecordViewModel : ViewModelBase
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");
    public const double MaxSeconds = 600;

    private readonly IAudioEngine? engine;
    private readonly ITransport? transport;
    private readonly IMetronome? metronome;
    private readonly IEvaluator? evaluator;
    private readonly Func<bool> isAudioOpen;
    private readonly Func<double> latency;
    private readonly Func<string, Task<IReadOnlyList<TranscribedNote>>> transcribe;
    private string? wavPath;
    private double sampleRate = 48000;
    private DateTime startedAt;

    public RecordViewModel(IAudioEngine? engine = null, ITransport? transport = null, IMetronome? metronome = null,
                           IEvaluator? evaluator = null, Func<bool>? isAudioOpen = null, Func<double>? latency = null,
                           string? draftDirectory = null, Func<string, Task<IReadOnlyList<TranscribedNote>>>? transcribe = null)
    {
        this.engine = engine;
        this.transport = transport;
        this.metronome = metronome;
        this.evaluator = evaluator;
        this.isAudioOpen = isAudioOpen ?? (() => false);
        this.latency = latency ?? (() => 0.0);
        this.transcribe = transcribe ?? (path => Task.Run(() => engine?.TranscribeWav(path) ?? []));
        DraftDirectory = draftDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GuitarTeacher", "partitions");
        selectedTimeSignature = TimeSignatures[0];
        selectedGrid = Grids[0];
        RebuildBeats();
    }

    // --- Lot 19: the screen redrawn from the mockup --------------------------------------------------

    /// <summary>Tempo step of the − and + buttons, in beats per minute.</summary>
    public const int TempoStep = 4;

    public const int MinTempo = 30, MaxTempo = 300;

    /// <summary>A beat of the bar, lit while it is played.</summary>
    public sealed partial class BeatLight(int number) : ObservableObject
    {
        public int Number { get; } = number;
        [ObservableProperty] private bool isCurrent;
    }

    /// <summary>The beats of the bar (lit one by one during a take).</summary>
    public ObservableCollection<BeatLight> Beats { get; } = [];

    /// <summary>The draft of the last take, to open it again in the editor.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenDraftCommand))]
    private string? lastDraftPath;

    /// <summary>The headline next to the record button.</summary>
    public string Headline => IsRecording ? "Prise en cours" : IsTranscribing ? "L'appli écoute ta prise…" : "Prêt à enregistrer";

    public string HeadlineNote => IsRecording
        ? (MetronomeOn ? "Le métronome bat au casque. Arrête quand tu veux." : "Joue, puis arrête quand tu veux.")
        : IsTranscribing ? "Les notes sont placées sur la grille choisie."
        : "Une mesure de décompte, puis joue.";

    [RelayCommand]
    private void Slower() => Tempo = Math.Max(MinTempo, Tempo - TempoStep);

    [RelayCommand]
    private void Faster() => Tempo = Math.Min(MaxTempo, Tempo + TempoStep);

    private bool HasDraft() => LastDraftPath is not null && IsIdle;

    /// <summary>Opens the last draft in the editor again.</summary>
    [RelayCommand(CanExecute = nameof(HasDraft))]
    private void OpenDraft()
    {
        if (LastDraftPath is { } path)
            DraftReady?.Invoke(path);
    }

    partial void OnSelectedTimeSignatureChanged(Choice<(int Beats, int Unit)> value) => RebuildBeats();

    partial void OnMetronomeOnChanged(bool value) => OnPropertyChanged(nameof(HeadlineNote));

    partial void OnIsRecordingChanged(bool value) => OnTakeChanged();

    partial void OnIsTranscribingChanged(bool value) => OnTakeChanged();

    private void OnTakeChanged()
    {
        OnPropertyChanged(nameof(Headline));
        OnPropertyChanged(nameof(HeadlineNote));
        OpenDraftCommand.NotifyCanExecuteChanged();
        if (!IsRecording)
            LightBeat(0);
    }

    private void RebuildBeats()
    {
        Beats.Clear();
        for (int i = 1; i <= SelectedTimeSignature.Value.Beats; i++)
            Beats.Add(new BeatLight(i));
    }

    private void LightBeat(int beat)
    {
        foreach (var b in Beats)
            b.IsCurrent = b.Number == beat;
    }

    public string DraftDirectory { get; }

    public IReadOnlyList<Choice<(int Beats, int Unit)>> TimeSignatures { get; } =
    [
        new((4, 4), "4/4"), new((3, 4), "3/4"), new((2, 4), "2/4"), new((6, 8), "6/8"), new((12, 8), "12/8"),
    ];

    public IReadOnlyList<Choice<int>> Grids { get; } =
    [
        new(4, "Doubles croches"), new(2, "Croches"), new(1, "Noires"),
    ];

    /// <summary>Raised with true when recording takes the transport, false when it gives it back.</summary>
    public event Action<bool>? EngineLent;

    /// <summary>Raised with the written .tex when the draft is ready to correct.</summary>
    public event Action<string>? DraftReady;

    [ObservableProperty] private int tempo = 80;
    [ObservableProperty] private Choice<(int Beats, int Unit)> selectedTimeSignature;
    [ObservableProperty] private Choice<int> selectedGrid;
    [ObservableProperty] private string title = "";
    [ObservableProperty] private bool metronomeOn = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RecordWord), nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(RecordCommand))]
    private bool isRecording;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(RecordCommand))]
    private bool isTranscribing;

    [ObservableProperty] private string counter = "";
    [ObservableProperty] private string counterDetail = "";
    [ObservableProperty] private string status = "Régler le tempo et la mesure, puis « Enregistrer » : une mesure de décompte, et c'est parti.";
    [ObservableProperty] private bool hasError;

    public string RecordWord => IsRecording ? "Arrêter" : "Enregistrer";
    public bool IsIdle => !IsRecording && !IsTranscribing;

    private double BeatSeconds => 60.0 / Math.Clamp(Tempo, 30, 300) * 4.0 / SelectedTimeSignature.Value.Unit;
    private double BarSeconds => BeatSeconds * SelectedTimeSignature.Value.Beats;

    private bool CanRecord() => !IsTranscribing;

    [RelayCommand(CanExecute = nameof(CanRecord))]
    private async Task Record()
    {
        if (IsRecording)
            await StopAsync();
        else
            Start();
    }

    private void Start()
    {
        if (engine is null || transport is null || !isAudioOpen())
        {
            SetStatus("Ouvrir d'abord un périphérique audio (écran « Audio »).", error: true);
            return;
        }
        if (engine.GetAudioState().Recording)
        {
            SetStatus("Un enregistrement est déjà en cours (écran « Audio ») : l'arrêter d'abord.", error: true);
            return;
        }
        EngineLent?.Invoke(true);
        // The transport becomes a plain metronome: no song, no wait, no loop, no guide.
        transport.Pause();
        transport.SetLoop(0, 0);
        transport.SetTempo(1.0);
        evaluator?.LoadExpected([]);
        evaluator?.SetWaitMode(false);
        metronome?.SetGuide(false);
        var beats = new List<BeatTime>();
        int perBar = SelectedTimeSignature.Value.Beats;
        for (int i = -perBar; i * BeatSeconds < MaxSeconds + BarSeconds; i++)
            beats.Add(new BeatTime(i * BeatSeconds, ((i % perBar) + perBar) % perBar == 0));
        metronome?.SetBeats(beats);
        metronome?.SetEnabled(MetronomeOn);

        Directory.CreateDirectory(DraftDirectory);
        wavPath = Path.Combine(DraftDirectory, $"enregistrement-{DateTime.Now:yyyyMMdd-HHmmss}.wav");
        try
        {
            sampleRate = engine.GetAudioState().SampleRate is > 0 and var rate ? rate : 48000;
            engine.StartRecording(wavPath, MaxSeconds);
        }
        catch (EngineException ex)
        {
            EngineLent?.Invoke(false);
            SetStatus($"Enregistrement impossible : {ex.Message}", error: true);
            return;
        }
        // Recording runs before the song starts: the engine anchors it on the first block played.
        transport.Seek(-BarSeconds);
        transport.Play();
        startedAt = DateTime.Now;
        IsRecording = true;
        SetStatus("Enregistrement : jouer après le décompte. « Arrêter » à la fin.");
    }

    private async Task StopAsync()
    {
        if (engine is null || transport is null || wavPath is null)
            return;
        transport.Pause();
        metronome?.SetEnabled(false);
        IsRecording = false;
        Counter = "";
        CounterDetail = "";
        RecordAnchor? anchor;
        try
        {
            engine.StopRecording();
            anchor = engine.GetRecordAnchor();
        }
        catch (EngineException ex)
        {
            EngineLent?.Invoke(false);
            SetStatus($"Enregistrement perdu : {ex.Message}", error: true);
            return;
        }
        EngineLent?.Invoke(false);
        if (anchor is not { } a)
        {
            SetStatus("Le métronome n'a pas démarré pendant l'enregistrement : rien à placer sur les temps.", error: true);
            return;
        }

        IsTranscribing = true;
        SetStatus("Écoute de l'enregistrement…");
        try
        {
            var notes = await transcribe(wavPath);
            var heard = RecordingTimeline.ToBeats(
                notes.Select(n => new RecordingTimeline.Note(n.TimeSeconds, n.DurationSeconds, n.Midi)),
                sampleRate, a.Sample, a.PositionSeconds, a.TempoRatio, latency(), Tempo);
            var (beatsPerBar, unit) = SelectedTimeSignature.Value;
            string name = string.IsNullOrWhiteSpace(Title)
                ? string.Create(French, $"Enregistrement du {startedAt:dd/MM HH:mm}")
                : Title.Trim();
            var draft = TabWriter.Write(heard, new TabWriterOptions
            {
                Title = name, Tempo = Tempo, BeatsPerBar = beatsPerBar, BeatUnit = unit, StepsPerQuarter = SelectedGrid.Value,
            });
            string texPath = Path.ChangeExtension(wavPath, ".tex");
            await File.WriteAllTextAsync(texPath, draft.AlphaTex);

            string changes = (draft.TransposedNotes, draft.DroppedNotes) switch
            {
                (0, 0) => "",
                (var t, 0) => $" {t} note(s) trop grave(s) ou aiguë(s) déplacée(s) d'une octave.",
                (0, var d) => $" {d} note(s) sans place sur le manche retirée(s).",
                var (t, d) => $" {t} note(s) déplacée(s) d'une octave, {d} retirée(s).",
            };
            SetStatus(draft.EventCount == 0
                ? "Aucune note reconnue dans l'enregistrement. La guitare était-elle audible (vumètre de l'écran « Audio ») ?"
                : $"{draft.EventCount} notes ou accords sur {draft.BarCount} mesure(s), ouverts dans l'éditeur pour les corriger.{changes}",
                error: draft.EventCount == 0);
            if (draft.EventCount > 0)
            {
                LastDraftPath = texPath;
                DraftReady?.Invoke(texPath);
            }
        }
        catch (Exception ex) when (ex is EngineException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            SetStatus($"Transcription impossible : {ex.Message}", error: true);
        }
        finally
        {
            IsTranscribing = false;
        }
    }

    /// <summary>Count-in and bar counter while recording.</summary>
    public void OnEngineEvent(in GtEvent e)
    {
        if (!IsRecording || e.Type != GtEventType.Position)
            return;
        double position = e.PositionSeconds;
        int perBar = SelectedTimeSignature.Value.Beats;
        int beatIndex = (int)Math.Floor(position / BeatSeconds + 1e-6);
        LightBeat(((beatIndex % perBar) + perBar) % perBar + 1);
        if (position < 0)
        {
            Counter = (-beatIndex).ToString(French);
            CounterDetail = "Décompte";
            return;
        }
        int bar = beatIndex / perBar + 1;
        Counter = string.Create(French, $"{bar}.{beatIndex % perBar + 1}");
        CounterDetail = string.Create(French, $"mesure {bar}, temps {beatIndex % perBar + 1} · {DateTime.Now - startedAt:m\\:ss}");
    }

    /// <summary>The device closed: a recording in progress is lost with it.</summary>
    public void OnAudioClosed()
    {
        if (!IsRecording)
            return;
        IsRecording = false;
        EngineLent?.Invoke(false);
        SetStatus("Enregistrement perdu : le périphérique audio a été fermé.", error: true);
    }

    private void SetStatus(string message, bool error = false)
    {
        Status = message;
        HasError = error;
    }
}
