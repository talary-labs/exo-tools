using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using ExoCode.AzureDevOps;
using ExoCode.Cli;
using ExoCode.Git;
using ExoCode.Reviews;
using ExoCode.Web;

namespace ExoCode;

public static class ExoCodeServices
{
    /// <summary>Registers the reviews and their comments, the git layer, the lazily started web server and the head poller.</summary>
    public static IServiceCollection AddExoCode(this IServiceCollection services)
    {
        services.AddSingleton<GitRunner>();
        services.AddSingleton<GitReader>();
        services.AddSingleton<ReviewBuilder>();
        services.AddSingleton<ReviewContentReader>();
        services.AddSingleton<ReviewEvents>();
        services.AddSingleton<ReviewPointers>();
        services.AddSingleton<ReviewExplanations>();
        services.AddSingleton<ReviewComments>();
        services.AddSingleton<FeedbackWaiter>();
        services.AddSingleton<ThreadReanchorer>();
        services.AddSingleton<PullRequestThreadPlacer>();
        services.AddSingleton<PullRequestSync>();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(new ReviewRegistryOptions());
        services.AddSingleton<BranchSessions>();
        services.AddSingleton<ReviewRegistry>();
        services.AddSingleton<ReviewServer>();
        services.AddSingleton<IReviewServer>(provider => provider.GetRequiredService<ReviewServer>());
        services.AddSingleton<IBrowserLauncher, BrowserLauncher>();
        services.TryAddSingleton<IFolderOpener, FolderOpener>();
        services.AddHostedService<ReviewPoller>();
        services.AddHostedService<SessionFileCleanup>();
        services.AddAzureDevOps();
        return services;
    }

    /// <summary>A host for the ExoCode services that logs to stderr only.</summary>
    public static IHost BuildHost(Action<IServiceCollection>? configureServices = null) =>
        ExoHost.Build(services =>
        {
            services.AddExoCode();
            configureServices?.Invoke(services);
        });
}
