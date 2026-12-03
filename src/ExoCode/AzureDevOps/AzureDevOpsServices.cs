using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ExoCode.Git;

namespace ExoCode.AzureDevOps;

public static class AzureDevOpsServices
{
    /// <summary>Registers the az sign-in, the Azure DevOps web API and the pull request thread reader.</summary>
    public static IServiceCollection AddAzureDevOps(this IServiceCollection services)
    {
        services.TryAddSingleton<GitRunner>();
        services.AddAzureDevOpsReads();
        services.AddSingleton<AzureDevOpsClient>();
        services.AddSingleton<IAzureDevOpsReader, AzureDevOpsReader>();
        return services;
    }
}
