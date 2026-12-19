using System.Globalization;

namespace GuitarTeacher.Core.Localization;

/// <summary>
/// Lot 22: the language of the interface. French, English, German or Spanish, chosen in the
/// appearance panel or « as Windows » (Windows' language when it is one of the four, else English).
/// Applied once at start-up, before any window: every text comes from the resources of that culture.
/// </summary>
public static class Lang
{
    /// <summary>The setting that follows Windows.</summary>
    public const string System = "system";

    /// <summary>The languages of the app, in the order of the picker.</summary>
    public static IReadOnlyList<string> Codes { get; } = ["fr", "en", "de", "es"];

    /// <summary>Each language in its own words, for the picker.</summary>
    public static string NativeName(string code) => code switch
    {
        "fr" => "Français",
        "en" => "English",
        "de" => "Deutsch",
        "es" => "Español",
        _ => code,
    };

    /// <summary>The language a setting stands for: a known code as is, else Windows' language when supported, else English.</summary>
    public static string Resolve(string? choice, CultureInfo windows)
    {
        if (choice is not null && Codes.Contains(choice))
            return choice;
        return Codes.Contains(windows.TwoLetterISOLanguageName) ? windows.TwoLetterISOLanguageName : "en";
    }

    /// <summary>
    /// The culture of numbers and dates: Windows' own regional format when it is in that language
    /// (a Belgian or Swiss French keeps their format), else the language's usual country.
    /// </summary>
    public static CultureInfo FormatCulture(string code, CultureInfo windowsFormat)
    {
        if (windowsFormat.TwoLetterISOLanguageName == code && !windowsFormat.IsNeutralCulture)
            return windowsFormat;
        return CultureInfo.GetCultureInfo(code switch
        {
            "fr" => "fr-FR",
            "de" => "de-DE",
            "es" => "es-ES",
            _ => "en-US",
        });
    }

    /// <summary>
    /// Windows' display language and regional format, as the process started (read before
    /// <see cref="Apply"/> changes them; the installed UI culture would miss a language pack).
    /// </summary>
    public static CultureInfo WindowsDisplay { get; } = CultureInfo.CurrentUICulture;

    public static CultureInfo WindowsFormat { get; } = CultureInfo.CurrentCulture;

    /// <summary>The language in use, after <see cref="Apply"/>.</summary>
    public static string Current { get; private set; } = "fr";

    /// <summary>Sets the language of the texts and the format of numbers and dates for the whole process.</summary>
    /// <remarks>
    /// <paramref name="processWide"/> false only changes the calling thread (tests, which run in parallel).
    /// </remarks>
    public static void Apply(string? choice, bool processWide = true)
    {
        Current = Resolve(choice, WindowsDisplay);
        var ui = CultureInfo.GetCultureInfo(Current);
        var format = FormatCulture(Current, WindowsFormat);
        if (processWide)
        {
            CultureInfo.DefaultThreadCurrentUICulture = ui;
            CultureInfo.DefaultThreadCurrentCulture = format;
        }
        CultureInfo.CurrentUICulture = ui;
        CultureInfo.CurrentCulture = format;
    }

    /// <summary>A translated text with its values, formatted for the current culture.</summary>
    public static string F(string format, params object?[] args) => string.Format(CultureInfo.CurrentCulture, format, args);
}
