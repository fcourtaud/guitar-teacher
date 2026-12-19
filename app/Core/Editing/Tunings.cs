using GuitarTeacher.Core.Music;
using GuitarTeacher.Core.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.Core.Editing;

/// <summary>Usual guitar tunings, from string 1 (high) to string 6 (low), as MIDI pitches.</summary>
public static class Tunings
{
    private static readonly (string Name, string[] Aliases, int[] Midi)[] Known =
    [
        ("standard", ["standard", "normal", "mi", "e"], [64, 59, 55, 50, 45, 40]),
        ("drop D", ["drop d", "dropd", "drop ré", "drop re"], [64, 59, 55, 50, 45, 38]),
        ("drop C#", ["drop c#", "dropc#", "drop do#", "drop réb", "drop db"], [63, 58, 54, 49, 44, 37]),
        ("drop C", ["drop c", "dropc", "drop do"], [62, 57, 53, 48, 43, 36]),
        ("drop B", ["drop b", "dropb", "drop si"], [61, 56, 52, 47, 42, 35]),
        ("un demi-ton plus bas", ["demi-ton", "demi ton", "eb", "mib", "e flat", "un demi-ton plus bas"], [63, 58, 54, 49, 44, 39]),
        ("un ton plus bas", ["d standard", "un ton plus bas", "ré standard", "re standard"], [62, 57, 53, 48, 43, 38]),
        ("open G", ["open g", "open sol"], [62, 59, 55, 50, 43, 38]),
        ("open D", ["open d", "open ré", "open re"], [62, 57, 54, 50, 45, 38]),
        ("open E", ["open e", "open mi"], [64, 59, 56, 52, 47, 40]),
        ("DADGAD", ["dadgad"], [62, 57, 55, 50, 45, 38]),
    ];

    public static IEnumerable<string> Names => Known.Select(k => k.Name);

    /// <summary>A tuning's name in the language of the interface (the names above stay the French keys of the MCP tools).</summary>
    public static string Display(string name) => name switch
    {
        "standard" => CoreText.Tunings_Standard,
        "un demi-ton plus bas" => CoreText.Tunings_DemiTonPlusBas,
        "un ton plus bas" => CoreText.Tunings_TonPlusBas,
        _ => name,
    };

    /// <summary>The known tunings, by name, with their notes from string 1 (high E) to the lowest.</summary>
    public static IReadOnlyList<(string Name, IReadOnlyList<int> Midi)> All { get; } =
        Known.Select(k => (k.Name, (IReadOnlyList<int>)k.Midi)).ToList();

    public static string? NameOf(IReadOnlyList<int> midi) =>
        Known.FirstOrDefault(k => k.Midi.SequenceEqual(midi)).Name;

    /// <summary>
    /// A tuning from its usual name ("standard", "drop D", "open G"…) or its notes from string 1
    /// to the lowest ("E4 B3 G3 D3 A2 D2"); null when not understood.
    /// </summary>
    public static IReadOnlyList<int>? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return Known[0].Midi;
        string key = text.Trim().ToLowerInvariant();
        foreach (var k in Known)
            if (k.Aliases.Contains(key) || k.Name.Equals(key, StringComparison.OrdinalIgnoreCase))
                return k.Midi;
        var notes = key.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries);
        if (notes.Length is < 4 or > 8)
            return null;
        var midi = new List<int>();
        foreach (var n in notes)
        {
            if (NoteNames.Parse(n) is not { } m)
                return null;
            midi.Add(m);
        }
        return midi;
    }

    /// <summary>"(E4 B3 G3 D3 A2 E2)" for alphaTex.</summary>
    public static string AlphaTex(IReadOnlyList<int> midi) => "(" + string.Join(' ', midi.Select(NoteNames.Name)) + ")";
}
