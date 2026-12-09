using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;
using Exo.Platform.Conversations;
using ExoCode.AzureDevOps;
using ExoCode.Git;
using ExoCode.Reviews;

namespace ExoCode.Web;

public sealed record ReviewResponse(
    string Id,
    string RepoName,
    string RepoRoot,
    string? RepoUrl,
    string Branch,
    string Base,
    string BaseRef,
    string MergeBase,
    string Head,
    bool BaseStale,
    int UncommittedCount,
    IReadOnlyList<ReviewFileResponse> Files,
    int DraftCount,
    ReviewFinish? Finished,
    bool Closed,
    bool TakenOver,
    bool AgentWaiting,
    PullRequestResponse? PullRequest,
    AzureDevOpsResponse AzureDevOps,
    ReviewMode Mode,
    string? ModeReason,
    string? WorkingTreeVersion,
    string? WaitingBatchId);

/// <param name="Iteration">The latest iteration, null until the threads were read.</param>
/// <param name="MatchesHead">True when the latest iteration's source commit is the local branch tip.</param>
/// <param name="Description">The pull request's description as Markdown, null when it has none.</param>
/// <param name="CreatedByMe">True when the signed-in Azure DevOps user opened it, null when that is not known.</param>
public sealed record PullRequestResponse(
    int Id,
    string Title,
    string Url,
    bool IsDraft,
    int? Iteration,
    string? SourceCommit,
    bool MatchesHead,
    string? Description = null,
    string? CreatedBy = null,
    bool? CreatedByMe = null);

/// <param name="State">One of <c>ok</c>, <c>not-azure-devops</c>, <c>az-missing</c>, <c>extension-missing</c>,
/// <c>not-logged-in</c>, <c>no-pull-request</c>, <c>error</c>.</param>
public sealed record AzureDevOpsResponse(string State, string? Message, DateTime? FetchedAt, bool Loading);

/// <summary>A file whose content holds the searched text, and on how many lines.</summary>
public sealed record SearchMatch(string Path, int Lines);

/// <param name="Truncated">True when more files matched than the answer lists.</param>
public sealed record SearchResponse(IReadOnlyList<SearchMatch> Files, bool Truncated);

public sealed record ReviewFileResponse(
    string Path,
    string? OldPath,
    ChangeStatus Status,
    bool Binary,
    bool Large,
    string? BaseBlob,
    string? HeadBlob,
    bool Viewed,
    int OpenThreads,
    bool HasDrafts,
    bool Uncommitted);

public sealed record TreeResponse(IReadOnlyList<string> Paths);

/// <param name="UncommittedFiles">Files not committed yet, shown first; zero unless the review shows the working tree.</param>
/// <param name="Seen">The newest commit the developer saw before, null the first time.</param>
public sealed record CommitsResponse(IReadOnlyList<CommitResponse> Commits, int UncommittedFiles, string? Seen);

public sealed record CommitResponse(string Sha, string Subject, string Author, DateTimeOffset AuthoredAt, int FileCount);

public sealed record CommitsSeenRequest(string? Commit);

/// <summary>One review of the session, for the page's drop-down.</summary>
/// <param name="Worktree">The folder of the linked worktree the branch is checked out in, null in the repo's main folder.</param>
public sealed record SessionReviewResponse(string Id, string RepoName, string Branch, string Base, string? Worktree, bool Closed, ContextLevel Level);

public sealed record ViewedRequest(string Path, bool Viewed);

public sealed record ModeRequest(string? Mode);

/// <summary>The HTTP endpoints the review page talks to.</summary>
public static class ReviewApi
{
    public static IEndpointRouteBuilder MapReviewApi(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/reviews", ListReviewsAsync);
        var reviews = app.MapGroup("/api/reviews/{id}");
        reviews.MapGet("", GetReviewAsync);
        reviews.MapGet("/tree", GetTreeAsync);
        reviews.MapGet("/content", GetContentAsync);
        reviews.MapGet("/image", GetImageAsync);
        reviews.MapGet("/search", SearchAsync);
        reviews.MapPut("/viewed", SetViewedAsync);
        reviews.MapGet("/commits", GetCommitsAsync);
        reviews.MapGet("/commits/{sha}/files", GetCommitFilesAsync);
        reviews.MapPut("/commits/seen", SetCommitsSeenAsync);
        reviews.MapPost("/azure-devops/refresh", RefreshAzureDevOps);
        reviews.MapPut("/mode", SetModeAsync);
        reviews.MapPost("/folder/open", OpenFolder);
        reviews.MapGet("/feedback/pending", GetPendingFeedbackAsync);
        reviews.MapThreadApi();
        app.MapGet("/api/events", StreamEventsAsync);
        app.MapPageFallback();
        return app;
    }

    private static async Task<IResult> ListReviewsAsync(ReviewRegistry registry, CancellationToken cancellationToken)
    {
        List<SessionReviewResponse> list = [];
        foreach (var review in registry.All)
        {
            var snapshot = review.Snapshot;
            var location = review.Target.Location;
            using (await review.LockAsync(cancellationToken))
            {
                var state = review.State;
                list.Add(new SessionReviewResponse(
                    review.Id,
                    snapshot.RepoName,
                    snapshot.Branch,
                    snapshot.Base,
                    location.GitDir.Contains("/.git/worktrees/", StringComparison.Ordinal) ? Path.GetFileName(Path.TrimEndingDirectorySeparator(location.Root)) : null,
                    state.Closed,
                    LevelOf(review, state)));
            }
        }

        return Results.Ok(list.OrderBy(r => r.RepoName, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Branch, StringComparer.Ordinal));
    }

    /// <summary>Needs you while the agent waits on the review or a thread waits for the developer; done once finished or closed.</summary>
    private static ContextLevel LevelOf(OpenReview review, ReviewState state) =>
        state.Closed || state.Finished is not null ? ContextLevel.Done
        : review.AgentWaiting || state.Threads.Any(thread => !thread.Resolved && thread.Comments.LastOrDefault() is { Author: CommentAuthor.Agent })
            ? ContextLevel.NeedsYou
            : ContextLevel.InProgress;

    private static async Task<IResult> GetReviewAsync(string id, ReviewRegistry registry, CancellationToken cancellationToken)
    {
        if (registry.Find(id) is not { } review)
        {
            return Results.NotFound();
        }

        var snapshot = review.Snapshot;
        var pullRequest = review.AzureDevOps.Current;
        using (await review.LockAsync(cancellationToken))
        {
            var state = review.State;
            var threadsByFile = ThreadViews.All(state, pullRequest)
                .Where(thread => thread.File is not null)
                .ToLookup(thread => thread.File!);
            return Results.Ok(new ReviewResponse(
                review.Id,
                snapshot.RepoName,
                snapshot.RepoRoot,
                snapshot.RepoUrl,
                snapshot.Branch,
                snapshot.Base,
                snapshot.BaseRef,
                snapshot.MergeBase,
                snapshot.Head,
                snapshot.BaseStale,
                snapshot.UncommittedCount,
                [
                    .. snapshot.Files.Select(file => new ReviewFileResponse(
                        file.Path,
                        file.OldPath,
                        file.Status,
                        file.Binary,
                        file.Large,
                        file.BaseBlob,
                        file.HeadBlob,
                        review.IsViewedUnlocked(file),
                        threadsByFile[file.Path].Count(thread => thread.Open),
                        threadsByFile[file.Path].Any(thread => thread.HasDrafts),
                        file.Uncommitted)),
                ],
                state.DraftCount,
                state.Finished,
                state.Closed,
                review.TakenOver,
                review.AgentWaiting,
                PullRequestOf(pullRequest, snapshot.Head),
                new AzureDevOpsResponse(
                    pullRequest.State.ToContractValue(), pullRequest.Message, pullRequest.FetchedAt, pullRequest.Loading),
                snapshot.Mode,
                snapshot.ModeReason,
                snapshot.WorkingTreeVersion,
                state.Batches.FirstOrDefault(batch => batch.DeliveredAt is null)?.Id));
        }
    }

    private static PullRequestResponse? PullRequestOf(PullRequestSnapshot snapshot, string head) =>
        snapshot.PullRequest is not { } pullRequest
            ? null
            : new PullRequestResponse(
                pullRequest.Id,
                pullRequest.Title,
                pullRequest.Url,
                pullRequest.IsDraft,
                snapshot.Iteration?.Id,
                snapshot.Iteration?.SourceCommit,
                snapshot.Iteration?.SourceCommit == head,
                string.IsNullOrWhiteSpace(pullRequest.Description) ? null : pullRequest.Description,
                pullRequest.CreatedBy.Length > 0 ? pullRequest.CreatedBy : null,
                pullRequest.CreatedByMe);

    private static IResult RefreshAzureDevOps(string id, ReviewRegistry registry, PullRequestSync pullRequests)
    {
        if (registry.Find(id) is not { } review)
        {
            return Results.NotFound();
        }

        pullRequests.Start(review);
        return Results.Accepted(value: new { loading = true });
    }

    /// <summary>Shows the review's own folder in the file manager; the request never names a path.</summary>
    private static IResult OpenFolder(string id, ReviewRegistry registry, IFolderOpener folders)
    {
        if (registry.Find(id) is not { } review)
        {
            return Results.NotFound();
        }

        var problem = folders.Open(review.Snapshot.RepoRoot);
        return problem is null
            ? Results.NoContent()
            : Results.Json(new { error = "folder-not-opened", message = problem }, statusCode: StatusCodes.Status500InternalServerError);
    }

    private static async Task<IResult> SetModeAsync(
        string id, ModeRequest? request, ReviewRegistry registry, CancellationToken cancellationToken)
    {
        if (registry.Find(id) is not { } review)
        {
            return Results.NotFound();
        }

        if (!ReviewModes.TryParse(request?.Mode, out var mode))
        {
            return Results.BadRequest(new { error = "invalid-mode", message = "Mode must be 'workingTree' or 'committed'." });
        }

        await registry.SetModeAsync(review, mode, cancellationToken);
        return Results.NoContent();
    }

    /// <summary>Long poll for undelivered feedback that never marks it delivered, so <c>wait_for_feedback</c> still gets it.</summary>
    private static async Task<IResult> GetPendingFeedbackAsync(
        string id, int? waitSec, ReviewRegistry registry, FeedbackWaiter waiter, IHostApplicationLifetime lifetime, CancellationToken cancellationToken)
    {
        if (registry.Find(id) is not { } review)
        {
            return Results.NotFound();
        }

        var seconds = waitSec ?? 60;
        if (seconds is < 1 or > 120)
        {
            return Results.BadRequest(new { error = "invalid-wait", message = "waitSec must be between 1 and 120." });
        }

        // Answering on shutdown keeps a waiting watcher from holding the server up.
        using var ended = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, lifetime.ApplicationStopping);
        try
        {
            return Results.Ok(await waiter.PeekAsync(review, TimeSpan.FromSeconds(seconds), ended.Token));
        }
        catch (OperationCanceledException) when (lifetime.ApplicationStopping.IsCancellationRequested)
        {
            return Results.Json(new { error = "stopping" }, statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> GetTreeAsync(
        string id, ReviewRegistry registry, GitReader git, CancellationToken cancellationToken)
    {
        if (registry.Find(id) is not { } review)
        {
            return Results.NotFound();
        }

        var tree = await review.TreeAsync(git, cancellationToken);
        return Results.Ok(new TreeResponse([.. tree.Select(file => file.Path)]));
    }

    private static async Task<IResult> GetContentAsync(
        string id,
        string? path,
        string? side,
        bool? force,
        string? blob,
        ReviewRegistry registry,
        ReviewContentReader reader,
        CancellationToken cancellationToken)
    {
        if (registry.Find(id) is not { } review)
        {
            return Results.NotFound();
        }

        if (string.IsNullOrEmpty(path) || !Enum.TryParse<ReviewSide>(side ?? "head", ignoreCase: true, out var reviewSide)
            || !Enum.IsDefined(reviewSide))
        {
            return Results.BadRequest();
        }

        var content = await reader.ReadAsync(review, path, reviewSide, force ?? false, cancellationToken, blob);
        return content is null ? Results.NotFound() : Results.Ok(content);
    }

    private static async Task<IResult> GetImageAsync(
        HttpContext context,
        string id,
        string? path,
        string? side,
        string? blob,
        ReviewRegistry registry,
        ReviewContentReader reader,
        CancellationToken cancellationToken)
    {
        if (registry.Find(id) is not { } review)
        {
            return Results.NotFound();
        }

        if (string.IsNullOrEmpty(path) || !Enum.TryParse<ReviewSide>(side ?? "head", ignoreCase: true, out var reviewSide)
            || !Enum.IsDefined(reviewSide))
        {
            return Results.BadRequest();
        }

        if (await reader.ReadImageAsync(review, path, reviewSide, blob, cancellationToken) is not { } image)
        {
            return Results.NotFound();
        }

        // An SVG is a document that can hold scripts; opened on its own it must not run them with this page's access.
        var headers = context.Response.Headers;
        headers.ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; sandbox";
        headers.XContentTypeOptions = "nosniff";
        headers.CacheControl = "no-store";
        return Results.File(image.Bytes, image.ContentType);
    }

    /// <summary>The most files a search answers with.</summary>
    internal const int SearchLimit = 1000;

    private static async Task<IResult> SearchAsync(string id, string? text, ReviewRegistry registry, GitReader git, CancellationToken cancellationToken)
    {
        if (registry.Find(id) is not { } review)
        {
            return Results.NotFound();
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            return Results.BadRequest();
        }

        var snapshot = review.Snapshot;
        var counts = await git.GrepAsync(
            snapshot.RepoRoot, text.Trim(), snapshot.Mode == ReviewMode.WorkingTree ? null : snapshot.Head, cancellationToken);
        var inReview = (await review.TreeAsync(git, cancellationToken)).Select(file => file.Path).ToHashSet(StringComparer.Ordinal);
        var found = counts.Where(pair => inReview.Contains(pair.Key)).OrderBy(pair => pair.Key, StringComparer.Ordinal).ToList();
        return Results.Ok(new SearchResponse(
            [.. found.Take(SearchLimit).Select(pair => new SearchMatch(pair.Key, pair.Value))],
            found.Count > SearchLimit));
    }

    /// <summary>The most commits the Commits tab lists.</summary>
    private const int CommitLimit = 200;

    /// <summary>The page's name for the changes not committed yet, in place of a commit id.</summary>
    private const string Uncommitted = "uncommitted";

    private static async Task<IResult> GetCommitsAsync(string id, ReviewRegistry registry, GitReader git, CancellationToken cancellationToken)
    {
        if (registry.Find(id) is not { } review)
        {
            return Results.NotFound();
        }

        var snapshot = review.Snapshot;
        var commits = await git.CommitsAsync(snapshot.RepoRoot, snapshot.MergeBase, snapshot.Head, CommitLimit, cancellationToken);
        string? seen;
        using (await review.LockAsync(cancellationToken))
        {
            seen = review.State.CommitsSeen;
        }

        return Results.Ok(new CommitsResponse(
            [.. commits.Select(c => new CommitResponse(c.Sha, c.Subject, c.Author, c.AuthoredAt, c.FileCount))],
            (await UncommittedChangesAsync(review, git, cancellationToken)).Count,
            seen));
    }

    private static async Task<IResult> GetCommitFilesAsync(string id, string sha, ReviewRegistry registry, GitReader git, CancellationToken cancellationToken)
    {
        if (registry.Find(id) is not { } review)
        {
            return Results.NotFound();
        }

        var snapshot = review.Snapshot;
        IReadOnlyList<ChangedFile> files;
        if (sha == Uncommitted)
        {
            files = await UncommittedChangesAsync(review, git, cancellationToken);
        }
        else
        {
            // Only the branch's own commits, so the route cannot read other history.
            var commits = await git.CommitsAsync(snapshot.RepoRoot, snapshot.MergeBase, snapshot.Head, CommitLimit, cancellationToken);
            if (commits.FirstOrDefault(c => c.Sha == sha) is null)
            {
                return Results.NotFound(new { error = "commit-not-on-branch", message = $"Commit {sha} is not one of the branch's commits." });
            }

            files = await git.CommitChangesAsync(snapshot.RepoRoot, sha, cancellationToken);
        }

        return Results.Ok(files.Select(file => new ReviewFileResponse(
            file.Path, file.OldPath, file.Status, file.Binary, file.Large, file.BaseBlob, file.HeadBlob, false, 0, false, file.Uncommitted)));
    }

    /// <summary>The working tree files that differ from the branch tip, compared with the tip; none outside working tree mode.</summary>
    private static async Task<IReadOnlyList<ChangedFile>> UncommittedChangesAsync(OpenReview review, GitReader git, CancellationToken cancellationToken)
    {
        var snapshot = review.Snapshot;
        if (snapshot.Mode != ReviewMode.WorkingTree)
        {
            return [];
        }

        List<ChangedFile> files = [];
        foreach (var file in snapshot.Files.Where(f => f.Uncommitted))
        {
            var atTip = await git.BlobAtAsync(snapshot.RepoRoot, snapshot.Head, file.Path, cancellationToken);
            var renamedFrom = atTip is null && file.OldPath is { } oldPath
                && await git.BlobAtAsync(snapshot.RepoRoot, snapshot.Head, oldPath, cancellationToken) is { } oldBlob
                    ? (Path: oldPath, Blob: oldBlob)
                    : ((string Path, string Blob)?)null;
            atTip ??= renamedFrom?.Blob;
            if (atTip == file.HeadBlob && renamedFrom is null)
            {
                continue;
            }

            var status = renamedFrom is not null ? ChangeStatus.Renamed
                : atTip is null ? ChangeStatus.Added
                : file.HeadBlob is null ? ChangeStatus.Deleted
                : ChangeStatus.Modified;
            files.Add(file with { BaseBlob = atTip, Status = status, OldPath = renamedFrom?.Path });
        }

        return files;
    }

    private static async Task<IResult> SetCommitsSeenAsync(
        string id, CommitsSeenRequest? request, ReviewRegistry registry, CancellationToken cancellationToken)
    {
        if (registry.Find(id) is not { } review)
        {
            return Results.NotFound();
        }

        if (string.IsNullOrEmpty(request?.Commit))
        {
            return Results.BadRequest(new { error = "invalid-commit", message = "Name the newest commit the developer saw." });
        }

        await review.SeeCommitsAsync(request.Commit, cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> SetViewedAsync(
        string id, ViewedRequest? request, ReviewRegistry registry, CancellationToken cancellationToken)
    {
        if (registry.Find(id) is not { } review)
        {
            return Results.NotFound();
        }

        if (request?.Path is null)
        {
            return Results.BadRequest();
        }

        return await review.SetViewedAsync(request.Path, request.Viewed, cancellationToken) ? Results.NoContent() : Results.NotFound();
    }

    private static async Task StreamEventsAsync(
        HttpContext context,
        string? review,
        ReviewRegistry registry,
        ReviewEvents events,
        ServerSession session,
        IHostApplicationLifetime lifetime)
    {
        if (review is null || registry.Find(review) is null)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        using var subscription = events.Subscribe(review);
        await EventStream.WriteAsync(context, subscription.Reader, session.KeepAliveInterval, lifetime.ApplicationStopping);
    }
}
