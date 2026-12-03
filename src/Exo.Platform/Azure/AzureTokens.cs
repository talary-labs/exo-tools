using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using Exo.Platform.AzureDevOps;

namespace Exo.Platform.Azure;

/// <summary>A sign-in to an Azure service that failed, with what the engineer should do about it.</summary>
public sealed class AzureSignInException(string message) : ExoException(message);

/// <summary>Gives bearer tokens for Azure services, such as Log Analytics, from the engineer's Azure CLI sign-in.</summary>
public interface IAzureTokens
{
    /// <summary>
    /// A token for <paramref name="resource"/>, such as <c>https://api.loganalytics.io</c>; <paramref name="renew"/> skips
    /// a remembered token the service refused. Throws <see cref="AzureSignInException"/> when az is missing or not signed in.
    /// </summary>
    Task<string> GetAsync(string resource, bool renew, CancellationToken cancellationToken);
}

/// <summary>Asks az for a token once per resource and reuses it until shortly before it expires.</summary>
public sealed class AzCliTokens(IAzRunner az, TimeProvider time) : IAzureTokens
{
    private static readonly TimeSpan RenewBefore = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<string, (string Token, DateTimeOffset ExpiresOn)> remembered = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim gate = new(1, 1);

    public AzCliTokens(IAzRunner az)
        : this(az, TimeProvider.System)
    {
    }

    /// <inheritdoc/>
    public async Task<string> GetAsync(string resource, bool renew, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (renew || !remembered.TryGetValue(resource, out var token) || time.GetUtcNow() >= token.ExpiresOn - RenewBefore)
            {
                token = await RequestAsync(resource, cancellationToken);
                remembered[resource] = token;
            }

            return token.Token;
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<(string, DateTimeOffset)> RequestAsync(string resource, CancellationToken cancellationToken)
    {
        AzResult result;
        try
        {
            result = await az.RunAsync(["account", "get-access-token", "--resource", resource], cancellationToken);
        }
        catch (AzureDevOpsException exception)
        {
            throw Failure(exception.State, exception.Message);
        }

        if (!result.Succeeded)
        {
            var classified = AzFailureClassifier.Classify(result);
            throw Failure(classified.State, classified.Message);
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
            throw new AzureSignInException($"az returned a token in an unexpected shape: {exception.Message}");
        }
    }

    private static AzureSignInException Failure(AzureDevOpsState state, string message) => state switch
    {
        AzureDevOpsState.AzMissing => new AzureSignInException("Install the Azure CLI to read telemetry."),
        AzureDevOpsState.NotLoggedIn => new AzureSignInException("Run az login to read telemetry."),
        _ => new AzureSignInException(message),
    };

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
