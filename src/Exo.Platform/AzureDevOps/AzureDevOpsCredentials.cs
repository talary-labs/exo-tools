using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Exo.Platform.AzureDevOps;

/// <summary>Gives the authorisation for Azure DevOps web calls.</summary>
public interface IAzureDevOpsCredentials
{
    /// <summary>
    /// The header value for the next call; <paramref name="renew"/> skips a remembered token that Azure DevOps refused.
    /// Throws <see cref="AzureDevOpsException"/> when az is missing or not logged in.
    /// </summary>
    Task<AuthenticationHeaderValue> GetAsync(bool renew, CancellationToken cancellationToken);
}

/// <summary>
/// Signs in through the developer's Azure CLI login, asking az for a token once and reusing it until shortly before it
/// expires. A personal access token in <c>AZURE_DEVOPS_EXT_PAT</c> wins, as it does for the az devops extension.
/// </summary>
public sealed class AzCliCredentials(IAzRunner az, TimeProvider time, Func<string, string?> environment) : IAzureDevOpsCredentials
{
    /// <summary>The Azure DevOps application, which every Azure DevOps token is issued for.</summary>
    public const string Resource = "499b84ac-1321-427f-aa17-267ca6975798";

    public const string PatVariable = "AZURE_DEVOPS_EXT_PAT";

    private static readonly TimeSpan RenewBefore = TimeSpan.FromMinutes(5);

    private readonly SemaphoreSlim gate = new(1, 1);
    private (string Token, DateTimeOffset ExpiresOn)? remembered;

    public AzCliCredentials(IAzRunner az)
        : this(az, TimeProvider.System, Environment.GetEnvironmentVariable)
    {
    }

    /// <inheritdoc/>
    public async Task<AuthenticationHeaderValue> GetAsync(bool renew, CancellationToken cancellationToken)
    {
        if (environment(PatVariable) is { Length: > 0 } pat)
        {
            return new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.ASCII.GetBytes($":{pat}")));
        }

        await gate.WaitAsync(cancellationToken);
        try
        {
            if (renew || remembered is not { } token || time.GetUtcNow() >= token.ExpiresOn - RenewBefore)
            {
                remembered = await RequestAsync(cancellationToken);
            }

            return new AuthenticationHeaderValue("Bearer", remembered.Value.Token);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<(string, DateTimeOffset)> RequestAsync(CancellationToken cancellationToken)
    {
        var result = await az.RunAsync(["account", "get-access-token", "--resource", Resource], cancellationToken);
        if (!result.Succeeded)
        {
            throw AzFailureClassifier.Classify(result);
        }

        try
        {
            using var document = JsonDocument.Parse(result.StandardOutput);
            var root = document.RootElement;
            var token = root.GetProperty("accessToken").GetString() ?? throw new FormatException("accessToken is null.");
            return (token, ExpiresOn(root));
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new AzureDevOpsException(AzureDevOpsState.Error, $"az returned a token in an unexpected shape: {exception.Message}");
        }
    }

    // Newer az versions give expires_on as Unix seconds; older ones give only expiresOn in local time.
    private DateTimeOffset ExpiresOn(JsonElement root)
    {
        if (root.TryGetProperty("expires_on", out var unix) && unix.ValueKind == JsonValueKind.Number)
        {
            return DateTimeOffset.FromUnixTimeSeconds(unix.GetInt64());
        }

        if (root.TryGetProperty("expiresOn", out var local) && local.GetString() is { } text
            && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var parsed))
        {
            return parsed;
        }

        return time.GetUtcNow() + TimeSpan.FromMinutes(30);
    }
}
