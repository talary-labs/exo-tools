using System.Net;
using System.Text.Json;

namespace Exo.Platform.AzureDevOps;

/// <summary>Reads from the Azure DevOps web API.</summary>
public interface IAzureDevOpsWebApi
{
    /// <summary>
    /// The JSON body of a GET of <paramref name="url"/>. Throws <see cref="AzureDevOpsException"/> with the state the
    /// failure leaves the reads in.
    /// </summary>
    Task<string> GetAsync(Uri url, CancellationToken cancellationToken);
}

/// <summary>GETs Azure DevOps web API addresses with the developer's credentials; it never sends anything else.</summary>
public sealed class AzureDevOpsWebApi(IAzureDevOpsCredentials credentials, HttpClient http) : IAzureDevOpsWebApi
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private const string NotLoggedIn = "Run az login to read from Azure DevOps.";

    public AzureDevOpsWebApi(IAzureDevOpsCredentials credentials)
        : this(credentials, new HttpClient())
    {
    }

    /// <inheritdoc/>
    public async Task<string> GetAsync(Uri url, CancellationToken cancellationToken)
    {
        // A remembered token can be revoked or expire early, so a refusal is retried once with a new one.
        foreach (var renew in (bool[])[false, true])
        {
            using var response = await SendAsync(url, renew, cancellationToken);
            if (IsRefused(response))
            {
                continue;
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return response.IsSuccessStatusCode ? body : throw Failed(response, body);
        }

        throw new AzureDevOpsException(AzureDevOpsState.NotLoggedIn, NotLoggedIn);
    }

    private async Task<HttpResponseMessage> SendAsync(Uri url, bool renew, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = await credentials.GetAsync(renew, cancellationToken);
        request.Headers.Accept.ParseAdd("application/json");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        try
        {
            return await http.SendAsync(request, HttpCompletionOption.ResponseContentRead, timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AzureDevOpsException(AzureDevOpsState.Error, $"Azure DevOps did not answer within {Timeout.TotalSeconds:0} seconds.");
        }
        catch (HttpRequestException exception)
        {
            throw new AzureDevOpsException(AzureDevOpsState.Error, $"Could not reach Azure DevOps: {exception.Message}");
        }
    }

    // Azure DevOps answers a refused token with 401, or with 203 and a sign-in page.
    private static bool IsRefused(HttpResponseMessage response) =>
        response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.NonAuthoritativeInformation;

    private static AzureDevOpsException Failed(HttpResponseMessage response, string body)
    {
        var detail = MessageOf(body) ?? response.ReasonPhrase ?? "no details";
        return new AzureDevOpsException(AzureDevOpsState.Error, $"Azure DevOps answered {(int)response.StatusCode}: {detail}");
    }

    private static string? MessageOf(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("message", out var message)
                && message.ValueKind == JsonValueKind.String
                    ? message.GetString()
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
