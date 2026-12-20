using System.Text.Json.Serialization;

namespace GuitarTeacher.Core.Settings;

/// <summary>Audio choices remembered between sessions.</summary>
public sealed record AudioSettings
{
    public string? DeviceType { get; init; }
    public string? InputDevice { get; init; }
    public string? OutputDevice { get; init; }
    public int InputChannel { get; init; }
    /// <summary>0 = device default.</summary>
    public int SampleRate { get; init; }
    /// <summary>0 = device default.</summary>
    public int BufferSize { get; init; }
    public bool Monitoring { get; init; } = true;

    /// <summary>Calibrated round-trip latency (ms) per device configuration (see <see cref="DeviceKey"/>).</summary>
    public Dictionary<string, double> LatencyMs { get; init; } = [];

    /// <summary>Latency depends on the driver, devices, rate and buffer: one calibration per combination.</summary>
    public static string DeviceKey(string type, string input, string output, int sampleRate, int bufferSize) =>
        $"{type}|{input}|{output}|{sampleRate}|{bufferSize}";

    [JsonIgnore]
    public bool HasDevice => !string.IsNullOrEmpty(DeviceType) && !string.IsNullOrEmpty(InputDevice);
}

/// <summary>The effect plugin (Guitar Rig) and the sound chosen for each song.</summary>
public sealed record EffectSettings
{
    public const string GuitarRigPath = @"C:\Program Files\Common Files\VST3\Guitar Rig 7.vst3";

    public string PluginPath { get; init; } = GuitarRigPath;

    /// <summary>Load the plugin when the app starts (set when it was loaded last time).</summary>
    public bool LoadAtStartup { get; init; }

    // The sound of each song is kept in the history database (songs.guitar_rig_preset).
}

/// <summary>Lot 13: the VST3 instrument that plays the song ("Entendre la partition").</summary>
public sealed record InstrumentSettings
{
    public const string KontaktPath = @"C:\Program Files\Common Files\VST3\Kontakt 8.vst3";

    public string PluginPath { get; init; } = KontaktPath;

    /// <summary>Play the song with the instrument (loaded at start-up when its VST3 is there).</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>Its sound (the Kontakt library loaded, its amp): the plugin's state, kept in this file.</summary>
    public static string StatePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GuitarTeacher", "instrument.state");
}

/// <summary>The MCP server through which Claude edits the tablature open in the editor (lot 12).</summary>
public sealed record McpSettings
{
    public const int DefaultPort = 7337;

    public bool Enabled { get; init; } = true;

    /// <summary>Listened to on 127.0.0.1 only.</summary>
    public int Port { get; init; } = DefaultPort;
}

/// <summary>The tuner screen.</summary>
public sealed record TunerSettings
{
    /// <summary>Name of the tuning the strings are tuned to (see Tunings: "standard", "drop D"…).</summary>
    public string Tuning { get; init; } = "standard";
}

/// <summary>The playing settings of the song screen, kept from one song and one session to the next.</summary>
public sealed record PracticeSettings
{
    public int TempoPercent { get; init; } = 100;
    /// <summary>Name of the tolerance profile (Beginner, Normal…).</summary>
    public string Tolerance { get; init; } = "Normal";
    public bool Metronome { get; init; } = true;
    public bool CountIn { get; init; } = true;
    public bool WaitMode { get; init; }
    /// <summary>« Jouer accompagné »: the app plays the song while the player plays it.</summary>
    public bool Guide { get; init; }
    /// <summary>
    /// Lot 26: volume of the song played by the app, 0 to 100 % of the player's guitar level (see
    /// AccompanimentVolume). Replaces « GuideVolume », whose percentages were of another scale (the
    /// old value is not read: 5 % there was not 5 % here).
    /// </summary>
    public int AccompanimentVolume { get; init; } = GuitarTeacher.Core.Audio.AccompanimentVolume.Default;
    /// <summary>Lot 26: « Écouter le morceau » with the metronome's clicks.</summary>
    public bool ListenWithMetronome { get; init; }
    /// <summary>Fretboard shown in full screen.</summary>
    public bool FullScreenFretboard { get; init; } = true;
    /// <summary>Songs written with a capo are played without it (a few semitones lower).</summary>
    public bool WithoutCapo { get; init; }
    /// <summary>Lot 27: the tempo that rises in a loop as it is mastered (off by default).</summary>
    public GuitarTeacher.Core.Evaluation.TempoRampSettings TempoRamp { get; init; } = new();
}

public sealed record AppSettings
{
    public PracticeSettings Practice { get; init; } = new();
    public TunerSettings Tuner { get; init; } = new();
    public AudioSettings Audio { get; init; } = new();
    public EffectSettings Effect { get; init; } = new();
    public InstrumentSettings Instrument { get; init; } = new();
    public McpSettings Mcp { get; init; } = new();
    public AppearanceSettings Appearance { get; init; } = new();

    /// <summary>Lot 22: « fr », « en », « de », « es », or « system » (Windows' language when supported, else English).</summary>
    public string Language { get; init; } = GuitarTeacher.Core.Localization.Lang.System;

    /// <summary>The vision model that converts a sheet (« Modèle d'IA » screen). Keys are never kept here.</summary>
    public AiSettings Ai { get; init; } = new();

    /// <summary>Lot 20: updates checked on the publication server (can be turned off).</summary>
    public UpdateSettings Updates { get; init; } = new();

    /// <summary>Lot 17: null until chosen once; then the installed copy's default no longer applies.</summary>
    public ContributorSettings? Contributor { get; init; }

    /// <summary>Lot 25: the library's filter (tags, collection), kept from one start to the next.</summary>
    public LibraryViewSettings Library { get; init; } = new();
}

/// <summary>Lot 25: what the library screen shows.</summary>
public sealed record LibraryViewSettings
{
    /// <summary>The tags chosen in the filter (a song shows when it carries them all).</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>The collection shown, by name; null: every song.</summary>
    public string? Collection { get; init; }

    /// <summary>Only the songs without any tag (« Sans étiquette »), instead of tags chosen.</summary>
    public bool Untagged { get; init; }
}

/// <summary>
/// Lot 17, "mode contributeur": each session of the song screen is recorded for the developer.
/// Off until the player turns it on (lot 20; it was on by default in the teacher's USB delivery).
/// </summary>
public sealed record ContributorSettings
{
    public bool Enabled { get; init; }

    /// <summary>Lot 21: each session is sent to the developer's depot on its own (needs a contributor code).</summary>
    public bool AutoUpload { get; init; }

    /// <summary>Lot 21: sessions sent automatically so far (shown in the panel).</summary>
    public int Uploaded { get; init; }

    /// <summary>Lot 21: the depot's address; null = the project's site. Set for tests only.</summary>
    public string? UploadUrl { get; init; }
}

/// <summary>Lot 18: the base colour the whole theme is derived from (see <see cref="ThemePalette"/>).</summary>
public sealed record AppearanceSettings
{
    public string BaseColor { get; init; } = ThemePalette.DefaultBase;

    /// <summary>Dark, light, or as Windows.</summary>
    public ThemeMode Mode { get; init; } = ThemeMode.Dark;
}

/// <summary>Which service converts a sheet into a tablature.</summary>
public enum AiProvider
{
    /// <summary>An OpenAI-compatible router chosen by the user (its address and key).</summary>
    Router,
    /// <summary>The Anthropic API, with the user's own key.</summary>
    Anthropic,
}

/// <summary>
/// The « Modèle d'IA » screen: the service, the router's address and the model of each service.
/// The API keys are kept in the Windows credential manager, never in the settings file.
/// </summary>
public sealed record AiSettings
{
    /// <summary>Null until chosen: the router when one is configured, else the Anthropic API.</summary>
    public AiProvider? Provider { get; init; }

    public string? RouterUrl { get; init; }

    public string? RouterModel { get; init; }

    public string? AnthropicModel { get; init; }
}

/// <summary>
/// Lot 20: the app asks the publication server whether a newer version exists, at start-up and
/// every hour. Nothing else is sent. The player can turn it off; nothing is asked before the
/// privacy notice has been read once.
/// </summary>
public sealed record UpdateSettings
{
    public bool CheckForUpdates { get; init; } = true;

    /// <summary>The privacy notice (shown at the first start) has been read.</summary>
    public bool NoticeSeen { get; init; }

    /// <summary>The version of the last start of the installed copy: another one means an update,
    /// so « Nouveautés » is offered once.</summary>
    public string? LastVersion { get; init; }
}
