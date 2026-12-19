namespace GuitarTeacher.App.Services;

/// <summary>
/// Command-line options, mainly for automated checks:
/// <c>--tab song|tuner|audio</c> opens a tab, <c>--open-song file.gp</c> loads a song,
/// <c>--simulate-input file.wav</c> plays a WAV as the guitar once the saved device is open,
/// <c>--play</c> starts playing the song (<c>--wait-mode</c>: waiting on each note),
/// <c>--calibrate</c> / <c>--verify</c> start the latency calibration,
/// <c>--import file.pdf</c> opens a sheet in the import tab,
/// <c>--full-screen</c> plays the opened song full screen (lot 18),
/// <c>--lang fr|en|de|es</c> shows the app in that language without keeping it (lot 22, read in Program).
/// </summary>
public sealed record CommandLineOptions(string? Tab, string? SimulateInput, string? OpenSong = null, bool Play = false,
                                        bool Calibrate = false, bool Verify = false, bool WaitMode = false)
{
    public string? Import { get; init; }

    /// <summary><c>--full-screen</c>: with <c>--open-song</c>, the song screen starts in its full-screen play mode.</summary>
    public bool FullScreen { get; init; }

    /// <summary><c>--demo-results</c> (Debug builds): made-up verdicts on the first notes, to look at their marks without a guitar.</summary>
    public bool DemoResults { get; init; }

    /// <summary><c>--theme #RRGGBB</c>: shows the app in the theme of that base colour, without keeping it.</summary>
    public string? Theme { get; init; }

    /// <summary><c>--theme-later #RRGGBB</c> (Debug builds): applies that theme 3 s after the window shows, to see it change live.</summary>
    public string? ThemeLater { get; init; }

    /// <summary><c>--convert</c>: with <c>--import</c>, starts the conversion (an API call).</summary>
    public bool Convert { get; init; }

    public static CommandLineOptions Parse(IReadOnlyList<string> args)
    {
        string? Value(string name)
        {
            int i = args.ToList().IndexOf(name);
            return i >= 0 && i + 1 < args.Count ? args[i + 1] : null;
        }
        return new CommandLineOptions(Value("--tab")?.ToLowerInvariant(), Value("--simulate-input"), Value("--open-song"),
                                      args.Contains("--play"), args.Contains("--calibrate"), args.Contains("--verify"),
                                      args.Contains("--wait-mode")) { Import = Value("--import"), Convert = args.Contains("--convert"), FullScreen = args.Contains("--full-screen"), DemoResults = args.Contains("--demo-results"), Theme = Value("--theme"), ThemeLater = Value("--theme-later") };
    }
}
