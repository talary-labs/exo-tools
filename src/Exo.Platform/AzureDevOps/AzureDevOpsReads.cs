using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Exo.Platform.AzureDevOps;

public static class AzureDevOpsReads
{
    /// <summary>Registers the az sign-in and the GET-only Azure DevOps web API.</summary>
    public static IServiceCollection AddAzureDevOpsReads(this IServiceCollection services)
    {
        services.TryAddSingleton<IAzRunner>(_ => new AzRunner());
        services.TryAddSingleton<IAzureDevOpsCredentials>(provider => new AzCliCredentials(provider.GetRequiredService<IAzRunner>()));
        services.TryAddSingleton<IAzureDevOpsWebApi>(provider => new AzureDevOpsWebApi(provider.GetRequiredService<IAzureDevOpsCredentials>()));
        return services;
    }

    /// <summary>Reads a GET's JSON with <paramref name="parse"/>, turning a body of the wrong shape into an <see cref="AzureDevOpsException"/>.</summary>
    public static T Parse<T>(Func<T> parse)
    {
        try
        {
            return parse();
        }
        catch (Exception exception) when (exception is KeyNotFoundException or InvalidOperationException or FormatException
                                              or System.Text.Json.JsonException)
        {
            throw new AzureDevOpsException(AzureDevOpsState.Error, $"Azure DevOps returned JSON in an unexpected shape: {exception.Message}");
        }
    }
}
