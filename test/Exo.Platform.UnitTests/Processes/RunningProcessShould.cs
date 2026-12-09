using System.Diagnostics;
using Exo.Platform.Processes;

namespace Exo.Platform.UnitTests.Processes;

public sealed class RunningProcessShould
{
    public static bool IsWindows => OperatingSystem.IsWindows();

    [Fact]
    public void SayTheProcessRuns_WhenItWroteTheFile()
    {
        RunningProcess.Wrote(Environment.ProcessId, DateTime.UtcNow).ShouldBeTrue();
    }

    [Fact]
    public void SayItDoesNotRun_WhenTheProcessStartedAfterTheFileWasWritten()
    {
        RunningProcess.Wrote(Environment.ProcessId, new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc)).ShouldBeFalse();
    }

    [Fact]
    public void SayItDoesNotRun_WhenNoProcessHasThePid()
    {
        using var ended = Process.Start(new ProcessStartInfo("dotnet", "--version") { RedirectStandardOutput = true })!;
        ended.WaitForExit();

        RunningProcess.Wrote(ended.Id, DateTime.UtcNow).ShouldBeFalse();
    }

    [Fact(SkipUnless = nameof(IsWindows), Skip = "Only Windows refuses to answer about another user's process.")]
    public void NotFail_WhenThePidBelongsToAProcessThisUserMayNotAsk()
    {
        using var system = Process.GetProcessesByName("csrss").First();

        // An elevated test run may ask the process, so only the old file date makes the answer the same for every user.
        RunningProcess.Wrote(system.Id, new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc)).ShouldBeFalse();
    }
}
