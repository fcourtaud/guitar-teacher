using AlphaTab.Importer;
using AlphaTab.Model;
using GuitarTeacher.Core.Songs;
using GuitarTeacher.Core.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.Core.Import;

/// <summary>The result of reading an alphaTex text: a song ready to play, or why it cannot be read.</summary>
public sealed record AlphaTexCheckResult(Song? Song, string? Error)
{
    public bool IsValid => Song is not null;
}

/// <summary>Reads alphaTex with alphaTab, the same way songs are loaded, and reports errors in plain words.</summary>
public static class AlphaTexCheck
{
    public static AlphaTexCheckResult Check(string alphaTex, string sourcePath = "import.tex")
    {
        if (string.IsNullOrWhiteSpace(alphaTex))
            return new AlphaTexCheckResult(null, CoreText.AlphaTexCheck_TexteVide);
        Score score;
        lock (AlphaTabGate.Lock)
        {
            try
            {
                score = ScoreLoader.LoadAlphaTex(alphaTex, new AlphaTab.Settings());
            }
            catch (Exception ex)
            {
                return new AlphaTexCheckResult(null, Describe(ex));
            }
        }
        try
        {
            var song = SongLoader.FromScore(score, sourcePath);
            return song.Events.Count == 0
                ? new AlphaTexCheckResult(null, CoreText.AlphaTexCheck_AucuneNoteJouerDansTablature)
                : new AlphaTexCheckResult(song, null);
        }
        catch (SongLoadException ex)
        {
            return new AlphaTexCheckResult(null, ex.Message);
        }
    }

    // alphaTab lists each problem with its position in the text; keep that, it guides the correction.
    internal static string Describe(Exception ex)
    {
        for (var e = ex; e is not null; e = e.InnerException)
            if (e is AlphaTexErrorWithDiagnostics)
                return e.ToString().Trim();
        return ex.Message;
    }
}
