using ExoCode.AzureDevOps;

namespace ExoCode.Reviews;

/// <summary>One comment of an Azure DevOps thread: from Azure DevOps or a local ExoCode reply.</summary>
internal sealed record MergedComment(CommentView View, ReviewComment? Local, AzureDevOpsComment? Ado);

/// <summary>Builds the thread list from the saved threads and the Azure DevOps snapshot.</summary>
internal static class ThreadViews
{
    /// <summary>Every thread of the review: ExoCode threads first, then Azure DevOps threads.</summary>
    public static IReadOnlyList<ThreadView> All(ReviewState state, PullRequestSnapshot pullRequest)
    {
        var locals = state.Threads
            .Where(thread => thread is { IsAzureDevOps: true, AdoThreadId: not null })
            .ToDictionary(thread => thread.AdoThreadId!.Value);

        List<ThreadView> views = [.. state.Threads.Where(thread => !thread.IsAzureDevOps).Select(ThreadView.Of)];
        views.AddRange(pullRequest.Placed.Select(placed => Of(placed, locals.GetValueOrDefault(placed.Thread.Id))));
        views.AddRange(locals.Values
            .Where(local => pullRequest.Find(local.AdoThreadId!.Value) is null)
            .Select(local => Orphan(local, pullRequest)));
        return [.. views.Select(view => IsDismissed(state, view) ? view with { Dismissed = true } : view)];
    }

    /// <summary>The comments of an Azure DevOps thread and its local replies, oldest first.</summary>
    public static IReadOnlyList<MergedComment> Comments(int adoThreadId, PlacedAdoThread? placed, ReviewThread? local) =>
    [
        .. (placed?.Thread.Comments ?? [])
            .Select(comment => new MergedComment(CommentView.Of(adoThreadId, comment), null, comment))
            .Concat((local?.Comments ?? []).Select(comment => new MergedComment(CommentView.Of(comment), comment, null)))
            .OrderBy(comment => comment.View.CreatedAt),
    ];

    private static ThreadView Of(PlacedAdoThread placed, ReviewThread? local)
    {
        var thread = placed.Thread;
        return new ThreadView(
            AdoId(thread.Id),
            ReviewThread.AzureDevOpsSource,
            thread.Id,
            thread.Status.ToContractValue(),
            thread.Url,
            placed.File,
            placed.Side is { } side ? ThreadView.SideName(side) : null,
            placed.Position?.StartLine,
            placed.Position?.EndLine,
            placed.Anchor,
            placed.Outdated,
            placed.Overview,
            local?.Resolved ?? false,
            null,
            [.. Comments(thread.Id, placed, local).Select(comment => comment.View)]);
    }

    // Shown when Azure DevOps no longer returns a thread that has local comments.
    private static ThreadView Orphan(ReviewThread local, PullRequestSnapshot pullRequest)
    {
        var id = local.AdoThreadId!.Value;
        return new ThreadView(
            local.Id,
            ReviewThread.AzureDevOpsSource,
            id,
            null,
            pullRequest.DiscussionUrl(id),
            null,
            null,
            null,
            null,
            null,
            Outdated: true,
            Overview: true,
            local.Resolved,
            pullRequest.ThreadsLoaded && pullRequest.State == AzureDevOpsState.Ok ? ThreadView.NoLongerInPullRequest : null,
            [.. local.Comments.Select(CommentView.Of)]);
    }

    private static bool IsDismissed(ReviewState state, ThreadView view) =>
        !view.Open && state.Dismissed.TryGetValue(view.Id, out var lastComment) && view.Comments.LastOrDefault()?.Id == lastComment;

    public static string AdoId(int adoThreadId) => $"ado_{adoThreadId}";

    public static string AdoCommentId(int adoThreadId, int commentId) => $"{AdoId(adoThreadId)}_{commentId}";

    /// <summary>The Azure DevOps thread number of an <c>ado_</c> thread id, null for any other id.</summary>
    public static int? ParseAdoId(string threadId) =>
        threadId.StartsWith("ado_", StringComparison.Ordinal) && int.TryParse(threadId.AsSpan(4), out var id) ? id : null;
}
