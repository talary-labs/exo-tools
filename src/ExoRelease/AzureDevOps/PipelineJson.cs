using System.Globalization;
using System.Text.Json;

namespace ExoRelease.AzureDevOps;

/// <summary>Reads the Azure DevOps web API answers ExoRelease uses.</summary>
public static class PipelineJson
{
    public static RepoInfo ParseRepo(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        return new RepoInfo(
            root.GetProperty("id").GetString()!,
            root.GetProperty("name").GetString()!,
            ShortBranch(root.TryGetProperty("defaultBranch", out var branch) ? branch.GetString() : null) ?? "main");
    }

    public static IReadOnlyList<PipelineDefinition> ParseDefinitions(string json)
    {
        using var document = JsonDocument.Parse(json);
        return
        [
            .. Values(document).Select(value => new PipelineDefinition(
                value.GetProperty("id").GetInt32(),
                value.GetProperty("name").GetString()!,
                value.TryGetProperty("path", out var path) ? path.GetString() ?? "\\" : "\\",
                WebLink(value))),
        ];
    }

    public static IReadOnlyList<PipelineRun> ParseRuns(string json)
    {
        using var document = JsonDocument.Parse(json);
        return [.. Values(document).Select(ParseRun)];
    }

    public static IReadOnlyList<TimelineRecord> ParseTimeline(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("records", out var records) || records.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return
        [
            .. records.EnumerateArray().Select(record => new TimelineRecord(
                record.GetProperty("id").GetString()!,
                String(record, "parentId"),
                String(record, "type") ?? "",
                String(record, "name") ?? "",
                String(record, "identifier"),
                String(record, "state") ?? "pending",
                String(record, "result"),
                record.TryGetProperty("order", out var order) && order.ValueKind == JsonValueKind.Number ? order.GetInt32() : null,
                Date(record, "startTime"),
                Date(record, "finishTime"),
                record.TryGetProperty("log", out var log) && log.ValueKind == JsonValueKind.Object && log.TryGetProperty("id", out var logId)
                    ? logId.GetInt32()
                    : null)),
        ];
    }

    public static IReadOnlyList<PendingApproval> ParseApprovals(string json)
    {
        using var document = JsonDocument.Parse(json);
        return
        [
            .. Values(document)
                .Where(value => value.TryGetProperty("pipeline", out _))
                .Select(value =>
                {
                    var pipeline = value.GetProperty("pipeline");
                    var runId = pipeline.TryGetProperty("owner", out var owner) && owner.TryGetProperty("id", out var id) ? id.GetInt32() : 0;
                    var approvers = value.TryGetProperty("steps", out var steps) && steps.ValueKind == JsonValueKind.Array
                        ? steps.EnumerateArray()
                            .Select(step => step.TryGetProperty("assignedApprover", out var approver) ? String(approver, "displayName") : null)
                            .OfType<string>()
                            .Distinct()
                            .ToList()
                        : [];
                    return new PendingApproval(
                        value.GetProperty("id").GetString()!,
                        int.Parse(pipeline.GetProperty("id").ToString(), CultureInfo.InvariantCulture),
                        runId,
                        Date(value, "createdOn") ?? DateTimeOffset.MinValue,
                        approvers);
                }),
        ];
    }

    /// <summary>A log's lines; Azure DevOps sends them as a JSON list when asked for JSON, else as plain text.</summary>
    public static IReadOnlyList<string> ParseLog(string body)
    {
        var trimmed = body.TrimStart();
        if (!trimmed.StartsWith('{'))
        {
            return body.Replace("\r\n", "\n").Split('\n');
        }

        using var document = JsonDocument.Parse(body);
        return [.. Values(document).Select(line => line.GetString() ?? "")];
    }

    public static PullRequestInfo ParsePullRequest(string json, string webUrl)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var id = root.GetProperty("pullRequestId").GetInt32();
        string? merge = root.TryGetProperty("lastMergeCommit", out var commit) && commit.ValueKind == JsonValueKind.Object
            ? String(commit, "commitId")
            : null;
        return new PullRequestInfo(id, String(root, "title") ?? $"PR {id}", String(root, "status") ?? "", merge, $"{webUrl}/pullrequest/{id}");
    }

    private static PipelineRun ParseRun(JsonElement value)
    {
        var definition = value.GetProperty("definition");
        int? pullRequest = null;
        string? message = null;
        int? triggeredBy = null;
        if (value.TryGetProperty("triggerInfo", out var trigger) && trigger.ValueKind == JsonValueKind.Object)
        {
            if (String(trigger, "pr.number") is { } number && int.TryParse(number, CultureInfo.InvariantCulture, out var parsed))
            {
                pullRequest = parsed;
            }

            message = String(trigger, "ci.message");
            if (String(trigger, "artifactType") == "Pipeline"
                && String(trigger, "pipelineId") is { } runId && int.TryParse(runId, CultureInfo.InvariantCulture, out var by))
            {
                triggeredBy = by;
            }
        }

        var name = String(definition, "name") ?? "";
        var buildNumber = String(value, "buildNumber") ?? value.GetProperty("id").ToString();
        // Some pipelines put their own name in front of the run number; the page already shows the name.
        if (name.Length > 0 && buildNumber.StartsWith(name + " ", StringComparison.Ordinal))
        {
            buildNumber = buildNumber[(name.Length + 1)..];
        }

        return new PipelineRun(
            value.GetProperty("id").GetInt32(),
            definition.GetProperty("id").GetInt32(),
            name,
            buildNumber,
            String(value, "status") ?? "notStarted",
            String(value, "result"),
            String(value, "reason") ?? "",
            String(value, "sourceBranch") ?? "",
            String(value, "sourceVersion") ?? "",
            pullRequest,
            Date(value, "queueTime") ?? DateTimeOffset.MinValue,
            Date(value, "startTime"),
            Date(value, "finishTime"),
            WebLink(value),
            message,
            triggeredBy);
    }

    /// <summary><c>main</c> for <c>refs/heads/main</c>.</summary>
    public static string? ShortBranch(string? reference) =>
        reference is null ? null : reference.StartsWith("refs/heads/", StringComparison.Ordinal) ? reference["refs/heads/".Length..] : reference;

    private static IEnumerable<JsonElement> Values(JsonDocument document) =>
        document.RootElement.TryGetProperty("value", out var value) && value.ValueKind == JsonValueKind.Array ? value.EnumerateArray() : [];

    private static string WebLink(JsonElement value) =>
        value.TryGetProperty("_links", out var links) && links.TryGetProperty("web", out var web) ? String(web, "href") ?? "" : "";

    private static string? String(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static DateTimeOffset? Date(JsonElement element, string name) =>
        String(element, name) is { } text && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date)
            ? date
            : null;
}
