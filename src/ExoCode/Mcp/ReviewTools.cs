using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using ExoCode.Cli;
using ExoCode.Reviews;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace ExoCode.Mcp;

/// <summary>The tools an agent uses to run a review loop with the developer.</summary>
[McpServerToolType]
public sealed class ReviewTools(
    ReviewRegistry registry,
    ReviewComments comments,
    ReviewPointers pointers,
    ReviewExplanations explanations,
    FeedbackWaiter waiter,
    ReviewEvents events,
    PullRequestSync pullRequests,
    IBrowserLauncher browser)
{
    /// <summary>Set to <c>1</c> to open reviews without launching the browser.</summary>
    public const string NoBrowserVariable = "EXOCODE_NO_BROWSER";

    public const int DefaultTimeoutSec = 600;

    [McpServerTool(Name = "open_review", UseStructuredContent = true)]
    [Description("Open a review of a branch in the developer's browser and return its id and the background watch command. Call again after a restart; existing comments are kept.")]
    public Task<OpenReviewResult> OpenReviewAsync(
        [Description("Absolute path of the repo or any folder inside it.")] string repoPath,
        [Description("Branch to review. Defaults to the checked-out branch.")] string? branch = null,
        [Description("Branch to compare against. Defaults to the repo's default branch.")] string? @base = null,
        [Description("'workingTree' shows uncommitted edits as they are saved, 'committed' shows commits only. Defaults to 'workingTree'; a branch that is not checked out is shown committed.")] string? mode = null,
        [Description("Take over a review of this branch that another ExoCode session has open. Only when the developer agreed to it.")] bool takeOver = false,
        CancellationToken cancellationToken = default) =>
        RunAsync(async () =>
        {
            ReviewMode? reviewMode = mode is null ? null
                : ReviewModes.TryParse(mode, out var parsed) ? parsed
                : throw new McpException("mode must be 'workingTree' or 'committed'.");
            OpenedReview opened;
            try
            {
                opened = await registry.OpenAsync(repoPath, branch, @base, reviewMode, takeOver, cancellationToken);
            }
            catch (BranchInUseException exception)
            {
                throw new McpException(
                    $"{exception.Message} Ask the developer whether to take it over. If they agree, call open_review again with "
                    + "takeOver: true; the other session then stops saving and its page says the review moved here.",
                    exception);
            }

            var review = registry.Find(opened.Id)!;
            var snapshot = review.Snapshot;

            var pageOpen = pointers.PageOpen(review.Id);
            if (!pageOpen && registry.All.FirstOrDefault(other => other.Id != review.Id && pointers.PageOpen(other.Id)) is { } shown)
            {
                events.Publish(new ReviewOpened(shown.Id, review.Id));
                pageOpen = true;
            }

            var browserOpened = !pageOpen && Environment.GetEnvironmentVariable(NoBrowserVariable) != "1";
            if (browserOpened)
            {
                browser.Open(opened.Url);
            }

            int openThreads;
            var pullRequest = review.AzureDevOps.Current;
            using (await review.LockAsync(cancellationToken))
            {
                var threads = ThreadViews.All(review.State, pullRequest);
                openThreads = threads.Count(thread => thread.Open);
                WriteAgentView(review, snapshot, threads);
            }

            return new OpenReviewResult(
                review.Id,
                opened.Url.AbsoluteUri,
                snapshot.Branch,
                snapshot.Base,
                snapshot.Head,
                snapshot.Files.Count,
                openThreads,
                PullRequestInfo.Of(pullRequest),
                AzureDevOpsInfo.Of(pullRequest),
                browserOpened,
                snapshot.Mode,
                snapshot.ModeReason,
                FeedbackWatch.CommandFor(snapshot.RepoRoot, review.Id),
                pointers.LinkPattern(review.Id),
                pageOpen);
        });

    [McpServerTool(Name = "point_at", UseStructuredContent = true)]
    [Description("Point the developer at one place: the open review page offers to show the lines, and the result holds their link. When pageOpen is true, name the lines in the chat as plain path:start-end text; when false, write the link. Does not open the browser.")]
    public Task<PointAtResult> PointAtAsync(
        [Description("The id open_review returned.")] string reviewId,
        [Description("Path of the file in the repo, with forward slashes.")] string file,
        [Description("First line, 1-based.")] int startLine,
        [Description("Last line. Defaults to startLine.")] int? endLine = null,
        [Description("'head' for the branch side, 'base' for the default branch side.")] string side = "head",
        CancellationToken cancellationToken = default) =>
        RunAsync(async () =>
        {
            var review = await FindOpenAsync(reviewId, cancellationToken);
            var pointer = await pointers.PointAsync(review, file, side, startLine, endLine, cancellationToken);
            return new PointAtResult(pointer.Url, pointer.PageOpen);
        });

    [McpServerTool(Name = "explain", UseStructuredContent = true)]
    [Description("Explain code in ExoCode: a title, a Markdown summary and steps, each a note on lines of a file. The page shows it as a card on its Conversation tab and each note under its lines, until the developer dismisses it. Mention it in the chat in one line; do not repeat its text. At most 12 steps.")]
    public Task<ExplainResult> ExplainAsync(
        [Description("The id open_review returned.")] string reviewId,
        [Description("A short name, at most 120 characters, such as 'How retries work'.")] string title,
        [Description("Markdown that ties the steps together, at most 4,000 characters.")] string summary,
        [Description("The places in order: file, startLine, optional endLine and side ('head' or 'base'), and a Markdown note of at most 1,000 characters.")] ExplainStep[] steps,
        CancellationToken cancellationToken = default) =>
        RunAsync(async () =>
        {
            var review = await FindOpenAsync(reviewId, cancellationToken);
            return await explanations.ExplainAsync(
                review,
                title,
                summary,
                [.. (steps ?? []).Select(step => new ExplanationStepRequest(step.File, step.StartLine, step.EndLine, step.Side, step.Note))],
                cancellationToken);
        });

    [McpServerTool(Name = "wait_for_feedback", UseStructuredContent = true)]
    [Description("Wait until the developer sends comments or finishes the review. Returns status 'feedback' with the comments (with finished: true when the developer finished with them, so close the review after handling them), 'finished', or 'pending' when the timeout passes; call again on 'pending'. A finish carries requestHumanReview: true when the developer asked for a human review of the pull request, createPullRequest: true when they asked for a pull request to be opened, or reviewOutcome (approve, approveWithComments, commentsForAuthor) on someone else's pull request, with nextSteps saying what to do after closing the review.")]
    public Task<FeedbackResult> WaitForFeedbackAsync(
        [Description("The id open_review returned.")] string reviewId,
        IProgress<ProgressNotificationValue> progress,
        [Description("Seconds to wait before returning 'pending'."), Range(1, 3600)] int timeoutSec = DefaultTimeoutSec,
        CancellationToken cancellationToken = default) =>
        RunAsync(async () =>
        {
            if (timeoutSec is < 1 or > 3600)
            {
                throw new McpException("timeoutSec must be between 1 and 3600.");
            }

            var review = await FindOpenAsync(reviewId, cancellationToken);
            var reporter = new Progress(progress);
            return await waiter.WaitAsync(review, TimeSpan.FromSeconds(timeoutSec), reporter, cancellationToken);
        });

    [McpServerTool(Name = "reply_to_comment", UseStructuredContent = true)]
    [Description("Reply to a thread as the agent. The reply shows on the developer's page at once. Replies to Azure DevOps threads (ids starting with ado_) stay in ExoCode and are never posted to Azure DevOps.")]
    public Task<AgentReplyResult> ReplyToCommentAsync(
        [Description("The id open_review returned.")] string reviewId,
        [Description("The thread to reply in.")] string threadId,
        [Description("Markdown.")] string body,
        [Description("true resolves the thread, false reopens it, omit to leave it. A reply that asks the developer something keeps the thread open.")] bool? resolved = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(async () =>
        {
            var review = await FindOpenAsync(reviewId, cancellationToken);
            return await comments.AgentReplyAsync(review, threadId, body, resolved, cancellationToken);
        });

    [McpServerTool(Name = "refresh_review", UseStructuredContent = true)]
    [Description("Pick up new commits, and saved files in working tree mode, now and list the files and threads that changed since the agent last opened or refreshed the review.")]
    public Task<RefreshResult> RefreshReviewAsync(
        [Description("The id open_review returned.")] string reviewId,
        CancellationToken cancellationToken = default) =>
        RunAsync(async () =>
        {
            var review = await FindOpenAsync(reviewId, cancellationToken);
            await registry.RefreshNowAsync(review, cancellationToken);
            await pullRequests.Start(review).Completed.WaitAsync(cancellationToken);
            var snapshot = review.Snapshot;
            var pullRequest = review.AzureDevOps.Current;

            using (await review.LockAsync(cancellationToken))
            {
                var threads = ThreadViews.All(review.State, pullRequest);
                var changes = AgentViewChanges.Since(review.State.LastAgentView, snapshot, threads);
                WriteAgentView(review, snapshot, threads);
                return new RefreshResult(
                    review.Id,
                    changes.PreviousHead,
                    snapshot.Head,
                    snapshot.Files.Count,
                    changes.ChangedFiles,
                    changes.OutdatedThreads,
                    PullRequestInfo.Of(pullRequest),
                    AzureDevOpsInfo.Of(pullRequest));
            }
        });

    [McpServerTool(Name = "get_review_status", UseStructuredContent = true, ReadOnly = true)]
    [Description("Report the developer's progress: files viewed, drafts not sent, batches sent and received, thread counts, whether the developer finished (and asked for a human review, a new pull request or a review outcome, with nextSteps) and whether the review is closed.")]
    public Task<StatusResult> GetReviewStatusAsync(
        [Description("The id open_review returned.")] string reviewId,
        CancellationToken cancellationToken = default) =>
        RunAsync(async () =>
        {
            var review = Find(reviewId);
            var snapshot = review.Snapshot;
            using (await review.LockAsync(cancellationToken))
            {
                var state = review.State;
                var threads = ThreadViews.All(state, review.AzureDevOps.Current);
                return new StatusResult(
                    review.Id,
                    snapshot.Branch,
                    snapshot.Head,
                    snapshot.Files.Count(review.IsViewedUnlocked),
                    snapshot.Files.Count,
                    state.DraftCount,
                    state.Batches.Count(batch => batch.Kind == BatchKind.Feedback),
                    state.Batches.Count(batch => batch.DeliveredAt is null),
                    threads.Count(thread => thread.Open),
                    threads.Count(thread => !thread.Open),
                    threads.Count(thread => thread.Outdated),
                    threads.Count(thread => thread.Source == ReviewThread.AzureDevOpsSource),
                    state.Finished is not null,
                    state.Closed,
                    events.SubscriberCount(review.Id) > 0,
                    state.Finished?.RequestHumanReview == true,
                    state.Finished?.CreatePullRequest == true,
                    state.Finished?.Outcome,
                    state.Finished is { } finished ? FinishNextSteps.For(finished.Choices) : null);
            }
        });

    [McpServerTool(Name = "close_review", UseStructuredContent = true, Destructive = false)]
    [Description("Close the review when the work is done. The page stops taking comments until open_review is called again.")]
    public Task<CloseResult> CloseReviewAsync(
        [Description("The id open_review returned.")] string reviewId,
        CancellationToken cancellationToken = default) =>
        RunAsync(async () =>
        {
            var review = Find(reviewId);
            await registry.CloseAsync(review, cancellationToken);
            return new CloseResult(review.Id, true);
        });

    private OpenReview Find(string reviewId) =>
        registry.Find(reviewId)
        ?? throw new McpException($"Review {reviewId} is not open in this ExoCode session. Call open_review first.");

    private async Task<OpenReview> FindOpenAsync(string reviewId, CancellationToken cancellationToken)
    {
        var review = Find(reviewId);
        using (await review.LockAsync(cancellationToken))
        {
            return review.State.Closed ? throw ReviewRequestException.NotOpen(review) : review;
        }
    }

    // Called under the review's lock.
    private static void WriteAgentView(OpenReview review, ReviewSnapshot snapshot, IReadOnlyList<ThreadView> threads)
    {
        review.State.LastAgentView = AgentView.Of(snapshot, threads);
        review.Save();
    }

    private static async Task<T> RunAsync<T>(Func<Task<T>> tool)
    {
        try
        {
            return await tool();
        }
        catch (ExoException exception)
        {
            throw new McpException(exception.Message, exception);
        }
        catch (Exception exception) when (ToolFailure.IsUnexpected(exception))
        {
            throw ToolFailure.Unexpected(exception);
        }
    }

    private sealed class Progress(IProgress<ProgressNotificationValue> target) : IProgress<WaitProgress>
    {
        public void Report(WaitProgress value) => target.Report(new ProgressNotificationValue
        {
            Progress = value.WaitedSec,
            Total = value.TimeoutSec,
            Message = value.Message,
        });
    }
}
