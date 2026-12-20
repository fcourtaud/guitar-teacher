using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.App.Services;
using GuitarTeacher.Core.Editing;
using GuitarTeacher.Core.Evaluation;
using GuitarTeacher.Core.Music;
using GuitarTeacher.Core.Songs;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.App.ViewModels;

/// <summary>How a line of feedback is marked: right, wrong (or not heard), out of time, or grey.</summary>
public enum FeedbackTone
{
    Good,
    Bad,
    Timing,
    Faint,
}

/// <summary>One line of feedback in plain words, with the colour of its mark.</summary>
public sealed record Remark(string Text, FeedbackTone Tone)
{
    public bool IsGood => Tone == FeedbackTone.Good;
    public bool IsBad => Tone == FeedbackTone.Bad;
    public bool IsTiming => Tone == FeedbackTone.Timing;
    public bool IsFaint => Tone == FeedbackTone.Faint;
}

/// <summary>
/// Lot 18 (the "stage" design): what the song screen shows before and after a session (header
/// chips, settings in plain switches, what the app heard in plain words) and while playing full
/// screen (what is awaited now and next, the latest verdicts).
/// </summary>
public partial class SongViewModel
{
    /// <summary>Notes within this offset are drawn "on time" (a centred dot), whatever the tolerance.</summary>
    public const double OnTimeMs = 40;

    // --- Header ---------------------------------------------------------------------------------

    [ObservableProperty] private string songName = Ui.SongVm_AucunMorceau;
    [ObservableProperty] private string artistName = "";

    /// <summary>Small facts under the title: capo, tempo and bars, tuning.</summary>
    public ObservableCollection<string> HeaderChips { get; } = [];

    private void SetSongHeader(Song loaded)
    {
        SongName = loaded.Title;
        ArtistName = loaded.Artist ?? "";
        HeaderChips.Clear();
        if (loaded.Capo > 0)
            HeaderChips.Add(Lang.F(Ui.SongVm_CapoCase, loaded.Capo));
        int bars = Math.Max(1, loaded.Bars.Count == 0 ? 1 : loaded.Bars.Max(b => b.BarIndex) + 1);
        HeaderChips.Add(Lang.F(Ui.SongVm_BpmMesures, loaded.InitialTempo, bars));
        if (SongTuning is { } tuning)
            HeaderChips.Add(Tunings.NameOf(tuning) is { } name ? Lang.F(Ui.SongVm_AccordageChip, Tunings.Display(name)) : string.Join(' ', tuning.Select(NoteNames.Name)));
    }

    /// <summary>The main button: plays full screen, the loop if one is set.</summary>
    public string PlayButtonText => !LoopEnabled ? Ui.SongVm_Jouer
        : PointLoop is not null ? Ui.SongVm_JouerBoucle
        : LoopFromBar == LoopToBar ? Lang.F(Ui.SongVm_JouerMesure, LoopFromBar)
        : Lang.F(Ui.SongVm_JouerMesures, LoopFromBar, LoopToBar);

    /// <summary>
    /// Plays full screen: the « Jouer » button of the screen before a session. While the song's tuning
    /// is being checked, the session waits: tune (or « Passer ») first, as before full screen existed.
    /// </summary>
    [RelayCommand]
    private void StartPlaying()
    {
        if (Song is null)
            return;
        if (IsCheckingTuning)
        {
            IsFullScreen = false; // the banner above the score says which string to play
            return;
        }
        IsFullScreen = true;
        if (!IsPlaying || IsListening) // « Jouer » ends a listening and plays
            PlayPause();
    }

    // --- Settings ---------------------------------------------------------------------------------

    [RelayCommand]
    private void TempoDown() => TempoPercent = Math.Clamp(TempoPercent - 5, 40, 150);

    [RelayCommand]
    private void TempoUp() => TempoPercent = Math.Clamp(TempoPercent + 5, 40, 150);

    [RelayCommand]
    private void SetTolerance(string name)
    {
        if (Enum.TryParse<ToleranceProfile>(name, out var profile))
            Tolerance = profile;
    }

    public bool IsBeginner => Tolerance == ToleranceProfile.Beginner;
    public bool IsNormal => Tolerance == ToleranceProfile.Normal;
    public bool IsDemanding => Tolerance == ToleranceProfile.Demanding;

    public string ToleranceHint
    {
        get
        {
            var (timing, pitch) = ToleranceProfiles.Values(Tolerance);
            return Lang.F(Ui.SongVm_TempsMsJusteCents, timing, pitch);
        }
    }

    // --- What the app heard (after a session, or during it) ----------------------------------------

    [ObservableProperty] private bool hasResults;
    [ObservableProperty] private int correctCount;
    [ObservableProperty] private int wrongCount;
    [ObservableProperty] private int timingCount;
    [ObservableProperty] private int incompleteCount;
    [ObservableProperty] private int missedCount;

    /// <summary>The score as an arc of the ring, in degrees.</summary>
    [ObservableProperty] private double scoreSweep;

    [ObservableProperty] private string scoreCardSubtitle = Ui.SongVm_CliqueNoteYPlacerMaj;

    /// <summary>The latest faults of the session, in plain words (three at most).</summary>
    public ObservableCollection<Remark> Remarks { get; } = [];

    /// <summary>Full screen: the latest verdicts, newest first (three at most).</summary>
    public ObservableCollection<Remark> RecentVerdicts { get; } = [];

    private void RefreshStage()
    {
        HasResults = Results.Judged + Results.Extras.Count > 0;
        CorrectCount = Results.Count(FaultKind.Correct);
        WrongCount = Results.WrongAttempts;
        TimingCount = Results.Count(FaultKind.Early) + Results.Count(FaultKind.Late);
        IncompleteCount = Results.Count(FaultKind.IncompleteChord);
        MissedCount = Results.Count(FaultKind.Missed);
        ScoreSweep = Math.Clamp(Results.ScorePercent, 0, 100) * 3.6;
        ScoreCardSubtitle = HasResults
            ? Lang.F(Results.Judged > 1 ? Ui.SongVm_SeanceCoursNotesJugees : Ui.SongVm_SeanceCoursNoteJugee, Results.Judged)
            : Ui.SongVm_CliqueNoteYPlacerMaj;

        Remarks.Clear();
        if (!HasResults)
        {
            RecentVerdicts.Clear();
            return;
        }
        if (Song is not { } song)
            return;
        var faults = Results.ByExpected.Values.Where(r => r.IsFault).Concat(Results.Extras)
            .OrderByDescending(r => r.Position).Take(3);
        foreach (var fault in faults)
        {
            var expected = fault.ExpectedId >= 0 ? song.Events.FirstOrDefault(e => e.Id == fault.ExpectedId) : null;
            int bar = expected?.BarIndex ?? song.Bars.FirstOrDefault(b => fault.Position >= b.StartSeconds && fault.Position < b.EndSeconds)?.BarIndex ?? -1;
            string where = bar >= 0 ? Lang.F(Ui.Common_MesureN, bar + 1) : Ui.SongVm_HorsMesure;
            Remarks.Add(new Remark(Lang.F(Ui.Common_DeuxPoints, where, Phrase(fault.Kind, expected, fault.PlayedMidi, fault.OffsetMs)), ToneOf(fault.Kind, fault.OffsetMs)));
        }
    }

    private void AddRecentVerdict(FaultKind kind, ExpectedEvent? expected, int playedOrMask, IReadOnlyList<ExpectedNote> missing, double offsetMs)
    {
        string what = expected is null ? Ui.SongVm_Note : NotesName(expected.Notes);
        RecentVerdicts.Insert(0, new Remark(Lang.F(Ui.Common_DeuxPoints, what, Phrase(kind, expected, playedOrMask, offsetMs)), ToneOf(kind, offsetMs)));
        while (RecentVerdicts.Count > 3)
            RecentVerdicts.RemoveAt(RecentVerdicts.Count - 1);
    }

    private static FeedbackTone ToneOf(FaultKind kind, double offsetMs) => kind switch
    {
        FaultKind.Correct => Math.Abs(offsetMs) > OnTimeMs ? FeedbackTone.Timing : FeedbackTone.Good,
        FaultKind.Early or FaultKind.Late => FeedbackTone.Timing,
        FaultKind.Missed => FeedbackTone.Faint,
        _ => FeedbackTone.Bad,
    };

    /// <summary>What happened to a note, in words: "juste, à temps", "D3 au lieu de E3", "corde 1 (E4) non entendue"...</summary>
    private static string Phrase(FaultKind kind, ExpectedEvent? expected, int playedOrMask, double offsetMs)
    {
        string Timing(double ms) => Lang.F(ms < 0 ? Ui.SongVm_MsAvance : Ui.SongVm_MsRetard, Math.Abs(ms));
        switch (kind)
        {
            case FaultKind.Correct:
                return Math.Abs(offsetMs) > OnTimeMs ? Lang.F(Ui.SongVm_JusteTiming, Timing(offsetMs)) : Ui.SongVm_JusteTemps;
            case FaultKind.Early or FaultKind.Late:
                return Lang.F(Ui.SongVm_JusteMais, Timing(offsetMs));
            case FaultKind.Missed when expected is { Notes.Count: 0 }:
                return Ui.Strum_CoupEtouffeOublie; // lot 28
            case FaultKind.Missed:
                return Ui.SongVm_Oubliee;
            case FaultKind.Extra:
                return playedOrMask >= 0 ? Lang.F(Ui.SongVm_Trop, NoteNames.Name(playedOrMask)) : Ui.SongVm_NoteTrop;
            case FaultKind.IncompleteChord when expected is not null:
            {
                // The engine's field is the mask of the expected notes not heard.
                var silent = expected.Notes.Where((_, i) => (playedOrMask & (1 << i)) != 0).OrderBy(n => n.String).ToList();
                if (silent.Count == 0)
                    return Ui.SongVm_AccordIncomplet;
                string strings = string.Join(", ", silent.Select(n => $"{n.String} ({NoteNames.Name(n.Midi)})"));
                return silent.Count == 1 ? Lang.F(Ui.SongVm_CordeNonEntendue, strings) : Lang.F(Ui.SongVm_CordesNonEntendues, strings);
            }
            case FaultKind.WrongNote when expected is { Notes.Count: > 1 }:
                return Ui.Strum_MauvaisAccord; // lot 28: most strings not the expected ones
            case FaultKind.WrongNote when expected is { Notes.Count: 1 } && playedOrMask >= 0:
                return Lang.F(Ui.SongVm_Lieu, NoteNames.Name(playedOrMask), NoteNames.Name(expected.Notes[0].Midi));
            default:
                return Ui.SongVm_FausseNote;
        }
    }

    /// <summary>A note ("D3") or a chord ("accord x32010", from the low string).</summary>
    private static string NotesName(IReadOnlyList<ExpectedNote> notes)
    {
        if (notes.Count <= 3)
            return string.Join(" + ", notes.Select(n => NoteNames.Name(n.Midi)));
        return Lang.F(Ui.SongVm_AccordShape, Shape(notes));
    }

    private static string Shape(IReadOnlyList<ExpectedNote> notes)
    {
        var frets = new string[6];
        for (int s = 6; s >= 1; s--)
            frets[6 - s] = notes.FirstOrDefault(n => n.String == s) is { } n ? n.Fret.ToString(French) : "x";
        return frets.Any(f => f.Length > 1) ? string.Join("-", frets) : string.Concat(frets);
    }

    // --- Theme --------------------------------------------------------------------------------------

    /// <summary>Raised when the score must be drawn again (its ink follows the theme).</summary>
    public event Action? RenderRequested;

    private void OnThemeChanged()
    {
        renderedWidth = 0;
        RenderRequested?.Invoke();
    }

    // --- Full screen: now and next ------------------------------------------------------------------

    [ObservableProperty] private string nowText = "";
    [ObservableProperty] private string nextText = "";

    /// <summary>Full screen shows the fretboard band (with « Manche » on).</summary>
    public bool PlayFretboardVisible => IsFullScreen && FretboardVisible;

    private void UpdateNowNext(Song song, int index)
    {
        NowText = index >= 0 ? Describe(song.Events[index], index > 0 ? song.Events[index - 1] : null) : "";
        NextText = index + 1 < song.Events.Count ? Describe(song.Events[index + 1], index >= 0 ? song.Events[index] : null) : Ui.SongVm_FinMorceau;
    }

    /// <summary>
    /// What to play, in words: « G3 · corde 3 à vide », « D3 + A3 · corde 4 à vide, corde 3 case 2 »,
    /// « Accord x32010 (de la corde grave à l'aiguë) », then how: « hammer-on (sans repiquer) »,
    /// « pull-off », « glissé », « tiré ». A legato note is a hammer-on when it goes up from the previous
    /// note on the same string, a pull-off when it goes down.
    /// </summary>
    public static string Describe(ExpectedEvent e, ExpectedEvent? previous)
    {
        static string Place(ExpectedNote n) => n.Fret == 0 ? Lang.F(Ui.SongVm_CordeAVide, n.String) : Lang.F(Ui.SongVm_CordeCase, n.String, n.Fret);
        var notes = e.Notes.OrderByDescending(n => n.String).ToList();
        string text = notes.Count switch
        {
            0 => e.Techniques.HasFlag(Technique.MutedStrum) ? Ui.Strum_CoupEtouffe : "",
            1 => $"{NoteNames.Name(notes[0].Midi)} · {Place(notes[0])}",
            <= 3 => $"{string.Join(" + ", notes.Select(n => NoteNames.Name(n.Midi)))} · {string.Join(", ", notes.Select(Place))}",
            _ => Lang.F(Ui.SongVm_AccordCordeGraveAigue, Shape(notes)),
        };
        if (e.Techniques.HasFlag(Technique.HammerPull))
        {
            var from = previous?.Notes.FirstOrDefault(p => notes.Any(n => n.String == p.String));
            var to = from is null ? null : notes.First(n => n.String == from.String);
            text += from is not null && to!.Midi < from.Midi ? Ui.SongVm_PullOffSansRepiquer : Ui.SongVm_HammerOnSansRepiquer;
        }
        else if (e.Techniques.HasFlag(Technique.Slide))
            text += Ui.SongVm_Glisse;
        else if (e.Techniques.HasFlag(Technique.Bend))
            text += Ui.SongVm_Tire;
        // Lot 28: the written stroke.
        if (e.Techniques.HasFlag(Technique.StrumDown))
            text += Ui.Strum_VersLeBas;
        else if (e.Techniques.HasFlag(Technique.StrumUp))
            text += Ui.Strum_VersLeHaut;
        return text;
    }

#if DEBUG
    /// <summary>
    /// Debug builds, <c>--demo-results</c>: made-up verdicts on the first notes of the song (right,
    /// late, early, wrong, a chord with a string not heard, missed), to look at their marks on the
    /// score without a guitar. Never in a release build.
    /// </summary>
    public void ShowDemoResults()
    {
        if (Song is not { } song)
            return;
        var kinds = new (FaultKind Kind, double Offset)[]
        {
            (FaultKind.Correct, 8), (FaultKind.Correct, 70), (FaultKind.IncompleteChord, -12), (FaultKind.Correct, -55),
            (FaultKind.WrongNote, 20), (FaultKind.Correct, 0), (FaultKind.IncompleteChord, 30), (FaultKind.Missed, 0),
        };
        for (int i = 0; i < Math.Min(kinds.Length, song.Events.Count); i++)
        {
            var e = song.Events[i];
            var (kind, offset) = kinds[i];
            int played = kind switch
            {
                FaultKind.IncompleteChord => e.Notes.Count > 1 ? 1 << (e.Notes.Count - 1) : 0,
                FaultKind.WrongNote => e.Notes[0].Midi + 1,
                _ => -1,
            };
            if (kind == FaultKind.IncompleteChord && e.Notes.Count < 2)
                kind = FaultKind.Correct;
            Results.Record(new NoteResult(e.Id, kind, offset, played, e.TimeSeconds));
            AddRecentVerdict(kind, e, played, [], offset);
        }
        UpdateScoreText();
        ResultsChanged?.Invoke();
    }
#endif
}
