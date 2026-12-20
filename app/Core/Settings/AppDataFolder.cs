namespace GuitarTeacher.Core.Settings;

/// <summary>
/// Where the app keeps the history database and its settings: %APPDATA%\GuitarTeacher, unless the
/// GUITAR_TEACHER_DATA variable names another folder (lot 25, for the developer: screen checks on a
/// copy of the data, beside the player's own copy of the app).
/// </summary>
public static class AppDataFolder
{
    public const string Variable = "GUITAR_TEACHER_DATA";

    public static string Root { get; } = Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } folder
        ? System.IO.Path.GetFullPath(folder)
        : System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GuitarTeacher");

    /// <summary>The data are elsewhere than the player's: this copy of the app runs beside the other.</summary>
    public static bool IsRedirected => Environment.GetEnvironmentVariable(Variable) is { Length: > 0 };
}
