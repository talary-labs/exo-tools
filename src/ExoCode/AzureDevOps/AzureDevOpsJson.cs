using System.Globalization;
using System.Text.Json;

namespace ExoCode.AzureDevOps;

/// <summary>Reads the JSON Azure DevOps returns for pull requests, iterations and threads.</summary>
public static class AzureDevOpsJson
{
    /// <summary>The most recently created pull request in a pull request list, or null for none.</summary>
    public static AzureDevOpsPullRequest? ParseNewestPullRequest(string json, AzureDevOpsRepository repository)
    {
        using var document = Parse(json);
        var root = document.RootElement;
        if (!IsList(root))
        {
            throw new InvalidOperationException("The pull request list is neither an array nor an object with a value array.");
        }

        return Values(root)
            .Select(item => new AzureDevOpsPullRequest(
                Id: item.GetProperty("pullRequestId").GetInt32(),
                Title: String(item, "title") ?? "",
                Url: repository.PullRequestUrl(item.GetProperty("pullRequestId").GetInt32()),
                IsDraft: item.TryGetProperty("isDraft", out var draft) && draft.ValueKind == JsonValueKind.True,
                SourceRefName: String(item, "sourceRefName") ?? "",
                TargetRefName: String(item, "targetRefName") ?? "",
                CreatedBy: item.TryGetProperty("createdBy", out var author) ? String(author, "displayName") ?? "" : "",
                CreationDate: Date(item, "creationDate") ?? DateTimeOffset.MinValue,
                Description: String(item, "description"),
                CreatedById: item.TryGetProperty("createdBy", out var creator) ? String(creator, "id") : null))
            .OrderByDescending(pullRequest => pullRequest.CreationDate)
            .FirstOrDefault();
    }

    /// <summary>The identity id of the user a <c>connectionData</c> result was read for, or null.</summary>
    public static string? ParseAuthenticatedUserId(string json)
    {
        using var document = Parse(json);
        return document.RootElement.ValueKind == JsonValueKind.Object
            && document.RootElement.TryGetProperty("authenticatedUser", out var user)
            && user.ValueKind == JsonValueKind.Object
                ? String(user, "id")
                : null;
    }

    /// <summary>The iterations in a <c>pullRequestIterations</c> result, oldest first.</summary>
    public static IReadOnlyList<AzureDevOpsIteration> ParseIterations(string json)
    {
        using var document = Parse(json);
        return Values(document.RootElement)
            .Select(item => new AzureDevOpsIteration(
                item.GetProperty("id").GetInt32(),
                CommitId(item, "sourceRefCommit"),
                CommitId(item, "commonRefCommit")))
            .OrderBy(iteration => iteration.Id)
            .ToList();
    }

    /// <summary>
    /// The threads in a <c>pullRequestThreads</c> result that hold a text comment, with their lines tied to
    /// the commit of the iteration they refer to.
    /// </summary>
    public static IReadOnlyList<AzureDevOpsThread> ParseThreads(
        string json,
        IReadOnlyList<AzureDevOpsIteration> iterations,
        string pullRequestUrl)
    {
        if (iterations.Count == 0)
        {
            throw new ArgumentException("A pull request has at least one iteration.", nameof(iterations));
        }

        var byId = iterations.ToDictionary(iteration => iteration.Id);
        var latest = iterations[^1];

        using var document = Parse(json);
        var threads = new List<AzureDevOpsThread>();
        foreach (var item in Values(document.RootElement))
        {
            if (IsTrue(item, "isDeleted"))
            {
                continue;
            }

            var comments = ParseComments(item);
            if (comments.Count == 0)
            {
                continue;
            }

            var id = item.GetProperty("id").GetInt32();
            var position = ParsePosition(item, byId, latest);
            threads.Add(new AzureDevOpsThread(
                id,
                ParseStatus(String(item, "status")),
                $"{pullRequestUrl}?discussionId={id}",
                position.File,
                position.Side,
                position.StartLine,
                position.EndLine,
                position.Commit,
                position.Iteration,
                comments));
        }

        return threads;
    }

    public static AzureDevOpsThreadStatus ParseStatus(string? status) => status?.ToLowerInvariant() switch
    {
        "active" => AzureDevOpsThreadStatus.Active,
        "fixed" => AzureDevOpsThreadStatus.Fixed,
        "wontfix" => AzureDevOpsThreadStatus.WontFix,
        "closed" => AzureDevOpsThreadStatus.Closed,
        "bydesign" => AzureDevOpsThreadStatus.ByDesign,
        "pending" => AzureDevOpsThreadStatus.Pending,
        _ => AzureDevOpsThreadStatus.Unknown,
    };

    /// <summary>
    /// True for comments from service identities, build services and <c>[bot]</c> accounts; a bot posting
    /// with a person's account is not detected.
    /// </summary>
    public static bool IsBot(string? descriptor, string? uniqueName, string? displayName) =>
        (descriptor ?? "").StartsWith("svc.", StringComparison.OrdinalIgnoreCase)
        || (descriptor ?? "").StartsWith("s2s.", StringComparison.OrdinalIgnoreCase)
        || string.IsNullOrWhiteSpace(uniqueName)
        || (displayName ?? "").EndsWith("[bot]", StringComparison.OrdinalIgnoreCase)
        || (displayName ?? "").Contains("Build Service", StringComparison.OrdinalIgnoreCase);

    private static List<AzureDevOpsComment> ParseComments(JsonElement thread)
    {
        if (!thread.TryGetProperty("comments", out var comments) || comments.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return comments.EnumerateArray()
            .Where(comment => !IsTrue(comment, "isDeleted")
                && string.Equals(String(comment, "commentType"), "text", StringComparison.OrdinalIgnoreCase))
            .Select(comment =>
            {
                var author = comment.TryGetProperty("author", out var value) ? value : default;
                string? AuthorField(string name) => author.ValueKind == JsonValueKind.Object ? String(author, name) : null;
                return new AzureDevOpsComment(
                    comment.GetProperty("id").GetInt32(),
                    AuthorField("displayName") ?? "Unknown",
                    String(comment, "content") ?? "",
                    Date(comment, "publishedDate") ?? DateTimeOffset.MinValue,
                    IsBot(AuthorField("descriptor"), AuthorField("uniqueName"), AuthorField("displayName")));
            })
            .OrderBy(comment => comment.PublishedAt)
            .ThenBy(comment => comment.Id)
            .ToList();
    }

    private sealed record Position(
        string? File,
        AzureDevOpsSide? Side,
        int? StartLine,
        int? EndLine,
        string? Commit,
        int? Iteration);

    private static Position ParsePosition(
        JsonElement thread,
        Dictionary<int, AzureDevOpsIteration> iterations,
        AzureDevOpsIteration latest)
    {
        if (!thread.TryGetProperty("threadContext", out var context)
            || context.ValueKind != JsonValueKind.Object
            || String(context, "filePath") is not { Length: > 0 } filePath)
        {
            return new Position(null, null, null, null, null, null);
        }

        var file = filePath.TrimStart('/');
        var (first, second) = ComparedIterations(thread, latest.Id);
        var right = iterations.GetValueOrDefault(second) ?? latest;

        if (Line(context, "rightFileStart") is { } rightStart)
        {
            var rightEnd = Line(context, "rightFileEnd") ?? rightStart;
            return new Position(file, AzureDevOpsSide.Head, rightStart, Math.Max(rightStart, rightEnd), right.SourceCommit, right.Id);
        }

        if (Line(context, "leftFileStart") is { } leftStart)
        {
            var leftEnd = Line(context, "leftFileEnd") ?? leftStart;

            // A diff of an iteration against the target compares with the common commit; one between two
            // iterations compares with the earlier iteration's push.
            var leftCommit = first > 0 && first != second && iterations.TryGetValue(first, out var left)
                ? left.SourceCommit
                : right.CommonCommit;
            return new Position(file, AzureDevOpsSide.Base, leftStart, Math.Max(leftStart, leftEnd), leftCommit, right.Id);
        }

        return new Position(file, null, null, null, latest.SourceCommit, latest.Id);
    }

    /// <summary>
    /// The iterations a thread's lines refer to: the tracked ones when Azure DevOps moved the thread, otherwise
    /// the ones it was written on, otherwise the latest.
    /// </summary>
    private static (int First, int Second) ComparedIterations(JsonElement thread, int latestId)
    {
        if (!thread.TryGetProperty("pullRequestThreadContext", out var context) || context.ValueKind != JsonValueKind.Object)
        {
            return (latestId, latestId);
        }

        foreach (var name in (string[])["trackingCriteria", "iterationContext"])
        {
            if (context.TryGetProperty(name, out var iterations)
                && iterations.ValueKind == JsonValueKind.Object
                && Int(iterations, "secondComparingIteration") is { } second)
            {
                return (Int(iterations, "firstComparingIteration") ?? second, second);
            }
        }

        return (latestId, latestId);
    }

    private static JsonDocument Parse(string json)
    {
        try
        {
            return JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            throw new AzureDevOpsException(AzureDevOpsState.Error, $"Azure DevOps returned output that is not JSON: {exception.Message}");
        }
    }

    private static bool IsList(JsonElement root) =>
        root.ValueKind == JsonValueKind.Array
        || (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("value", out var value) && value.ValueKind == JsonValueKind.Array);

    private static IEnumerable<JsonElement> Values(JsonElement root) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty("value", out var value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray()
            : root.ValueKind == JsonValueKind.Array ? root.EnumerateArray() : [];

    private static string? String(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static int? Int(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt32() : null;

    private static bool IsTrue(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    private static int? Line(JsonElement context, string name) =>
        context.TryGetProperty(name, out var position) && position.ValueKind == JsonValueKind.Object ? Int(position, "line") : null;

    private static DateTimeOffset? Date(JsonElement element, string name) =>
        String(element, name) is { } text
        && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date)
            ? date
            : null;

    private static string CommitId(JsonElement iteration, string name) =>
        iteration.TryGetProperty(name, out var commit) && commit.ValueKind == JsonValueKind.Object
            ? String(commit, "commitId") ?? ""
            : "";
}
