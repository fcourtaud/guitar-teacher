namespace GuitarTeacher.Depot;

/// <summary>Where the depot reads its codes and writes what it receives, and its limits.</summary>
public sealed record DepotOptions
{
    /// <summary>One line per contributor: the SHA-256 of their code (hex) and their name.</summary>
    public string CodesFile { get; init; } = "/etc/depot/codes.txt";

    /// <summary>The sessions received, one folder per contributor.</summary>
    public string Folder { get; init; } = "/recus";

    public long MaxUploadBytes { get; init; } = 300L * 1024 * 1024;

    /// <summary>What a contributor may keep on the server before the developer collects it.</summary>
    public long QuotaBytes { get; init; } = 5L * 1024 * 1024 * 1024;

    public int UploadsPerHour { get; init; } = 30;

    /// <summary>Uncompressed size a session zip may claim (a zip bomb is refused).</summary>
    public long MaxUncompressedBytes { get; init; } = 2L * 1024 * 1024 * 1024;

    /// <summary>Settings from the environment (DEPOT_CODES, DEPOT_FOLDER), else the defaults.</summary>
    public static DepotOptions FromEnvironment()
    {
        var options = new DepotOptions();
        if (Environment.GetEnvironmentVariable("DEPOT_CODES") is { Length: > 0 } codes)
            options = options with { CodesFile = codes };
        if (Environment.GetEnvironmentVariable("DEPOT_FOLDER") is { Length: > 0 } folder)
            options = options with { Folder = folder };
        return options;
    }
}
