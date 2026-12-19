using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using GuitarTeacher.Core.Settings;

namespace GuitarTeacher.App.Services;

/// <summary>
/// Lot 18: applies a <see cref="ThemePalette"/> while the app runs. Every brush of the theme is
/// recoloured in place (markup refers to the same brush objects, so screens follow at once), the
/// Fluent variant and accent too; controls that draw themselves read <see cref="Current"/>.
/// "As Windows" follows the system's light or dark mode, live.
/// </summary>
public static class ThemeService
{
    private static string baseColor = ThemePalette.DefaultBase;
    private static ThemeMode mode = ThemeMode.Dark;
    private static bool followingSystem;

    public static ThemePalette Current { get; private set; } = ThemePalette.Default;

    /// <summary>Raised after a new palette is applied (the score is drawn again in its ink).</summary>
    public static event Action? Changed;

    public static Color ToColor(Rgb c) => Color.FromRgb(c.R, c.G, c.B);

    /// <summary>The player's choice: a base colour and a mode.</summary>
    public static void Choose(string baseHex, ThemeMode chosenMode)
    {
        baseColor = baseHex;
        mode = chosenMode;
        if (chosenMode == ThemeMode.System && !followingSystem && Application.Current?.PlatformSettings is { } platform)
        {
            followingSystem = true;
            platform.ColorValuesChanged += (_, _) =>
            {
                if (mode == ThemeMode.System)
                    Avalonia.Threading.Dispatcher.UIThread.Post(() => Apply(ThemePalette.From(baseColor, SystemIsLight())));
            };
        }
        Apply(ThemePalette.From(baseHex, chosenMode switch
        {
            ThemeMode.Light => true,
            ThemeMode.System => SystemIsLight(),
            _ => false,
        }));
    }

    private static bool SystemIsLight() =>
        Application.Current?.PlatformSettings?.GetColorValues().ThemeVariant == PlatformThemeVariant.Light;

    public static void Apply(ThemePalette palette)
    {
        Current = palette;
        if (Application.Current is { } app)
        {
            var variant = palette.IsLight ? ThemeVariant.Light : ThemeVariant.Dark;
            foreach (var (key, color) in Map(palette))
            {
                if (app.Resources.TryGetResource(key, null, out var value) && value is SolidColorBrush brush)
                    brush.Color = ToColor(color);
                else
                    System.Diagnostics.Debug.Fail($"Theme brush {key} missing from App.axaml");
            }
            foreach (var style in app.Styles)
                if (style is FluentTheme fluent && fluent.Palettes.TryGetValue(variant, out var colors))
                {
                    colors.Accent = ToColor(palette.Accent);
                    colors.RegionColor = ToColor(palette.Page);
                    colors.AltHigh = ToColor(palette.Page);
                    colors.ChromeLow = ToColor(palette.Page);
                    colors.ChromeMediumLow = ToColor(palette.Card);
                }
            app.RequestedThemeVariant = variant;
        }
        Changed?.Invoke();
    }

    /// <summary>Which colour of the palette each brush of App.axaml takes.</summary>
    public static IEnumerable<(string Key, Rgb Color)> Map(ThemePalette p) =>
    [
        ("GtPage", p.Page), ("GtCellule", p.Page), ("GtBackground", p.Page), ("GtRail", p.Rail),
        ("GtCarte", p.Card), ("GtCarteHaute", p.Raised), ("GtSurface", p.Chip),
        ("GtText", p.Text), ("GtTitle", p.Title), ("GtLabel", p.Label), ("GtMuted", p.Muted), ("GtFaint", p.Faint),
        ("GtDivider", p.Border), ("GtRowDivider", p.Border), ("GtDividerFort", p.StrongBorder), ("GtBorder", p.StrongBorder),
        ("GtHoverBorder", p.HoverBorder), ("GtWash", p.Wash),
        ("GtAccent", p.Accent), ("GtAccent600", p.Accent), ("GtAccentLisible600", p.AccentInk), ("GtAccentInk", p.AccentInk),
        ("GtAccent800", p.AccentHover), ("GtAccent700", p.AccentPressed), ("GtAccent100", p.AccentSoft), ("GtAccent200", p.AccentSofter),
        ("GtOnAccent", p.OnAccent), ("GtInfoFond", p.AccentSoft), ("GtInfoBord", p.AccentLine),
        ("GtOkFond", p.RightGround), ("GtOkBord", p.RightBorder), ("GtOkEncre", p.RightNote), ("GtNoteJuste", p.RightNote), ("GtOk", p.RightNote),
        ("GtErreurFond", p.WrongGround), ("GtErreurBord", p.WrongNote), ("GtDanger", p.WrongNote), ("GtNoteFausse", p.WrongNote), ("GtError", p.WrongNote),
        ("GtNoteDecalee", p.TimingNote), ("GtNoteOubliee", p.MissedNote),
        ("CheckBoxCheckGlyphForegroundChecked", p.OnAccent), ("CheckBoxCheckGlyphForegroundCheckedPointerOver", p.OnAccent),
        ("CheckBoxCheckGlyphForegroundCheckedPressed", p.OnAccent),
        ("ToggleSwitchKnobFillOn", p.IsLight ? p.Card : p.Title), ("ToggleSwitchKnobFillOnPointerOver", p.IsLight ? p.Card : p.Title),
        ("ToggleSwitchKnobFillOnPressed", p.IsLight ? p.Card : p.Title),
    ];
}
