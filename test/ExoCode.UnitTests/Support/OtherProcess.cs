using System.Diagnostics;

namespace ExoCode.UnitTests.Support;

/// <summary>A running process other than the test process, standing in for another ExoCode session.</summary>
public sealed class OtherProcess : IDisposable
{
    // Reads its standard input until it is closed, so it runs for as long as the test needs it.
    private readonly Process process = Process.Start(new ProcessStartInfo("git", "cat-file --batch")
    {
        RedirectStandardInput = true,
        RedirectStandardOutput = true,
        UseShellExecute = false,
    })!;

    public int Pid => process.Id;

    /// <summary>Writes the session file another session would write for <paramref name="reviewId"/>.</summary>
    public void Holds(string sessionPath, string reviewId) =>
        ExoCode.Reviews.SessionFile.Write(
            sessionPath, new ExoCode.Reviews.SessionInfo(1, Pid, 1, "other-token", reviewId, DateTime.UtcNow));

    public void Dispose()
    {
        process.StandardInput.Close();
        if (!process.WaitForExit(5000))
        {
            process.Kill();
        }

        process.Dispose();
    }
}
