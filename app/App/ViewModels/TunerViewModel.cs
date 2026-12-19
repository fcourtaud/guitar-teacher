using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.Core.Editing;
using GuitarTeacher.Core.Music;
using GuitarTeacher.Core.Settings;
using GuitarTeacher.Interop;

namespace GuitarTeacher.App.ViewModels;

/// <summary>Lot 2 screen: tuner (continuous pitch) and the notes the engine recognises.</summary>
public partial class TunerViewModel : ViewModelBase
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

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
    public sealed record TuningChoice(string Name, IReadOnlyList<int> LowToHigh)
    {
        public string Label => (Name.Length > 0 ? char.ToUpperInvariant(Name[0]) + Name[1..] : Name)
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
        foreach (int midi in SelectedTuning.LowToHigh)
            Strings.Add(new TunerString(NoteNames.Name(midi)));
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

    /// <summary>The list of recognised notes: folded by default, it is of little use day to day.</summary>
    [ObservableProperty] private bool showNotes;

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

    /// <summary>Last recognised notes, newest first.</summary>
    public ObservableCollection<string> RecentNotes { get; } = [];

    public void OnEngineEvent(in GtEvent e)
    {
        switch (e.Type)
        {
            case GtEventType.Pitch:
                ShowPitch(e);
                break;
            case GtEventType.NoteOn:
                RecentNotes.Insert(0, string.Create(French,
                    $"{NoteNames.Name(e.Midi)} ({NoteNames.Solfege(e.Midi)}) à {e.TimeSeconds:0.000} s, {e.Cents:+0;-0;0} cents"));
                while (RecentNotes.Count > 12)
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
        InTune = Math.Abs(smoothedCents) < 5;
        ShowString(e.Midi + smoothedCents / 100.0);
        if (StringHint.Length > 0)
            InTune = false; // in tune with E2 is not in tune for a string meant to be D2
    }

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
        string amount = semitones == 1 ? "d'un demi-ton" : semitones == 2 ? "d'un ton" : $"de {semitones} demi-tons";
        StringHint = semitones == 0 ? ""
            : $"Corde {targets.Count - index} ({NoteNames.Name(targets[index])}) : {(away > 0 ? "descendre" : "monter")} {amount}";
    }

    public sealed partial class TunerString(string name) : ObservableObject
    {
        public string Name { get; } = name;
        [ObservableProperty] private bool isActive;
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
    }
}
