using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.Core.Editing;
using GuitarTeacher.Core.Music;
using GuitarTeacher.Core.Settings;
using GuitarTeacher.Interop;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.App.ViewModels;

/// <summary>Lot 2 screen: tuner (continuous pitch) and the notes the engine recognises.</summary>
public partial class TunerViewModel : ViewModelBase
{
    private static CultureInfo French => CultureInfo.CurrentCulture;

    /// <summary>Without a pitch for this long the display clears.</summary>
    public const double HoldSeconds = 0.4;

    /// <summary>Half the width of the needle scale, in pixels (scale: ±50 cents).</summary>
    public const double NeedleHalfWidth = 200;

    private double lastPitchTime = double.NegativeInfinity;
    private double smoothedCents;
    private readonly SettingsStore? store;
    private readonly IAudioEngine? engine;

    /// <summary>Without a store (previewer, tests) the chosen tuning is not kept.</summary>
    public TunerViewModel() : this(null) { }

    /// <summary>
    /// The chosen tuning is the guitar's: kept in the settings, and below drop D the engine searches
    /// lower pitches (for the tuner and while playing).
    /// </summary>
    public TunerViewModel(SettingsStore? store, IAudioEngine? engine = null)
    {
        this.store = store;
        this.engine = engine;
        string? saved = store?.Load().Tuner.Tuning;
        selectedTuning = Choices.FirstOrDefault(c => c.Name.Equals(saved, StringComparison.OrdinalIgnoreCase))
                         ?? (Tunings.Parse(saved) is { Count: > 0 } notes ? Choice(notes) : Choices[0]);
        RebuildStrings();
        ApplyLowestFrequency();
    }

    /// <summary>The detector's lowest pitch for a tuning: a semitone under its lowest string, 70 Hz at most.</summary>
    public static double LowestFrequency(TuningChoice tuning) => LowestFrequency(tuning.LowToHigh.Min());

    private static double LowestFrequency(int lowestMidi) => Math.Min(70.0, 440.0 * Math.Pow(2.0, (lowestMidi - 1 - 69) / 12.0));

    private IReadOnlyList<int>? songTuning;

    /// <summary>The lowest pitch the detector searches now (Hz), as last sent to the engine.</summary>
    public double CurrentLowestFrequency { get; private set; }

    /// <summary>The open song's tuning: the detector also hears its lowest string (to check it, to play it).</summary>
    public void SetSongTuning(IReadOnlyList<int>? tuning)
    {
        songTuning = tuning;
        ApplyLowestFrequency();
    }

    private void ApplyLowestFrequency()
    {
        double hz = LowestFrequency(SelectedTuning);
        if (songTuning is { Count: > 0 } song)
            hz = Math.Min(hz, LowestFrequency(song.Min()));
        CurrentLowestFrequency = hz;
        engine?.SetLowestFrequency(hz);
    }

    /// <summary>A tuning to tune to: its strings from the lowest (string 6) to string 1.</summary>
    /// <remarks><see cref="Name"/> is the key kept in the settings (« un demi-ton plus bas »); <see cref="Label"/> is in the language of the app.</remarks>
    public sealed record TuningChoice(string Name, IReadOnlyList<int> LowToHigh)
    {
        private string Shown => Tunings.Display(Name);

        public string Label => (Shown.Length > 0 ? char.ToUpperInvariant(Shown[0]) + Shown[1..] : Shown)
                             + " · " + string.Join(' ', LowToHigh.Select(m => NoteNames.Name(m).TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '-')));
    }

    /// <summary>Standard, the drop tunings and the other usual ones; a song's own tuning joins them.</summary>
    public ObservableCollection<TuningChoice> Choices { get; } =
        new(Tunings.All.Select(t => new TuningChoice(t.Name, t.Midi.Reverse().ToList())));

    /// <summary>
    /// The choice for a tuning given from string 1 (high) to the lowest, as in a score; a tuning that
    /// is none of the usual ones is added, named by its notes.
    /// </summary>
    public TuningChoice Choice(IReadOnlyList<int> highToLow)
    {
        var lowToHigh = highToLow.Reverse().ToList();
        if (Choices.FirstOrDefault(c => c.LowToHigh.SequenceEqual(lowToHigh)) is { } known)
            return known;
        var added = new TuningChoice(string.Join(' ', highToLow.Select(NoteNames.Name)), lowToHigh);
        Choices.Add(added);
        return added;
    }

    [ObservableProperty] private TuningChoice selectedTuning;

    /// <summary>When the string is away from its note in the chosen tuning: which way to turn (« Corde 6 (D2) : descendre d'un ton »).</summary>
    [ObservableProperty] private string stringHint = "";

    partial void OnSelectedTuningChanged(TuningChoice value)
    {
        RebuildStrings();
        Clear();
        ApplyLowestFrequency();
        if (store is not null)
        {
            var current = store.Load();
            store.Save(current with { Tuner = current.Tuner with { Tuning = value.Name } });
        }
    }

    private void RebuildStrings()
    {
        Strings.Clear();
        var notes = SelectedTuning.LowToHigh;
        for (int i = 0; i < notes.Count; i++)
            Strings.Add(new TunerString(NoteNames.Name(notes[i]), notes.Count - i));
    }

    [ObservableProperty] private bool hasPitch;
    [ObservableProperty] private string noteName = "—";
    [ObservableProperty] private string solfege = "";
    [ObservableProperty] private string frequencyText = "";
    [ObservableProperty] private string centsText = "";
    [ObservableProperty] private double needleOffset;
    [ObservableProperty] private bool inTune;
    [ObservableProperty] private int closestString = -1;

    /// <summary>Angle of the VU-meter needle, in degrees (one per cent); at rest on the left without a pitch.</summary>
    [ObservableProperty] private double needleAngle = NeedleRestAngle;

    public const double NeedleRestAngle = -50;

    /// <summary>The analogue VU meter (default) or the linear gauge.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowBar))]
    private bool showVuMeter = true;

    public bool ShowBar => !ShowVuMeter;

    /// <summary>The column of recognised notes (lot 19: shown by default, it can be folded).</summary>
    [ObservableProperty] private bool showNotes = true;

    /// <summary>The advice in words: « Juste, passe à la corde suivante », « Trop bas : serre doucement ».</summary>
    [ObservableProperty] private string verdict = "";

    /// <summary>Within this many cents a string is in tune.</summary>
    public const double InTuneCents = 5;

    /// <summary>Up to this many cents away the string is only « un peu » off.</summary>
    public const double SlightlyCents = 20;

    [RelayCommand]
    private void ShowVuMeterView() => ShowVuMeter = true;

    [RelayCommand]
    private void ShowBarView() => ShowVuMeter = false;

    [RelayCommand]
    private void ToggleNotes() => ShowNotes = !ShowNotes;

    /// <summary>The open strings of the chosen tuning, from the lowest; the one being played lights up.</summary>
    public ObservableCollection<TunerString> Strings { get; } = [];

    partial void OnClosestStringChanged(int value)
    {
        for (int i = 0; i < Strings.Count; i++)
            Strings[i].IsActive = i == value;
    }

    /// <summary>A recognised note: its name, its gap in cents and the full line (solfège, time).</summary>
    public sealed record RecognizedNote(string Note, string Cents, bool InTune, string Detail);

    /// <summary>How many recognised notes the column keeps.</summary>
    public const int RecentCount = 10;

    /// <summary>Last recognised notes, newest first.</summary>
    public ObservableCollection<RecognizedNote> RecentNotes { get; } = [];

    public void OnEngineEvent(in GtEvent e)
    {
        switch (e.Type)
        {
            case GtEventType.Pitch:
                ShowPitch(e);
                break;
            case GtEventType.NoteOn:
                RecentNotes.Insert(0, new RecognizedNote(NoteNames.Name(e.Midi), string.Create(French, $"{e.Cents:+0;−0;0} c"),
                    Math.Abs(e.Cents) < InTuneCents,
                    Lang.F(Ui.TunerVm_Cents, NoteNames.WithSolfege(e.Midi), e.TimeSeconds, e.Cents)));
                while (RecentNotes.Count > RecentCount)
                    RecentNotes.RemoveAt(RecentNotes.Count - 1);
                break;
            case GtEventType.Level when HasPitch && e.TimeSeconds - lastPitchTime > HoldSeconds:
                Clear();
                break;
        }
    }

    private void ShowPitch(in GtEvent e)
    {
        bool sameNote = HasPitch && NoteName == NoteNames.Name(e.Midi);
        smoothedCents = sameNote ? 0.6 * smoothedCents + 0.4 * e.Cents : e.Cents;
        lastPitchTime = e.TimeSeconds;

        HasPitch = true;
        NoteName = NoteNames.Name(e.Midi);
        Solfege = NoteNames.Solfege(e.Midi);
        FrequencyText = string.Create(French, $"{e.FrequencyHz:0.0} Hz");
        CentsText = string.Create(French, $"{smoothedCents:+0;-0;0} cents");
        NeedleOffset = Math.Clamp(smoothedCents, -50, 50) / 50.0 * NeedleHalfWidth;
        NeedleAngle = Math.Clamp(smoothedCents, -50, 50);
        InTune = Math.Abs(smoothedCents) < InTuneCents;
        ShowString(e.Midi + smoothedCents / 100.0);
        if (StringHint.Length > 0)
            InTune = false; // in tune with E2 is not in tune for a string meant to be D2
        Verdict = ClosestString < 0 ? "" : VerdictFor(StringHint.Length > 0 ? (e.Midi - SelectedTuning.LowToHigh[ClosestString]) * 100 + smoothedCents : smoothedCents);
        if (ClosestString >= 0)
            Strings[ClosestString].State = StringHint.Length > 0
                ? (e.Midi > SelectedTuning.LowToHigh[ClosestString] ? TunerStringState.TooHigh : TunerStringState.TooLow)
                : StateFor(smoothedCents);
    }

    /// <summary>The state of a string from its gap to the note it should sound, in cents.</summary>
    public static TunerStringState StateFor(double cents) =>
        Math.Abs(cents) < InTuneCents ? TunerStringState.InTune : cents > 0 ? TunerStringState.TooHigh : TunerStringState.TooLow;

    /// <summary>
    /// What to do, in words: tighten a string that is too low (its pitch goes up), loosen one that is
    /// too high.
    /// </summary>
    public static string VerdictFor(double cents) => StateFor(cents) switch
    {
        TunerStringState.InTune => Ui.TunerVm_JustePasseCordeSuivante,
        TunerStringState.TooHigh => Math.Abs(cents) <= SlightlyCents ? Ui.TunerVm_PeuTropHautDesserreDoucement : Ui.TunerVm_TropHautDesserre,
        _ => Math.Abs(cents) <= SlightlyCents ? Ui.TunerVm_PeuTropBasSerreDoucement : Ui.TunerVm_TropBasSerre,
    };

    /// <summary>
    /// The string of the chosen tuning closest to the pitch (up to 3 semitones away: a string being
    /// tuned down to drop D sounds E2 first); away from its note, which way to turn the peg.
    /// </summary>
    private void ShowString(double pitch)
    {
        var targets = SelectedTuning.LowToHigh;
        int index = Enumerable.Range(0, targets.Count).MinBy(i => Math.Abs(pitch - targets[i]));
        double away = pitch - targets[index];
        if (Math.Abs(away) > 3)
        {
            ClosestString = -1;
            StringHint = "";
            return;
        }
        ClosestString = index;
        int semitones = (int)Math.Round(Math.Abs(away));
        string amount = semitones == 1 ? Ui.TunerVm_DunDemiTon : semitones == 2 ? Ui.TunerVm_DunTon : Lang.F(Ui.TunerVm_DeNDemiTons, semitones);
        StringHint = semitones == 0 ? ""
            : Lang.F(away > 0 ? Ui.TunerVm_CordeDescendre : Ui.TunerVm_CordeMonter, targets.Count - index, NoteNames.Name(targets[index]), amount);
    }

    /// <summary>An open string of the chosen tuning, as its tile shows it.</summary>
    public sealed partial class TunerString(string name, int number = 0) : ObservableObject
    {
        public string Name { get; } = name;

        /// <summary>The string's number, 1 (highest) to 6 (lowest) on a six-string guitar.</summary>
        public int Number { get; } = number;

        public string NumberText => Lang.F(Ui.TunerVm_CordeN, Number);

        [ObservableProperty] private bool isActive;

        /// <summary>Unheard until the string is played: nothing is said of a string not heard.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(StateText), nameof(IsInTune), nameof(IsOff), nameof(IsHeard))]
        private TunerStringState state;

        public bool IsHeard => State != TunerStringState.Unheard;
        public bool IsInTune => State == TunerStringState.InTune;
        public bool IsOff => State is TunerStringState.TooHigh or TunerStringState.TooLow;

        public string StateText => State switch
        {
            TunerStringState.InTune => Ui.TunerVm_Juste,
            TunerStringState.TooHigh => Ui.TunerVm_TropHautDesserre2,
            TunerStringState.TooLow => Ui.TunerVm_TropBasSerre2,
            _ => Ui.TunerVm_PasEncoreJouee,
        };
    }

    private void Clear()
    {
        HasPitch = false;
        NoteName = "—";
        Solfege = "";
        FrequencyText = "";
        CentsText = "";
        NeedleOffset = 0;
        NeedleAngle = NeedleRestAngle;
        InTune = false;
        ClosestString = -1;
        StringHint = "";
        Verdict = "";
    }
}

/// <summary>What the tuner last heard of a string.</summary>
public enum TunerStringState { Unheard, InTune, TooHigh, TooLow }
