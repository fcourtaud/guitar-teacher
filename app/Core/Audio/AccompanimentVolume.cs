namespace GuitarTeacher.Core.Audio;

/// <summary>
/// Lot 26: the volume of the song played by the app (« Jouer accompagné », « Écouter le morceau »), from 0 to
/// 100 %. The engine's gain is relative to the player's own guitar (1: the guide's notes as loud as the
/// notes the player picks). The slider follows the ear, in decibels: 100 % is the guitar's level, every
/// 25 % is 10 dB less, and 0 % is off (no sound, nothing processed).
/// </summary>
public static class AccompanimentVolume
{
    /// <summary>Volume of a new installation: a little under the guitar (−8 dB).</summary>
    public const int Default = 80;

    /// <summary>Decibels from 100 % to 1 %: 1 % is about −40 dB under the guitar.</summary>
    public const double RangeDb = 40;

    /// <summary>The engine's gain for a volume: 0 at 0 %, 1 at 100 % (the player's guitar level).</summary>
    public static float Gain(int percent)
    {
        int p = Math.Clamp(percent, 0, 100);
        return p == 0 ? 0f : (float)Math.Pow(10, -RangeDb * (1 - p / 100.0) / 20);
    }

    /// <summary>The same volume in decibels under the guitar (0 at 100 %), null at 0 % (off).</summary>
    public static double? Decibels(int percent) => percent <= 0 ? null : -RangeDb * (1 - Math.Clamp(percent, 0, 100) / 100.0);
}
