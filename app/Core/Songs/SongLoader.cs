using AlphaTab;
using AlphaTab.Core.EcmaScript;
using AlphaTab.Importer;
using AlphaTab.Model;
using GuitarTeacher.Core.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.Core.Songs;

/// <summary>Loads Guitar Pro (.gp, .gp3 to .gp5, .gpx), MusicXML and alphaTex (.tex) files.</summary>
public static class SongLoader
{
    public static IReadOnlyList<string> Extensions { get; } =
        [".gp", ".gp3", ".gp4", ".gp5", ".gpx", ".tex", ".xml", ".musicxml", ".mxl"];

    public static Song Load(string path)
    {
        lock (AlphaTabGate.Lock)
            return LoadUnlocked(path);
    }

    private static Song LoadUnlocked(string path)
    {
        Score score;
        try
        {
            score = Path.GetExtension(path).Equals(".tex", StringComparison.OrdinalIgnoreCase)
                ? ScoreLoader.LoadAlphaTex(File.ReadAllText(path), new AlphaTab.Settings())
                : ScoreLoader.LoadScoreFromBytes(new Uint8Array(File.ReadAllBytes(path)), new AlphaTab.Settings());
        }
        catch (Exception ex) when (ex is not IOException and not UnauthorizedAccessException)
        {
            throw new SongLoadException(Lang.F(CoreText.SongLoader_FichierIllisible, ex.Message), ex);
        }
        return FromScoreUnlocked(score, path);
    }

    public static Song FromScore(Score score, string sourcePath)
    {
        lock (AlphaTabGate.Lock)
            return FromScoreUnlocked(score, sourcePath);
    }

    private static Song FromScoreUnlocked(Score score, string sourcePath)
    {
        int track = GuitarTrackIndex(score)
            ?? throw new SongLoadException(CoreText.SongLoader_AucunePisteGuitareTablatureDans);
        var (events, bars, beats) = EventListBuilder.BuildAll(score, track);
        return new Song
        {
            Title = string.IsNullOrWhiteSpace(score.Title) ? Path.GetFileNameWithoutExtension(sourcePath) : score.Title,
            Artist = score.Artist ?? "",
            SourcePath = sourcePath,
            Score = score,
            TrackIndex = track,
            InitialTempo = score.Tempo,
            Events = events,
            Bars = bars,
            Beats = beats,
            Capo = (int)score.Tracks[track].Staves[0].Capo,
        };
    }

    /// <summary>First track with a 6-string tuning (a guitar), else the first stringed track.</summary>
    private static int? GuitarTrackIndex(Score score)
    {
        int? stringed = null;
        for (int i = 0; i < score.Tracks.Count; i++)
        {
            var staff = score.Tracks[i].Staves[0];
            if (staff.IsPercussion || staff.Tuning.Count == 0)
                continue;
            if (staff.Tuning.Count == 6)
                return i;
            stringed ??= i;
        }
        return stringed;
    }
}

public sealed class SongLoadException(string message, Exception? inner = null) : Exception(message, inner);
