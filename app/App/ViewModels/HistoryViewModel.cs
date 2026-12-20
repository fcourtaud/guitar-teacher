using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.Core.History;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.App.ViewModels;

/// <summary>The span of the figures at the top of the history.</summary>
public enum HistoryPeriod { Week, Month, All }

/// <summary>
/// Lot 9 screen, redrawn in lot 19 (« Ta progression »): the figures of a period, the days played,
/// each song's sessions (score and tempo, the 90 % rule), the passages that resist and the last
/// sessions. Everything comes from the recorded sessions; what they do not hold is not shown.
/// </summary>
public partial class HistoryViewModel : ViewModelBase
{
    private static CultureInfo French => CultureInfo.CurrentCulture;

    /// <summary>Sessions drawn in a song's chart.</summary>
    public const int ChartSessions = 10;

    /// <summary>Height of the chart's bars area, in pixels; tempos are drawn up to 150 %.</summary>
    public const double ChartHeight = 140, ChartMaxTempo = 150;

    /// <summary>Weeks of the calendar of days played.</summary>
    public const int CalendarWeeks = 4;

    private readonly IHistory history;
    private readonly Func<DateTime> now;
    private IReadOnlyList<PlayedSession> all = [];

    public HistoryViewModel(IHistory history, Func<DateTime>? now = null)
    {
        this.history = history;
        this.now = now ?? (() => DateTime.Now);
    }

    /// <summary>Lot 19: opens a song (path), on a loop of bars when given.</summary>
    public event Action<string, int?, int?>? PlayRequested;

    /// <summary>A song of the history, as its row shows it.</summary>
    public sealed partial class SongLine(SongSummary song, string label) : ObservableObject
    {
        public SongSummary Song { get; } = song;
        public string Label { get; } = label;
        public string Title => Song.Title;
        public string Meta { get; init; } = "";
        public string Best => string.Create(French, $"{Song.BestScore:0} %");
        public bool IsReady => Song.BestScore >= Progress.ReadyScore;

        /// <summary>The song whose sessions are shown (a row of a page, not a list selection: pages refill).</summary>
        [ObservableProperty] private bool isSelected;
    }

    /// <summary>A session, in the list of the last ones.</summary>
    public sealed record SessionLine(string Date, string Tempo, string Score, string Details)
    {
        public string Song { get; init; } = "";
        public string SongPath { get; init; } = "";
        public string Mode { get; init; } = "";
        public bool IsReady { get; init; }
    }

    /// <summary>A figure of the period: « Temps de jeu », « 6 h 40 », « contre 5 h 30 les 30 jours d'avant ».</summary>
    public sealed record Figure(string Label, string Value, string Note, bool IsGood);

    /// <summary>A day of the calendar: 0 (not played) to 3 (40 min or more); outside the span, nothing.</summary>
    public sealed record DayCell(DateTime Day, int Level, bool InSpan, bool IsToday, string Tip)
    {
        public bool IsPlayed => Level > 0;
        public double Opacity => Level switch { 1 => 0.3, 2 => 0.6, 3 => 1.0, _ => 0 };
    }

    public sealed record WeekRow(string Label, IReadOnlyList<DayCell> Days);

    /// <summary>A session in the chart: its score as a bar, its tempo as a dot.</summary>
    public sealed record ChartColumn(double ScoreHeight, Thickness TempoMargin, string Label, string Tip, bool IsReady);

    /// <summary>A passage that resists: its faults split into three groups (as widths out of 100).</summary>
    public sealed record WorstLine(int Bar, string Title, string Detail, double Wrong, double Timing, double NotHeard)
    {
        /// <summary>The exact counts of each kind of fault (« Mesure 2 : 4 fautes (1 fausse, 2 décalées…) »).</summary>
        public string Counts { get; init; } = "";
    }

    /// <summary>Lot 27: a loop of the song and its days (« Mesures 1 à 4 », « 20 déc. : 50 % (6 tours, 80 %) »…).</summary>
    public sealed record LoopTrendLine(string Title, IReadOnlyList<string> Days, string Change, bool IsBetter)
    {
        public string DaysText => string.Join(" · ", Days);
    }

    /// <summary>Lot 27: the loops of the selected song, the most recently played first.</summary>
    public ObservableCollection<LoopTrendLine> Loops { get; } = [];

    public ObservableCollection<SongLine> Songs { get; } = [];

    /// <summary>The songs of the history, page by page.</summary>
    public Pager<SongLine> SongPages { get; } = new() { PageSize = 4 };

    /// <summary>The selected song's sessions, newest first (the detail of each in its line).</summary>
    public ObservableCollection<SessionLine> Sessions { get; } = [];

    /// <summary>The list of last sessions (all songs, or the selected one), page by page.</summary>
    public Pager<SessionLine> RecentPages { get; } = new() { PageSize = 4 };

    public ObservableCollection<string> WorstBars { get; } = [];
    public ObservableCollection<WorstLine> Worst { get; } = [];
    public ObservableCollection<Figure> Figures { get; } = [];
    public ObservableCollection<WeekRow> Calendar { get; } = [];
    public ObservableCollection<ChartColumn> Chart { get; } = [];

    [ObservableProperty] private SongLine? selectedSong;
    [ObservableProperty] private IReadOnlyList<double> scores = [];
    [ObservableProperty] private string summary = "";
    [ObservableProperty] private bool isEmpty = true;
    [ObservableProperty] private string calendarSpan = "";
    [ObservableProperty] private string advice = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWeek), nameof(IsMonth), nameof(IsAll))]
    private HistoryPeriod period = HistoryPeriod.Month;

    public bool IsWeek => Period == HistoryPeriod.Week;
    public bool IsMonth => Period == HistoryPeriod.Month;
    public bool IsAll => Period == HistoryPeriod.All;

    /// <summary>The list of last sessions shows the selected song only.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RecentAllSongs))]
    private bool recentOfSong;

    public bool RecentAllSongs => !RecentOfSong;

    /// <summary>Position of the 90 % line from the top of the chart.</summary>
    public Thickness ReadyLineMargin => new(0, ChartHeight * (1 - Progress.ReadyScore / 100), 0, 0);

    partial void OnPeriodChanged(HistoryPeriod value) => ShowFigures();

    partial void OnRecentOfSongChanged(bool value) => ShowRecent();

    [RelayCommand]
    private void SetPeriod(HistoryPeriod value) => Period = value;

    [RelayCommand]
    private void ShowRecentOfAll() => RecentOfSong = false;

    [RelayCommand]
    private void ShowRecentOfSong() => RecentOfSong = true;

    /// <summary>Reloads everything, keeping the selected song.</summary>
    public void Refresh()
    {
        long? selected = SelectedSong?.Song.Id;
        all = Progress.AllSessions(history);
        Songs.Clear();
        foreach (var song in history.Songs())
            Songs.Add(new SongLine(song, Lang.F(Ui.HistoryVm_SongLine, song.Title, SessionCount(song.Sessions), song.BestScore))
            {
                Meta = SessionCount(song.Sessions)
                       + (song.LastPlayed is { } last ? " · " + LibraryViewModel.ShortDate(last) : ""),
            });
        SongPages.SetItems(Songs.ToList(), keepPage: true);
        IsEmpty = Songs.Count == 0;
        ShowFigures();
        ShowCalendar();
        var keep = Songs.FirstOrDefault(s => s.Song.Id == selected) ?? Songs.FirstOrDefault();
        if (ReferenceEquals(keep, SelectedSong))
            OnSelectedSongChanged(keep);
        else
            SelectedSong = keep;
    }

    [RelayCommand]
    private void SelectSong(SongLine? line)
    {
        if (line is not null)
            SelectedSong = line;
    }

    // --- Figures of the period ----------------------------------------------------------------------

    private void ShowFigures()
    {
        Figures.Clear();
        DateTime end = now().Date.AddDays(1);
        int days = Period switch { HistoryPeriod.Week => 7, HistoryPeriod.Month => 30, _ => 0 };
        DateTime start = days > 0 ? end.AddDays(-days) : DateTime.MinValue;
        var stats = Progress.Stats(all, start, end);
        PeriodStats? before = days > 0 ? Progress.Stats(all, start.AddDays(-days), start) : null;
        string previous = Lang.F(Ui.HistoryVm_JoursAvant, days);

        Figures.Add(new Figure(Ui.HistoryVm_TempsJeu, Progress.Duration(stats.PlayTime),
            before is null ? Lang.F(Ui.HistoryVm_EnSeances, SessionCount(stats.Sessions)) : Lang.F(Ui.HistoryVm_ContrePrevious, Progress.Duration(before.PlayTime), previous),
            before is not null && stats.PlayTime > before.PlayTime));
        Figures.Add(new Figure(Ui.HistoryVm_JoursJoues, stats.DaysPlayed.ToString(French),
            stats.DaysPlayed == 0 ? Ui.HistoryVm_PasEncoreSeance
            : (days > 0 ? Lang.F(Ui.HistoryVm_SurJours, days) : "") + (stats.LongestStreak > 1 ? Lang.F(Ui.HistoryVm_JoursSuiteMieux, stats.LongestStreak) : Ui.HistoryVm_JamaisDeuxJoursSuite),
            false));
        Figures.Add(new Figure(Ui.HistoryVm_ScoreMoyen, stats.AverageScore is { } avg ? string.Create(French, $"{avg:0} %") : "—",
            stats.AverageScore is null ? Ui.HistoryVm_PasEncoreSeance
            : before?.AverageScore is { } prev ? Lang.F(Ui.HistoryVm_ContrePrevPercent, prev, previous) : Ui.HistoryVm_ToutesSeancesConfondues,
            stats.AverageScore is { } a && before?.AverageScore is { } p && a > p));
        Figures.Add(new Figure(Ui.HistoryVm_MorceauxTravailles, stats.SongsPlayed.ToString(French),
            stats.Sessions == 0 ? Ui.HistoryVm_PasEncoreSeance : Lang.F(Ui.HistoryVm_EnSeances, SessionCount(stats.Sessions)), false));
    }

    /// <summary>« 1 séance », « 3 séances », in the current language.</summary>
    internal static string SessionCount(int count) => Lang.F(count > 1 ? Ui.Common_NSeances : Ui.Common_NSeance, count);

    // --- Calendar of the days played ----------------------------------------------------------------

    /// <summary>Intensity of a day from the minutes played.</summary>
    public static int LevelFor(double minutes) => minutes <= 0 ? 0 : minutes < 15 ? 1 : minutes < 40 ? 2 : 3;

    private void ShowCalendar()
    {
        Calendar.Clear();
        DateTime today = now().Date;
        int fromMonday = ((int)today.DayOfWeek + 6) % 7;
        DateTime first = today.AddDays(-fromMonday - 7 * (CalendarWeeks - 1));
        var minutes = Progress.MinutesByDay(all);
        for (int w = 0; w < CalendarWeeks; w++)
        {
            DateTime monday = first.AddDays(7 * w);
            var cells = new List<DayCell>();
            for (int d = 0; d < 7; d++)
            {
                DateTime day = monday.AddDays(d);
                double played = minutes.TryGetValue(day, out var m) ? m : 0;
                bool inSpan = day <= today;
                cells.Add(new DayCell(day, inSpan ? LevelFor(played) : 0, inSpan, day == today,
                    day.ToString(Ui.Format_JourLong, French) + (played > 0 ? $" · {Progress.Duration(TimeSpan.FromMinutes(played))}" : inSpan ? Ui.HistoryVm_PasJoue : "")));
            }
            Calendar.Add(new WeekRow(monday.Day.ToString(French), cells));
        }
        CalendarSpan = $"{LibraryViewModel.ShortDate(first)} → {LibraryViewModel.ShortDate(today)}";
    }

    // --- The selected song --------------------------------------------------------------------------

    partial void OnSelectedSongChanged(SongLine? value)
    {
        foreach (var line in Songs)
            line.IsSelected = ReferenceEquals(line, value);
        Sessions.Clear();
        WorstBars.Clear();
        Worst.Clear();
        Chart.Clear();
        Loops.Clear();
        Scores = [];
        Summary = "";
        Advice = "";
        if (value is not null)
        {
            SongPages.ShowPageOf(value);
            var sessions = history.Sessions(value.Song.Id);
            Scores = sessions.Select(s => s.Score).ToList();
            foreach (var s in sessions.Reverse())
                Sessions.Add(Line(s, value.Song.Title, value.Song.Path));

            foreach (var s in sessions.TakeLast(ChartSessions))
                Chart.Add(new ChartColumn(
                    ChartHeight * Math.Clamp(s.Score / 100, 0, 1),
                    new Thickness(0, 0, 0, Math.Max(0, ChartHeight * Math.Clamp(s.TempoPercent / ChartMaxTempo, 0, 1) - 5)),
                    $"{s.TempoPercent}%",
                    Lang.F(Ui.HistoryVm_Tempo, s.StartedAt, s.Score, s.TempoPercent),
                    s.Score >= Progress.ReadyScore));

            foreach (var bar in history.MostMissedBars(value.Song.Id, 3))
            {
                WorstBars.Add(Describe(bar));
                var (wrong, timing, notHeard) = Progress.Split(bar);
                double total = Math.Max(1, wrong + timing + notHeard);
                Worst.Add(new WorstLine(bar.Bar, Lang.F(Ui.Common_MesureN, bar.Bar), Progress.Describe(bar),
                                        100.0 * wrong / total, 100.0 * timing / total, 100.0 * notHeard / total) { Counts = Describe(bar) });
            }

            foreach (var trend in LoopProgress.Trends(sessions, maxLoops: 2, maxDays: 4))
                Loops.Add(new LoopTrendLine(
                    trend.FromBeat is { } fromBeat
                        ? Lang.F(Ui.Laps_BouclePoints, trend.FromBar, fromBeat, trend.ToBar, trend.ToBeat)
                        : Lang.F(Ui.Laps_BoucleMesures, trend.FromBar, trend.ToBar),
                    trend.Days.Select(d => Lang.F(d.Laps > 1 ? Ui.Laps_JourBoucle : Ui.Laps_JourBoucleUn,
                                                  LibraryViewModel.ShortDate(d.Day), d.Average, d.Laps, d.TempoPercent)).ToList(),
                    trend.Days.Count > 1 ? Lang.F(Ui.Laps_Progression, Math.Round(trend.Change)) : "",
                    trend.Change > 0));

            if (sessions.Count > 0)
                Advice = Progress.TempoAdvice(sessions[^1]);
            if (sessions.Count >= 2)
            {
                double first = sessions[0].Score, last = sessions[^1].Score;
                Summary = Lang.F(Ui.HistoryVm_ProgressionPremiereSeanceDernierePoints, first, last, last - first);
            }
            else
            {
                Summary = Ui.HistoryVm_SeuleSeanceInstant;
            }
        }
        ShowRecent();
    }

    private void ShowRecent()
    {
        if (RecentOfSong && SelectedSong is not null)
            RecentPages.SetItems(Sessions.ToList());
        else
            RecentPages.SetItems(all.Select(p => Line(p.Session, p.SongTitle, p.SongPath)).ToList());
    }

    private static SessionLine Line(SessionRecord s, string song, string path) =>
        new(Capitalize(s.StartedAt.ToString(Ui.Format_SeanceDate, French)),
            $"{s.TempoPercent} %",
            string.Create(French, $"{s.Score:0} %"),
            Lang.F(Ui.HistoryVm_JustesFaussesDecaleesOublieesTrop, s.Correct, s.Wrong, s.Timing, s.Missed, s.Extra)
            + (s.Incomplete > 0 ? Lang.F(Ui.HistoryVm_AccordsIncomplets, s.Incomplete) : "")
            + (s.LoopFromBar is { } from ? Lang.F(Ui.HistoryVm_BoucleDe, from, s.LoopToBar) : "")
            + (s.WaitMode ? Ui.HistoryVm_ModeAttente : "")
            + LapsText(s))
        {
            Song = song,
            SongPath = path,
            Mode = s.WaitMode ? Ui.HistoryVm_Attente : Ui.HistoryVm_Rythme,
            IsReady = s.Score >= Progress.ReadyScore,
        };

    /// <summary>Lot 27: « · tours : 50 → 60 → 75 % » (the complete laps of the session, the last eight).</summary>
    internal static string LapsText(SessionRecord s)
    {
        var complete = s.Laps.Where(l => l.Complete).Select(l => l.Score.ToString("0", French)).ToList();
        if (complete.Count == 0)
            return "";
        string list = (complete.Count > 8 ? "… → " : "") + string.Join(" → ", complete.TakeLast(8)) + " %";
        return Lang.F(Ui.Laps_SeanceTours, list);
    }

    private static string Capitalize(string text) => text.Length == 0 ? text : char.ToUpper(text[0], French) + text[1..];

    /// <summary>Opens the selected song on a loop of the bar that resists (« Boucler »).</summary>
    [RelayCommand]
    private void LoopBar(WorstLine? line)
    {
        if (line is not null && SelectedSong is { } song)
            PlayRequested?.Invoke(song.Song.Path, line.Bar, line.Bar);
    }

    /// <summary>Opens the song of a session.</summary>
    [RelayCommand]
    private void OpenSession(SessionLine? line)
    {
        if (line is { SongPath.Length: > 0 })
            PlayRequested?.Invoke(line.SongPath, null, null);
    }

    public static string Describe(BarFaults bar)
    {
        var parts = new List<string>();
        if (bar.Wrong > 0) parts.Add(Lang.F(bar.Wrong > 1 ? Ui.HistoryVm_NFausses : Ui.HistoryVm_NFausse, bar.Wrong));
        if (bar.Timing > 0) parts.Add(Lang.F(bar.Timing > 1 ? Ui.HistoryVm_NDecalees : Ui.HistoryVm_NDecalee, bar.Timing));
        if (bar.Missed > 0) parts.Add(Lang.F(bar.Missed > 1 ? Ui.HistoryVm_NOubliees : Ui.HistoryVm_NOubliee, bar.Missed));
        if (bar.Extra > 0) parts.Add(Lang.F(Ui.HistoryVm_Trop, bar.Extra));
        if (bar.Incomplete > 0) parts.Add(Lang.F(bar.Incomplete > 1 ? Ui.HistoryVm_NAccordsIncomplets : Ui.HistoryVm_NAccordIncomplet, bar.Incomplete));
        return Lang.F(Ui.HistoryVm_MesureFaute, bar.Bar, Lang.F(bar.Total > 1 ? CoreText.Progress_NFautes : CoreText.Progress_NFaute, bar.Total), string.Join(", ", parts));
    }
}
