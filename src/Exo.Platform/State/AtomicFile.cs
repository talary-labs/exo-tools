namespace Exo.Platform.State;

/// <summary>Writes files so a reader or a crash sees either the old content or the new, never half a file.</summary>
public static class AtomicFile
{
    private const int MoveAttempts = 10;

    /// <summary>Writes <paramref name="text"/> through a temporary file and a move, retrying while Windows holds the file.</summary>
    public static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
        File.WriteAllText(temporaryPath, text);

        // A virus scanner or indexer can hold the file just written for a moment.
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(temporaryPath, path, overwrite: true);
                return;
            }
            catch (Exception exception) when (exception is UnauthorizedAccessException or IOException && attempt < MoveAttempts)
            {
                Thread.Sleep(TimeSpan.FromMilliseconds(20 * attempt));
            }
        }
    }
}
