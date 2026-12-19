using GuitarTeacher.Core.Resources;
using GuitarTeacher.Core.Localization;
namespace GuitarTeacher.Core.Audio;

/// <summary>The ready-made guitar sounds of the song screen (lot 14).</summary>
public enum GuitarSound
{
    Clean,
    Crunch,
    Distortion,
    Lead,
}

/// <summary>
/// Lot 14: a few simple Guitar Rig sounds, each one a factory rack preset of Guitar Rig 7 Player
/// ("LE" folder: every component is in Player; other presets lose theirs, see docs/lots/LOT-14.md),
/// and the one that suits a song, from the instrument its score asks for.
/// </summary>
public static class GuitarSounds
{
    public static string PresetFolder { get; } =
        @"C:\Program Files\Common Files\Native Instruments\Guitar Rig 7\Rack Presets\LE\Factory Selection";

    public static IReadOnlyList<GuitarSound> All { get; } = Enum.GetValues<GuitarSound>();

    public static string Label(GuitarSound sound) => sound switch
    {
        GuitarSound.Clean => CoreText.GuitarSounds_Clair,
        GuitarSound.Crunch => CoreText.GuitarSounds_Crunch,
        GuitarSound.Distortion => CoreText.GuitarSounds_Sature,
        GuitarSound.Lead => CoreText.GuitarSounds_Solo,
        _ => sound.ToString(),
    };

    /// <summary>The factory rack preset behind each sound (file name without .ngrr).</summary>
    public static string PresetName(GuitarSound sound) => sound switch
    {
        GuitarSound.Clean => "Simple Guitar Tone",       // Jump clean, compressor, reverb
        GuitarSound.Crunch => "Rockin' Jump (HB)",       // Jump crunch, reverb
        GuitarSound.Distortion => "Massive Wall Of Rock", // Skreamer into Jump, reverb
        GuitarSound.Lead => "Solo Seeker",               // Fire Seeker, delay
        _ => throw new ArgumentOutOfRangeException(nameof(sound)),
    };

    public static string PresetPath(GuitarSound sound, string? folder = null) =>
        Path.Combine(folder ?? PresetFolder, PresetName(sound) + ".ngrr");

    /// <summary>
    /// The sound for a score track, from its General MIDI program (24-31 are the guitars) and its
    /// name: overdriven → crunch, distortion → saturé, or solo when the track is named so;
    /// acoustic, jazz, clean and anything else → clair.
    /// </summary>
    public static GuitarSound ForTrack(int midiProgram, string? trackName)
    {
        string name = (trackName ?? "").ToLowerInvariant();
        bool lead = name.Contains("lead") || name.Contains("solo");
        bool distortedName = name.Contains("dist") || name.Contains("satur") || name.Contains("heavy") || name.Contains("metal");
        bool crunchName = name.Contains("overdrive") || name.Contains("crunch") || name.Contains("drive");
        return midiProgram switch
        {
            30 or 31 => lead ? GuitarSound.Lead : GuitarSound.Distortion,
            29 => lead ? GuitarSound.Lead : GuitarSound.Crunch,
            _ when distortedName => lead ? GuitarSound.Lead : GuitarSound.Distortion,
            _ when crunchName => GuitarSound.Crunch,
            _ => GuitarSound.Clean,
        };
    }
}
