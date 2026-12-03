using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace ExoInvestigate.Kql;

/// <summary>The stores ExoInvestigate runs KQL on.</summary>
public static class Routes
{
    public const string LogAnalytics = "logAnalytics";
    public const string AppInsights = "appInsights";
    public const string Adx = "adx";
    public const string McpGateway = "mcpGateway";

    public static readonly IReadOnlyList<string> Kql = [LogAnalytics, AppInsights, Adx];

    public static string Label(string route) => route switch
    {
        LogAnalytics => "Log Analytics",
        AppInsights => "App Insights",
        Adx => "ADX",
        McpGateway => "MCP gateway",
        _ => route,
    };
}

/// <summary>Where a query runs: a Log Analytics workspace, an App Insights component, or an ADX database.</summary>
/// <param name="Workspace">For Log Analytics: the workspace id, a GUID.</param>
/// <param name="App">For App Insights: the component's resource name, with its resource group and subscription.</param>
/// <param name="Subscription">A subscription id or name.</param>
/// <param name="Cluster">For ADX: the cluster address, such as <c>https://mycluster.westeurope.kusto.windows.net</c>.</param>
public sealed record KqlTarget(
    string Route,
    string? Workspace = null,
    string? App = null,
    string? ResourceGroup = null,
    string? Subscription = null,
    string? Cluster = null,
    string? Database = null)
{
    /// <summary>Checks the target names everything its route needs.</summary>
    public KqlTarget Validated() => Route switch
    {
        Routes.LogAnalytics when Guid.TryParse(Workspace, out _) => this,
        Routes.LogAnalytics => throw new KqlRefusedException("Log Analytics needs the workspace id, a GUID, not its name."),
        Routes.AppInsights when !string.IsNullOrWhiteSpace(App) && !string.IsNullOrWhiteSpace(ResourceGroup) && !string.IsNullOrWhiteSpace(Subscription) => this,
        Routes.AppInsights => throw new KqlRefusedException("App Insights needs the component's resource name, its resource group and its subscription."),
        Routes.Adx when Uri.TryCreate(ClusterUrl, UriKind.Absolute, out _) && !string.IsNullOrWhiteSpace(Database) => this,
        Routes.Adx => throw new KqlRefusedException("ADX needs the cluster address and the database."),
        _ => throw new KqlRefusedException($"The route must be one of {string.Join(", ", Routes.Kql)}, not {Route}."),
    };

    /// <summary>The cluster address with its scheme, as tokens and requests need it.</summary>
    public string? ClusterUrl => Cluster is null ? null : (Cluster.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? Cluster : $"https://{Cluster}").TrimEnd('/');

    /// <summary>The store in words, such as <c>Log Analytics 88888888-…</c>.</summary>
    public string Describe() => Route switch
    {
        Routes.LogAnalytics => $"Log Analytics workspace {Workspace}",
        Routes.AppInsights => $"App Insights {App} ({ResourceGroup}, {Subscription})",
        Routes.Adx => $"ADX {ClusterUrl} / {Database}",
        _ => Route,
    };
}

/// <summary>Runs read-only KQL on the engineer's behalf.</summary>
public interface IKqlClient
{
    /// <summary>
    /// The rows of <paramref name="query"/>; <paramref name="timespan"/> is an ISO 8601 duration or interval the store
    /// applies on top of the query. Throws <see cref="KqlFailedException"/> when the store refuses or fails.
    /// </summary>
    Task<KqlTable> RunAsync(KqlTarget target, PreparedQuery query, string? timespan, CancellationToken cancellationToken);
}

/// <summary>A query the store did not answer.</summary>
/// <param name="Throttled">True when the store said too many requests; the read stops and is not retried.</param>
public sealed class KqlFailedException(string message, bool throttled = false) : ExoException(message)
{
    public bool Throttled { get; } = throttled;
}

/// <summary>Runs KQL through the Log Analytics, App Insights and ADX query APIs with the engineer's Azure CLI sign-in.</summary>
public sealed class KqlClient(IAzureTokens tokens, HttpClient http) : IKqlClient
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(120);

    private const string LogAnalyticsResource = "https://api.loganalytics.io";
    private const string AppInsightsResource = "https://api.applicationinsights.io";
    private const string ManagementResource = "https://management.azure.com";

    private readonly ConcurrentDictionary<string, string> appIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, string> subscriptionIds = new(StringComparer.OrdinalIgnoreCase);

    public KqlClient(IAzureTokens tokens)
        : this(tokens, new HttpClient { Timeout = System.Threading.Timeout.InfiniteTimeSpan })
    {
    }

    /// <inheritdoc/>
    public async Task<KqlTable> RunAsync(KqlTarget target, PreparedQuery query, string? timespan, CancellationToken cancellationToken)
    {
        target = target.Validated();
        try
        {
            return await SendQueryAsync(target, query, timespan, cancellationToken);
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new KqlFailedException($"{target.Describe()} answered in a shape ExoInvestigate cannot read: {exception.Message}");
        }
    }

    private async Task<KqlTable> SendQueryAsync(KqlTarget target, PreparedQuery query, string? timespan, CancellationToken cancellationToken) =>
        target.Route switch
        {
            Routes.LogAnalytics => ParseTables(await PostAsync(
                LogAnalyticsResource,
                new Uri($"https://api.loganalytics.io/v1/workspaces/{target.Workspace}/query"),
                timespan is null ? new { query = query.Text } : new { query = query.Text, timespan },
                target,
                cancellationToken)),
            Routes.AppInsights => ParseTables(await PostAsync(
                AppInsightsResource,
                new Uri($"https://api.applicationinsights.io/v1/apps/{await AppIdAsync(target, cancellationToken)}/query"),
                timespan is null ? new { query = query.Text } : new { query = query.Text, timespan },
                target,
                cancellationToken)),
            _ => ParseAdx(await PostAsync(
                target.ClusterUrl!,
                new Uri($"{target.ClusterUrl}/v1/rest/query"),
                new { db = target.Database, csl = query.Text, properties = new { Options = new { servertimeout = "00:02:00" } } },
                target,
                cancellationToken)),
        };

    /// <summary>Parses the Log Analytics and App Insights answer: <c>{"tables": [{"columns": [...], "rows": [...]}]}</c>.</summary>
    public static KqlTable ParseTables(string body)
    {
        using var document = JsonDocument.Parse(body);
        if (!document.RootElement.TryGetProperty("tables", out var tables) || tables.GetArrayLength() == 0)
        {
            return KqlTable.Empty;
        }

        var table = tables[0];
        var columns = table.GetProperty("columns").EnumerateArray()
            .Select(c => new KqlColumn(c.GetProperty("name").GetString() ?? "", c.TryGetProperty("type", out var type) ? type.GetString() ?? "" : "")).ToList();

        // A 200 answer can still carry an error, such as PartialError when the result passed a size or time limit.
        var partial = document.RootElement.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object
            ? ErrorText(document.RootElement.GetRawText()) ?? "the store reported an error with the rows"
            : null;
        return new KqlTable(columns, Rows(table.GetProperty("rows")), partial);
    }

    /// <summary>Parses the ADX v1 answer: <c>{"Tables": [{"Columns": [...], "Rows": [...]}]}</c>, reading the first table.</summary>
    public static KqlTable ParseAdx(string body)
    {
        using var document = JsonDocument.Parse(body);
        if (!document.RootElement.TryGetProperty("Tables", out var tables) || tables.GetArrayLength() == 0)
        {
            return KqlTable.Empty;
        }

        var table = tables[0];
        var columns = table.GetProperty("Columns").EnumerateArray()
            .Select(c => new KqlColumn(
                c.GetProperty("ColumnName").GetString() ?? "",
                c.TryGetProperty("ColumnType", out var kind) ? kind.GetString() ?? "" : c.TryGetProperty("DataType", out var data) ? data.GetString() ?? "" : ""))
            .ToList();
        return new KqlTable(columns, Rows(table.GetProperty("Rows")), AdxPartial(tables));
    }

    /// <summary>
    /// Why ADX cut a result short, from its query status table: a row of severity 0 to 2 (critical, error, warning)
    /// that says a limit was reached; null when none does.
    /// </summary>
    private static string? AdxPartial(JsonElement tables)
    {
        foreach (var table in tables.EnumerateArray().Skip(1))
        {
            var names = table.GetProperty("Columns").EnumerateArray().Select(c => c.GetProperty("ColumnName").GetString()).ToList();
            var severity = names.IndexOf("Severity");
            var description = names.IndexOf("StatusDescription");
            if (severity < 0 || description < 0)
            {
                continue;
            }

            foreach (var row in table.GetProperty("Rows").EnumerateArray())
            {
                var cells = row.EnumerateArray().ToList();
                var text = KqlTable.Text(cells[description]);
                if (KqlTable.Number(cells[severity]) is <= 2 && (text.Contains("exceed", StringComparison.OrdinalIgnoreCase) || text.Contains("truncat", StringComparison.OrdinalIgnoreCase) || text.Contains("partial", StringComparison.OrdinalIgnoreCase)))
                {
                    return text;
                }
            }
        }

        return null;
    }

    private static List<JsonElement[]> Rows(JsonElement rows) =>
        [.. rows.EnumerateArray().Select(row => row.EnumerateArray().Select(cell => cell.Clone()).ToArray())];

    private async Task<string> AppIdAsync(KqlTarget target, CancellationToken cancellationToken)
    {
        var key = $"{target.Subscription}/{target.ResourceGroup}/{target.App}";
        if (appIds.TryGetValue(key, out var known))
        {
            return known;
        }

        var subscription = await SubscriptionIdAsync(target, cancellationToken);
        var body = await GetAsync(
            new Uri($"https://management.azure.com/subscriptions/{subscription}/resourceGroups/{Uri.EscapeDataString(target.ResourceGroup!)}/providers/Microsoft.Insights/components/{Uri.EscapeDataString(target.App!)}?api-version=2020-02-02"),
            target,
            cancellationToken);
        using var document = JsonDocument.Parse(body);
        var appId = document.RootElement.GetProperty("properties").GetProperty("AppId").GetString()
            ?? throw new KqlFailedException($"Azure gave no app id for {target.Describe()}.");
        appIds[key] = appId;
        return appId;
    }

    private async Task<string> SubscriptionIdAsync(KqlTarget target, CancellationToken cancellationToken)
    {
        var subscription = target.Subscription!;
        if (Guid.TryParse(subscription, out _))
        {
            return subscription;
        }

        if (subscriptionIds.TryGetValue(subscription, out var known))
        {
            return known;
        }

        var body = await GetAsync(new Uri("https://management.azure.com/subscriptions?api-version=2022-12-01"), target, cancellationToken);
        using var document = JsonDocument.Parse(body);
        foreach (var item in document.RootElement.GetProperty("value").EnumerateArray())
        {
            subscriptionIds[item.GetProperty("displayName").GetString() ?? ""] = item.GetProperty("subscriptionId").GetString() ?? "";
        }

        return subscriptionIds.TryGetValue(subscription, out var found)
            ? found
            : throw new KqlFailedException($"Your sign-in has no subscription named {subscription}. Pass its id instead.");
    }

    private Task<string> GetAsync(Uri url, KqlTarget target, CancellationToken cancellationToken) =>
        SendAsync(ManagementResource, () => new HttpRequestMessage(HttpMethod.Get, url), target, cancellationToken);

    private Task<string> PostAsync(string resource, Uri url, object body, KqlTarget target, CancellationToken cancellationToken) =>
        SendAsync(resource, () => new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) }, target, cancellationToken);

    private async Task<string> SendAsync(string resource, Func<HttpRequestMessage> create, KqlTarget target, CancellationToken cancellationToken)
    {
        // A remembered token can be revoked or expire early, so a refusal is retried once with a new one.
        foreach (var renew in (bool[])[false, true])
        {
            using var request = create();
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await tokens.GetAsync(resource, renew, cancellationToken));
            request.Headers.Accept.ParseAdd("application/json");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(Timeout);
            HttpResponseMessage response;
            try
            {
                response = await http.SendAsync(request, HttpCompletionOption.ResponseContentRead, timeout.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new KqlFailedException($"{target.Describe()} did not answer within {Timeout.TotalSeconds:0} seconds.");
            }
            catch (HttpRequestException exception)
            {
                throw new KqlFailedException($"Could not reach {target.Describe()}: {exception.Message}");
            }

            using (response)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    return body;
                }

                if (response.StatusCode == HttpStatusCode.Unauthorized && !renew)
                {
                    continue;
                }

                throw Failed(response.StatusCode, body, target);
            }
        }

        throw new KqlFailedException($"Your sign-in cannot read {target.Describe()}. Run az login, or check your access.");
    }

    private static KqlFailedException Failed(HttpStatusCode status, string body, KqlTarget target)
    {
        var detail = ErrorText(body);
        return status switch
        {
            HttpStatusCode.TooManyRequests => new KqlFailedException(
                $"{target.Describe()} said too many requests. ExoInvestigate stopped and did not retry; ask the developer whether to run it again later.", throttled: true),
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new KqlFailedException(
                $"Your sign-in cannot read {target.Describe()}: {detail ?? "access denied"}. Check az login, the subscription and your access."),
            HttpStatusCode.NotFound => new KqlFailedException($"{target.Describe()} was not found: {detail ?? "check the names"}."),
            _ => new KqlFailedException($"{target.Describe()} refused the query ({(int)status}): {detail ?? "no details"}"),
        };
    }

    /// <summary>The most specific message in an error answer: Log Analytics nests the useful part in inner errors.</summary>
    public static string? ErrorText(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var error = root.TryGetProperty("error", out var e) ? e : root;
            var messages = new List<string>();
            for (var current = error; current.ValueKind == JsonValueKind.Object;)
            {
                // Log Analytics names it message; ADX puts its useful text in @message.
                foreach (var name in (string[])["message", "@message"])
                {
                    if (current.TryGetProperty(name, out var message) && message.ValueKind == JsonValueKind.String
                        && message.GetString() is { Length: > 0 } text && !messages.Contains(text))
                    {
                        messages.Add(text);
                    }
                }

                if (!current.TryGetProperty("innererror", out var inner) && !current.TryGetProperty("innerError", out inner))
                {
                    break;
                }

                current = inner;
            }

            return messages.Count == 0 ? null : string.Join(" ", messages);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return string.IsNullOrWhiteSpace(body) ? null : body.Trim()[..Math.Min(body.Trim().Length, 300)];
        }
    }
}
