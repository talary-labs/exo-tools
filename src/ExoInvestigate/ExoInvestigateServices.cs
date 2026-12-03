using Exo.Platform.Conversations;
using ExoInvestigate.Investigations;
using ExoInvestigate.Kql;
using ExoInvestigate.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace ExoInvestigate;

public static class ExoInvestigateServices
{
    /// <summary>Registers the session, its KQL client with the engineer's Azure sign-in, the web server and the claim check.</summary>
    public static IServiceCollection AddExoInvestigate(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(new InsightsOptions());
        services.TryAddSingleton<IAzRunner, AzRunner>();
        services.TryAddSingleton<IAzureTokens>(provider => new AzCliTokens(provider.GetRequiredService<IAzRunner>(), provider.GetRequiredService<TimeProvider>()));
        services.TryAddSingleton<IKqlClient>(provider => new KqlClient(provider.GetRequiredService<IAzureTokens>()));
        services.AddSingleton<InsightsEvents>();
        services.AddSingleton<InsightsSession>();
        services.AddSingleton<IExoSessions>(provider => provider.GetRequiredService<InsightsSession>());
        services.AddSingleton<AgentFeedback>();
        services.AddSingleton<InsightsServer>();
        services.TryAddSingleton<IBrowserLauncher, BrowserLauncher>();
        services.AddHostedService<ClaimWatcher>();
        return services;
    }

    /// <summary>A host for the ExoInvestigate services that logs to stderr only.</summary>
    public static IHost BuildHost(Action<IServiceCollection>? configureServices = null) =>
        ExoHost.Build(services =>
        {
            services.AddExoInvestigate();
            configureServices?.Invoke(services);
        });
}

/// <summary>Checks now and then whether another session took ExoInvestigate over, so this one stops changing the state.</summary>
public sealed class ClaimWatcher(InsightsSession session, TimeProvider time) : BackgroundService
{
    public static readonly TimeSpan Tick = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Tick, time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            session.CheckClaim();
            if (session.TakenOver)
            {
                return;
            }
        }
    }
}
