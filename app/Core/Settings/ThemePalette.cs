using System.Globalization;
using GuitarTeacher.Core.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.Core.Settings;

/// <summary>A colour as 8-bit red, green, blue.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    public static Rgb Parse(string hex)
    {
        string h = hex.Trim().TrimStart('#');
        if (h.Length != 6 || !uint.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint value))
            throw new FormatException(Lang.F(CoreText.ThemePalette_CouleurAttenduRrvvbb, hex));
        return new Rgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);
    }

    public static bool TryParse(string? hex, out Rgb color)
    {
        color = default;
        if (hex is null)
            return false;
        try
        {
            color = Parse(hex);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public string Hex => $"#{R:X2}{G:X2}{B:X2}";

    public override string ToString() => Hex;

    /// <summary>Relative luminance (WCAG 2).</summary>
    public double Luminance
    {
        get
        {
            static double Channel(byte c)
            {
                double v = c / 255.0;
                return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            }
            return 0.2126 * Channel(R) + 0.7152 * Channel(G) + 0.0722 * Channel(B);
        }
    }

    /// <summary>WCAG contrast ratio between two colours (1 to 21).</summary>
    public static double Contrast(Rgb a, Rgb b)
    {
        double la = a.Luminance, lb = b.Luminance;
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    /// <summary>Hue (0-360), saturation and lightness (0-1).</summary>
    public (double H, double S, double L) ToHsl()
    {
        double r = R / 255.0, g = G / 255.0, b = B / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
        double l = (max + min) / 2, d = max - min, h = 0, s = 0;
        if (d > 0)
        {
            s = d / (1 - Math.Abs(2 * l - 1));
            h = max == r ? (g - b) / d % 6 : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
            h = (h * 60 + 360) % 360;
        }
        return (h, s, l);
    }

    public static Rgb FromHsl(double h, double s, double l)
    {
        h = (h % 360 + 360) % 360;
        s = Math.Clamp(s, 0, 1);
        l = Math.Clamp(l, 0, 1);
        double c = (1 - Math.Abs(2 * l - 1)) * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = l - c / 2;
        (double r, double g, double b) = h switch
        {
            < 60 => (c, x, 0.0),
            < 120 => (x, c, 0.0),
            < 180 => (0.0, c, x),
            < 240 => (0.0, x, c),
            < 300 => (x, 0.0, c),
            _ => (c, 0.0, x),
        };
        static byte Byte(double v) => (byte)Math.Clamp(Math.Round(v * 255), 0, 255);
        return new Rgb(Byte(r + m), Byte(g + m), Byte(b + m));
    }
}


/// <summary>Lot 18: dark, light, or as Windows (follows the system, live).</summary>
[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<ThemeMode>))]
public enum ThemeMode
{
    Dark,
    Light,
    System,
}

/// <summary>
/// Lot 18: the whole theme derived from one base colour chosen by the player, dark or light. The
/// accent is the base itself for what is filled with it (buttons, the awaited note); text and
/// lines in the accent use <see cref="AccentInk"/>, a variant that reads on the grounds. Grounds,
/// surfaces, borders and text are tints of the base's hue with little saturation. The colours of
/// the verdicts are landmarks: fixed per mode, unless the base comes too close to one of them,
/// which then changes tone to stay distinct. Text keeps a 4.5:1 contrast in both modes.
/// </summary>
public sealed record ThemePalette
{
    /// <summary>The amber of the "stage" design (an amp's pilot light).</summary>
    public const string DefaultBase = "#F2A541";

    /// <summary>Ready-made bases offered by the picker.</summary>
    public static IReadOnlyList<(string Name, string Hex)> Presets { get; } =
    [
        ("Ambre", "#F2A541"), ("Cuivre", "#D9774A"), ("Framboise", "#E0577D"), ("Violet", "#A98BF0"),
        ("Bleu", "#5EA8F2"), ("Sarcelle", "#3CC2C2"), ("Sauge", "#9BC48A"), ("Ivoire", "#E8DCC4"),
    ];

    public static readonly Rgb Right = Rgb.Parse("#7CD4A8");
    public static readonly Rgb Wrong = Rgb.Parse("#FF7A6B");
    public static readonly Rgb Timing = Rgb.Parse("#F2A541");
    public static readonly Rgb RightOnLight = Rgb.Parse("#1F8A5B");
    public static readonly Rgb WrongOnLight = Rgb.Parse("#D6453A");

    /// <summary>Below this hue distance (degrees) a verdict colour is moved away from the base.</summary>
    public const double HueGuard = 25;

    public required bool IsLight { get; init; }
    public required Rgb Base { get; init; }
    public required Rgb Page { get; init; }
    public required Rgb Rail { get; init; }
    public required Rgb Card { get; init; }
    public required Rgb Raised { get; init; }
    public required Rgb Chip { get; init; }
    public required Rgb Border { get; init; }
    public required Rgb StrongBorder { get; init; }
    public required Rgb HoverBorder { get; init; }
    /// <summary>A faint wash over a ground (hover): white on dark, the title ink on light.</summary>
    public required Rgb Wash { get; init; }
    public required Rgb Text { get; init; }
    public required Rgb Title { get; init; }
    public required Rgb Label { get; init; }
    public required Rgb Muted { get; init; }
    public required Rgb Faint { get; init; }
    public required Rgb Accent { get; init; }
    /// <summary>Text and lines in the accent colour, readable on the grounds (the base itself on dark).</summary>
    public required Rgb AccentInk { get; init; }
    public required Rgb AccentHover { get; init; }
    public required Rgb AccentPressed { get; init; }
    public required Rgb AccentSoft { get; init; }
    public required Rgb AccentSofter { get; init; }
    public required Rgb AccentLine { get; init; }
    public required Rgb OnAccent { get; init; }
    public required Rgb RightNote { get; init; }
    public required Rgb WrongNote { get; init; }
    public required Rgb TimingNote { get; init; }
    public required Rgb MissedNote { get; init; }
    public required Rgb RightGround { get; init; }
    public required Rgb RightBorder { get; init; }
    public required Rgb WrongGround { get; init; }

    /// <summary>Ink of the score drawn by alphaTab on the card.</summary>
    public required Rgb StaffLine { get; init; }
    public required Rgb BarLine { get; init; }

    public static ThemePalette Default { get; } = From(DefaultBase);

    /// <summary>The palette of a base colour (#RRGGBB); an unreadable one gives the default amber.</summary>
    public static ThemePalette From(string? baseHex, bool light = false) =>
        From(Rgb.TryParse(baseHex, out var color) ? color : Rgb.Parse(DefaultBase), light);

    public static ThemePalette From(Rgb baseColor, bool light = false) => light ? Light(baseColor) : Dark(baseColor);

    private static ThemePalette Dark(Rgb baseColor)
    {
        var (h, s, l) = baseColor.ToHsl();
        double k = Math.Min(1, s / 0.6); // a greyish base gives grey grounds
        Rgb Tint(double sat, double light) => Rgb.FromHsl(h, sat * k, light);

        var page = Tint(0.18, 0.07);
        var card = Tint(0.22, 0.085);
        var raised = Tint(0.18, 0.11);
        Rgb[] grounds = [page, card, raised];

        // Moved away from the base's lightness: lighter for a mid or dark base, deeper for a light one.
        bool Near(Rgb verdict) => s > 0.25 && HueDistance(h, verdict.ToHsl().H) < HueGuard;
        Rgb Apart(Rgb verdict)
        {
            var (vh, vs, _) = verdict.ToHsl();
            return l < 0.68 ? Rgb.FromHsl(vh, Math.Max(vs, 0.55), Math.Max(0.82, l + 0.25)) : Rgb.FromHsl(vh, Math.Max(vs, 0.55), Math.Max(0.42, l - 0.3));
        }

        return new ThemePalette
        {
            IsLight = false,
            Base = baseColor,
            Page = page,
            Rail = Tint(0.15, 0.05),
            Card = card,
            Raised = raised,
            Chip = Tint(0.17, 0.125),
            Border = Tint(0.17, 0.14),
            StrongBorder = Tint(0.18, 0.19),
            HoverBorder = Tint(0.16, 0.30),
            Wash = new Rgb(255, 255, 255),
            // Text tinted by the hue, lightened until it reads on every ground.
            Text = Readable(x => Tint(0.33, x), 0.87, +1, grounds),
            Title = Readable(x => Tint(0.6, x), 0.93, +1, grounds),
            Label = Readable(x => Tint(0.25, x), 0.80, +1, grounds),
            Muted = Readable(x => Tint(0.14, x), 0.66, +1, grounds),
            Faint = Tint(0.1, 0.5),
            Accent = baseColor,
            AccentInk = grounds.All(g => Rgb.Contrast(baseColor, g) >= 4.5) ? baseColor : Readable(x => Rgb.FromHsl(h, s, x), l, +1, grounds),
            AccentHover = Rgb.FromHsl(h, s, Math.Min(0.92, l + 0.07)),
            AccentPressed = Rgb.FromHsl(h, s, Math.Max(0.2, l - 0.07)),
            AccentSoft = Rgb.FromHsl(h, 0.26 * k + 0.05, 0.13),
            AccentSofter = Rgb.FromHsl(h, 0.3 * k + 0.05, 0.17),
            AccentLine = Rgb.FromHsl(h, 0.48 * k + 0.1, 0.24),
            OnAccent = InkOn(baseColor, Tint(0.37, 0.07)),
            RightNote = Near(Right) ? Apart(Right) : Right,
            WrongNote = Near(Wrong) ? Apart(Wrong) : Wrong,
            // The default amber is also the timing colour: that pairing is the design, not a clash.
            TimingNote = Near(Timing) && !SameHue(baseColor, Timing) ? Apart(Timing) : Timing,
            MissedNote = Tint(0.1, 0.55),
            RightGround = Rgb.FromHsl(150, 0.25, 0.15),
            RightBorder = Rgb.FromHsl(150, 0.31, 0.27),
            WrongGround = Rgb.FromHsl(8, 0.35, 0.16),
            StaffLine = Tint(0.15, 0.30),
            BarLine = Tint(0.15, 0.42),
        };
    }

    private static ThemePalette Light(Rgb baseColor)
    {
        var (h, s, l) = baseColor.ToHsl();
        double k = Math.Min(1, s / 0.6);
        Rgb Tint(double sat, double light) => Rgb.FromHsl(h, sat * k, light);

        var page = Tint(0.30, 0.96);
        var card = Tint(0.35, 0.99);
        var raised = Tint(0.25, 0.92);
        Rgb[] grounds = [page, card, raised];

        // On light grounds every verdict is dark enough to read; near the base it changes tone.
        bool Near(Rgb verdict) => s > 0.25 && HueDistance(h, verdict.ToHsl().H) < HueGuard;
        Rgb Ink(Rgb color) => Readable(x => Rgb.FromHsl(color.ToHsl().H, color.ToHsl().S, x), color.ToHsl().L, -1, grounds);
        var accentLine = Rgb.FromHsl(h, Math.Max(0.5, s) * k + 0.1, 0.35);

        return new ThemePalette
        {
            IsLight = true,
            Base = baseColor,
            Page = page,
            Rail = Tint(0.25, 0.93),
            Card = card,
            Raised = raised,
            Chip = Tint(0.22, 0.89),
            Border = Tint(0.18, 0.88),
            StrongBorder = Tint(0.18, 0.80),
            HoverBorder = Tint(0.16, 0.62),
            Wash = Tint(0.25, 0.08),
            // Text darkened until it reads on every ground.
            Text = Readable(x => Tint(0.20, x), 0.15, -1, grounds),
            Title = Readable(x => Tint(0.25, x), 0.08, -1, grounds),
            Label = Readable(x => Tint(0.18, x), 0.25, -1, grounds),
            Muted = Readable(x => Tint(0.10, x), 0.38, -1, grounds),
            Faint = Tint(0.1, 0.55),
            Accent = baseColor,
            AccentInk = Ink(accentLine),
            AccentHover = Rgb.FromHsl(h, s, Math.Max(0.2, l - 0.06)),
            AccentPressed = Rgb.FromHsl(h, s, Math.Max(0.15, l - 0.12)),
            AccentSoft = Rgb.FromHsl(h, 0.6 * k + 0.1, 0.90),
            AccentSofter = Rgb.FromHsl(h, 0.6 * k + 0.1, 0.85),
            AccentLine = accentLine,
            OnAccent = InkOn(baseColor, Tint(0.37, 0.07)),
            RightNote = Ink(Near(RightOnLight) ? Rgb.FromHsl(150, 0.7, 0.24) : RightOnLight),
            WrongNote = Ink(Near(WrongOnLight) ? Rgb.FromHsl(6, 0.7, 0.38) : WrongOnLight),
            TimingNote = Ink(Rgb.FromHsl(34, 0.85, 0.36)),
            MissedNote = Tint(0.1, 0.55),
            RightGround = Rgb.FromHsl(150, 0.45, 0.92),
            RightBorder = Rgb.FromHsl(150, 0.35, 0.65),
            WrongGround = Rgb.FromHsl(8, 0.75, 0.95),
            StaffLine = Tint(0.15, 0.72),
            BarLine = Tint(0.15, 0.55),
        };
    }

    /// <summary>Ink on a fill of the accent: the dark tint or white, whichever reads (black as a last resort).</summary>
    private static Rgb InkOn(Rgb fill, Rgb dark)
    {
        var white = new Rgb(255, 255, 255);
        var ink = Rgb.Contrast(dark, fill) >= Rgb.Contrast(white, fill) ? dark : white;
        if (Rgb.Contrast(ink, fill) < 4.5)
            ink = Rgb.Contrast(new Rgb(0, 0, 0), fill) >= Rgb.Contrast(white, fill) ? new Rgb(0, 0, 0) : white;
        return ink;
    }

    /// <summary>
    /// Moves a colour's lightness from <paramref name="start"/> (up for +1, down for −1) until it
    /// reads (4.5:1) on all the grounds.
    /// </summary>
    private static Rgb Readable(Func<double, Rgb> at, double start, int direction, IReadOnlyList<Rgb> grounds)
    {
        for (double light = start; light is >= 0 and <= 1; light += 0.01 * direction)
        {
            var color = at(light);
            if (grounds.All(g => Rgb.Contrast(color, g) >= 4.5))
                return color;
        }
        return direction > 0 ? new Rgb(255, 255, 255) : new Rgb(0, 0, 0);
    }

    public static double HueDistance(double a, double b)
    {
        double d = Math.Abs(a - b) % 360;
        return Math.Min(d, 360 - d);
    }

    private static bool SameHue(Rgb a, Rgb b) => HueDistance(a.ToHsl().H, b.ToHsl().H) < 1;
}
