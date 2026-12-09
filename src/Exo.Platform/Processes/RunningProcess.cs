using System.ComponentModel;
using System.Diagnostics;

namespace Exo.Platform.Processes;

/// <summary>Whether the process that wrote a claim or session file still runs.</summary>
public static class RunningProcess
{
    /// <summary>
    /// Whether process <paramref name="pid"/> runs and started no later than <paramref name="writtenAt"/> (UTC); it says
    /// nothing about a server answering.
    /// </summary>
    public static bool Wrote(int pid, DateTime writtenAt)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            bool exited;
            try
            {
                exited = process.HasExited;
            }
            catch (Win32Exception)
            {
                // Windows does not let this user ask a protected or elevated process; only this program run elevated wrote the file.
                return IsThisProgram(process);
            }

            return !exited && !StartedAfter(process, writtenAt);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    private static bool IsThisProgram(Process process)
    {
        using var current = Process.GetCurrentProcess();
        return string.Equals(process.ProcessName, current.ProcessName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A process that started after the file was written only reuses the pid of the one that wrote it.</summary>
    private static bool StartedAfter(Process process, DateTime writtenAt)
    {
        try
        {
            return process.StartTime.ToUniversalTime() > DateTime.SpecifyKind(writtenAt, DateTimeKind.Utc).AddSeconds(1);
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or NotSupportedException)
        {
            return false;
        }
    }
}
