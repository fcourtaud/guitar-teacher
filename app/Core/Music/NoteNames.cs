using System.Globalization;
using GuitarTeacher.Core.Resources;
using GuitarTeacher.Core.Localization;
namespace GuitarTeacher.Core.Music;

/// <summary>Note names: scientific pitch (E2, C#4) and French solfège (Mi, Do#).</summary>
public static class NoteNames
{
    private static readonly string[] English = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];
    private static readonly string[] French = ["Do", "Do#", "Ré", "Ré#", "Mi", "Fa", "Fa#", "Sol", "Sol#", "La", "La#", "Si"];

    /// <summary>"E2" for MIDI 40, "A4" for 69.</summary>
    public static string Name(int midi) => $"{English[Mod12(midi)]}{midi / 12 - 1}";

    private static readonly string[] Spanish = ["Do", "Do#", "Re", "Re#", "Mi", "Fa", "Fa#", "Sol", "Sol#", "La", "La#", "Si"];

    /// <summary>"Mi" for MIDI 40 in French and Spanish; empty in English and German, which name notes by letter.</summary>
    public static string Solfege(int midi) => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName switch
    {
        "fr" => French[Mod12(midi)],
        "es" => Spanish[Mod12(midi)],
        _ => "",
    };

    /// <summary>"E2 (Mi)" where solfège is used, else "E2".</summary>
    public static string WithSolfege(int midi) => Solfege(midi) is { Length: > 0 } s ? $"{Name(midi)} ({s})" : Name(midi);

    public static double Frequency(int midi) => 440.0 * Math.Pow(2.0, (midi - 69) / 12.0);

    /// <summary>MIDI pitch of "E2", "F#3", "Eb4" (case ignored); null when not a note name.</summary>
    public static int? Parse(string name)
    {
        name = name.Trim();
        if (name.Length < 2)
            return null;
        int index = "CDEFGAB".IndexOf(char.ToUpperInvariant(name[0]));
        if (index < 0)
            return null;
        int semitone = new[] { 0, 2, 4, 5, 7, 9, 11 }[index];
        int i = 1;
        if (name[i] == '#')
        {
            semitone++;
            i++;
        }
        else if (name[i] == 'b' && i + 1 < name.Length)
        {
            semitone--;
            i++;
        }
        return int.TryParse(name[i..], out int octave) ? (octave + 1) * 12 + semitone : null;
    }

    private static int Mod12(int midi) => ((midi % 12) + 12) % 12;
}

/// <summary>Standard tuning, low to high.</summary>
public static class StandardTuning
{
    public static IReadOnlyList<int> OpenStrings { get; } = [40, 45, 50, 55, 59, 64];

    /// <summary>Index (0 = low E) of the open string closest to <paramref name="midi"/>.</summary>
    public static int ClosestString(double midi) =>
        Enumerable.Range(0, OpenStrings.Count).MinBy(i => Math.Abs(OpenStrings[i] - midi));
}
