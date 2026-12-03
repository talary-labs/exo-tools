using Exo.Platform.Conversations;
using ExoRelease.AzureDevOps;
using ExoRelease.Git;
using ExoRelease.Release;
using ExoRelease.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace ExoRelease;

public static class ExoReleaseServices
{
    /// <summary>Registers the session, its Azure DevOps and git reads, the web server and the refresh loop.</summary>
    public static IServiceCollection AddExoRelease(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(new ReleaseOptions());
        services.AddAzureDevOpsReads();
        services.TryAddSingleton<GitRunner>();
        services.TryAddSingleton<IRepoGit, RepoGit>();
        services.TryAddSingleton<IPipelineClient, PipelineClient>();
        services.AddSingleton<ReleaseEvents>();
        services.AddSingleton<ReleaseSession>();
        services.AddSingleton<IExoSessions>(provider => provider.GetRequiredService<ReleaseSession>());
        services.AddSingleton<AgentFeedback>();
        services.AddSingleton<ReleaseServer>();
        services.TryAddSingleton<IBrowserLauncher, BrowserLauncher>();
        services.AddHostedService<ReleasePoller>();
        return services;
    }

    /// <summary>A host for the ExoRelease services that logs to stderr only.</summary>
    public static IHost BuildHost(Action<IServiceCollection>? configureServices = null) =>
        ExoHost.Build(services =>
        {
            services.AddExoRelease();
            configureServices?.Invoke(services);
        });
}
