namespace GuitarTeacher.Core.Localization;

/// <summary>
/// Lot 22: the help of each screen is a page of the web site, in the language of the app
/// (French at the root, the other languages under /en/, /de/ and /es/).
/// </summary>
public static class HelpLinks
{
    public const string Site = "https://guitar-teacher.cheapbutsmart.com";

    /// <summary>The help page of a screen, by its tab name (« song », « tuner »…); the help's index otherwise.</summary>
    public static string Page(string tabName) => tabName switch
    {
        "song" => "jouer.html",
        "tuner" => "accorder.html",
        "audio" => "audio.html",
        "history" => "progression.html",
        "import" or "ai" => "pdf.html",
        "record" => "enregistrer.html",
        "rhythm" => "rythme.html",
        _ => "index.html",
    };

    /// <summary>« / » for French, « /en/ », « /de/ », « /es/ » for the others.</summary>
    public static string Prefix(string language) => language is "en" or "de" or "es" ? $"/{language}/" : "/";

    public static string Url(string tabName, string language) => $"{Site}{Prefix(language)}aide/{Page(tabName)}";

    /// <summary>The « Nouveautés » page: what changed in each version.</summary>
    public static string WhatsNew(string language) => $"{Site}{Prefix(language)}aide/nouveautes.html";
}
