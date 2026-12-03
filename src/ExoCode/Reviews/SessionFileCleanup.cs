using Microsoft.Extensions.Hosting;

namespace ExoCode.Reviews;

/// <summary>Deletes the session files as soon as the process starts to stop.</summary>
public sealed class SessionFileCleanup(IHostApplicationLifetime lifetime, ReviewRegistry registry) : IHostedService
{
    private CancellationTokenRegistration stopping;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        stopping = lifetime.ApplicationStopping.Register(registry.DeleteSessionFiles);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        stopping.Dispose();
        registry.DeleteSessionFiles();
        return Task.CompletedTask;
    }
}
