namespace GuitarTeacher.Core.Songs;

/// <summary>
/// alphaTab keeps process-wide state (importer and renderer registries) that is not thread-safe:
/// concurrent loads fail with "Collection was modified". Every alphaTab call goes through this lock
/// (loading on the UI thread, rendering on a worker thread).
/// </summary>
public static class AlphaTabGate
{
    public static readonly Lock Lock = new();
}
