using System.Globalization;

namespace GuitarTeacher.Depot;

/// <summary>
/// Writes the sessions received, one folder per contributor: a hidden « .part » file while it
/// arrives, renamed once checked, so the developer never collects half a session. Files are
/// readable and removable by the group of the folder (the SFTP account that collects them).
/// </summary>
public sealed class ContributorStore(string root)
{
    private const UnixFileMode FolderMode =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
        UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute | UnixFileMode.SetGroup;

    private const UnixFileMode PartMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead;

    public string FolderOf(string contributor) => Path.Combine(root, contributor);

    /// <summary>Bytes kept for this contributor (sessions not collected yet).</summary>
    public long SizeOf(string contributor)
    {
        var folder = new DirectoryInfo(FolderOf(contributor));
        return folder.Exists ? folder.EnumerateFiles("*", SearchOption.TopDirectoryOnly).Sum(f => f.Length) : 0;
    }

    /// <summary>A new, empty « .part » file to receive into.</summary>
    public FileStream CreatePart(string contributor, out string partPath)
    {
        string folder = FolderOf(contributor);
        if (OperatingSystem.IsWindows())
            Directory.CreateDirectory(folder);
        else
        {
            // The process umask (022) strips the group's write bit at creation: set the mode
            // afterwards, so that the collecting account can remove what it has fetched.
            Directory.CreateDirectory(folder, FolderMode);
            if (File.GetUnixFileMode(folder) != FolderMode)
                File.SetUnixFileMode(folder, FolderMode);
        }
        partPath = Path.Combine(folder, $".{Guid.NewGuid():N}.part");
        var options = new FileStreamOptions { Mode = System.IO.FileMode.CreateNew, Access = FileAccess.Write, Options = FileOptions.Asynchronous };
        if (!OperatingSystem.IsWindows())
            options.UnixCreateMode = PartMode;
        return new FileStream(partPath, options);
    }

    /// <summary>Gives the checked file its final name, « yyyyMMdd-HHmmss-n.zip », and returns it.</summary>
    public string Keep(string contributor, string partPath, DateTimeOffset receivedAt)
    {
        string stamp = receivedAt.UtcDateTime.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        for (int n = 1; ; n++)
        {
            string target = Path.Combine(FolderOf(contributor), $"{stamp}-{n}.zip");
            try
            {
                File.Move(partPath, target, overwrite: false);
                return target;
            }
            catch (IOException) when (File.Exists(target))
            {
                // Two sessions in the same second: next number.
            }
        }
    }

    public static void Discard(string partPath)
    {
        try
        {
            File.Delete(partPath);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
