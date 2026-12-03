using Microsoft.Extensions.Hosting;

namespace ExoCode.Reviews;

/// <summary>Checks open reviews for new commits every two seconds.</summary>
public sealed class ReviewPoller(ReviewRegistry registry) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await registry.RefreshAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}
