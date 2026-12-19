using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using GuitarTeacher.Core.History;

namespace GuitarTeacher.App.ViewModels;

/// <summary>Lot 9 screen: the songs played, the progress of each one and its most missed passages.</summary>
public partial class HistoryViewModel : ViewModelBase
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");
    private readonly IHistory history;

    public HistoryViewModel(IHistory history)
    {
        this.history = history;
    }

    public sealed record SongLine(SongSummary Song, string Label);

    public sealed record SessionLine(string Date, string Tempo, string Score, string Details);

    public ObservableCollection<SongLine> Songs { get; } = [];
    public ObservableCollection<SessionLine> Sessions { get; } = [];
    public ObservableCollection<string> WorstBars { get; } = [];

    [ObservableProperty] private SongLine? selectedSong;
    [ObservableProperty] private IReadOnlyList<double> scores = [];
    [ObservableProperty] private string summary = "";
    [ObservableProperty] private bool isEmpty = true;

    /// <summary>Reloads the list of songs, keeping the selection.</summary>
    public void Refresh()
    {
        long? selected = SelectedSong?.Song.Id;
        Songs.Clear();
        foreach (var song in history.Songs())
            Songs.Add(new SongLine(song, string.Create(French,
                $"{song.Title} — {song.Sessions} séance{(song.Sessions > 1 ? "s" : "")}, meilleur {song.BestScore:0} %")));
        IsEmpty = Songs.Count == 0;
        SelectedSong = Songs.FirstOrDefault(s => s.Song.Id == selected) ?? Songs.FirstOrDefault();
    }

    partial void OnSelectedSongChanged(SongLine? value)
    {
        Sessions.Clear();
        WorstBars.Clear();
        Scores = [];
        Summary = "";
        if (value is null)
            return;

        var sessions = history.Sessions(value.Song.Id);
        Scores = sessions.Select(s => s.Score).ToList();
        foreach (var s in sessions.Reverse())
            Sessions.Add(new SessionLine(
                s.StartedAt.ToString("dd/MM/yyyy HH:mm", French),
                $"{s.TempoPercent} %",
                string.Create(French, $"{s.Score:0} %"),
                $"justes {s.Correct} · fausses {s.Wrong} · décalées {s.Timing} · oubliées {s.Missed} · en trop {s.Extra}"
                + (s.Incomplete > 0 ? $" · accords incomplets {s.Incomplete}" : "")
                + (s.LoopFromBar is { } from ? $" · boucle {from}-{s.LoopToBar}" : "")
                + (s.WaitMode ? " · mode attente" : "")));

        foreach (var bar in history.MostMissedBars(value.Song.Id, 5))
            WorstBars.Add(Describe(bar));

        if (sessions.Count >= 2)
        {
            double first = sessions[0].Score, last = sessions[^1].Score;
            Summary = string.Create(French, $"Progression : {first:0} % à la première séance, {last:0} % à la dernière ({last - first:+0;-0;0} points).");
        }
        else
        {
            Summary = "Une seule séance pour l'instant.";
        }
    }

    public static string Describe(BarFaults bar)
    {
        var parts = new List<string>();
        if (bar.Wrong > 0) parts.Add($"{bar.Wrong} fausse{(bar.Wrong > 1 ? "s" : "")}");
        if (bar.Timing > 0) parts.Add($"{bar.Timing} décalée{(bar.Timing > 1 ? "s" : "")}");
        if (bar.Missed > 0) parts.Add($"{bar.Missed} oubliée{(bar.Missed > 1 ? "s" : "")}");
        if (bar.Extra > 0) parts.Add($"{bar.Extra} en trop");
        if (bar.Incomplete > 0) parts.Add($"{bar.Incomplete} accord{(bar.Incomplete > 1 ? "s" : "")} incomplet{(bar.Incomplete > 1 ? "s" : "")}");
        return $"Mesure {bar.Bar} : {bar.Total} faute{(bar.Total > 1 ? "s" : "")} ({string.Join(", ", parts)})";
    }
}
