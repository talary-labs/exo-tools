using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ExoRelease.Release;

/// <summary>
/// Reads every repo of the session again on a timer: often while a change is watched, rarely when not. Only the process
/// that holds the saved state reads, so the other Claude sessions' copies stay idle.
/// </summary>
public sealed class ReleasePoller(ReleaseSession session, TimeProvider time, ILogger<ReleasePoller> logger) : BackgroundService
{
    public static readonly TimeSpan Tick = TimeSpan.FromSeconds(30);

    /// <summary>A repo with no open watch is read on every this many ticks.</summary>
    public const int IdleTicks = 4;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Tick, time);
        var tick = 0;
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            tick++;
            if (!session.Claimed)
            {
                continue;
            }

            session.CheckClaim();
            if (session.TakenOver)
            {
                return;
            }

            foreach (var repo in session.Repos)
            {
                var watched = session.Watches(repo.Id).Any(w => !w.Stopped);
                if (!watched && tick % IdleTicks != 0)
                {
                    continue;
                }

                try
                {
                    await session.RefreshAsync(repo.Id, stoppingToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogWarning(exception, "Refreshing {Repo} failed", repo.Name);
                }
            }
        }
    }
}
