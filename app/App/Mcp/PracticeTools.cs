using System.ComponentModel;
using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Editing;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace GuitarTeacher.App.Mcp;

/// <summary>
/// Lot 12: the passage to work on, in the song screen. As for the editor, no logic here: each tool
/// calls the song screen's own loop (bars, or between two notes as with Shift + click).
/// </summary>
[McpServerToolType]
public sealed class PracticeTools(SongViewModel song, IUiInvoker ui, Action? showSong = null)
{
    [McpServerTool(Name = "get_practice_state", ReadOnly = true, Title = "Morceau en cours")]
    [Description("Le morceau ouvert dans l'écran Morceau (celui que l'utilisateur joue) : titre, fichier, nombre de mesures, boucle en cours, tempo de travail.")]
    public Task<PracticeState> GetPracticeState() => Run(() =>
    {
        if (song.Song is not { } s)
            return new PracticeState(null, null, 0, null, song.TempoPercent);
        string? loop = !song.LoopEnabled ? null
            : song.HasPointLoop ? song.LoopPointsText
            : $"mesures {song.LoopFromBar} à {song.LoopToBar}";
        return new PracticeState(s.Title, s.SourcePath, song.BarCount, loop, song.TempoPercent);
    });

    [McpServerTool(Name = "set_practice_loop", Title = "Boucle de travail")]
    [Description("Place la boucle de travail dans l'écran Morceau sur le passage à travailler, et l'affiche. Mesures et temps à partir de 1, comme à l'écran. "
               + "Sans temps : des mesures entières (« travailler les mesures 5 à 8 » : from_measure 5, to_measure 8). "
               + "Avec des temps : de la note du temps from_beat à celle du temps to_beat incluse ; pour travailler un enchaînement, finir sur le premier temps de la mesure suivante "
               + "(« la 2e mesure et l'enchaînement avec la 3e » : from_measure 2, to_measure 3, to_beat 1). tempo_percent ralentit le morceau (40 à 150 %).")]
    public Task<string> SetPracticeLoop(
        [Description("Première mesure")] int from_measure,
        [Description("Dernière mesure")] int to_measure,
        [Description("Temps de départ dans la première mesure (facultatif, 1 par défaut ; 2.5 = « et du 2 »)")] double? from_beat = null,
        [Description("Dernier temps joué dans la dernière mesure, sa note comprise (facultatif : sans lui, toute la mesure)")] double? to_beat = null,
        [Description("Tempo de travail en % du tempo du morceau (facultatif, 40 à 150)")] int? tempo_percent = null) => Run(() =>
    {
        string text = song.SetPracticeLoop(from_measure, from_beat, to_measure, to_beat, tempo_percent);
        showSong?.Invoke();
        return text + " Lecture pour commencer.";
    });

    [McpServerTool(Name = "clear_practice_loop", Title = "Enlever la boucle")]
    [Description("Enlève la boucle de travail : le morceau se joue en entier.")]
    public Task<string> ClearPracticeLoop() => Run(song.ClearPracticeLoop);

    private async Task<T> Run<T>(Func<T> action)
    {
        try
        {
            return await ui.InvokeAsync(() => Task.FromResult(action()));
        }
        catch (TabEditException ex)
        {
            throw new McpException(ex.Message);
        }
    }
}

public sealed record PracticeState(string? Title, string? File, int MeasureCount, string? Loop, int TempoPercent);
