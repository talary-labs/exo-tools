namespace ExoCode.Reviews;

/// <summary>Builds the comments the agent receives for a feedback batch.</summary>
internal static class FeedbackComments
{
    /// <summary>The comments of a feedback batch with their context, ordered by file, line and creation time.</summary>
    public static IReadOnlyList<FeedbackComment> Of(
        ReviewState state, FeedbackBatch batch, PullRequestSnapshot? pullRequest = null)
    {
        var ids = batch.CommentIds.ToHashSet();
        List<(FeedbackComment Comment, int Line, DateTime CreatedAt)> found = [];

        foreach (var thread in state.Threads)
        {
            if (thread.IsAzureDevOps)
            {
                found.AddRange(AzureDevOpsFeedback(thread, ids, pullRequest ?? PullRequestSnapshot.None)
                    .Select(feedback => (feedback.Comment, feedback.Comment.Lines?[0] ?? 0, feedback.CreatedAt)));
                continue;
            }

            for (var index = 0; index < thread.Comments.Count; index++)
            {
                var comment = thread.Comments[index];
                if (!ids.Contains(comment.Id))
                {
                    continue;
                }

                var previous = index > 0 ? thread.Comments[index - 1] : null;
                var replyTo = previous is null
                    ? comment.ReplyTo
                    : new ReplyTo(ReviewThread.ExoCodeSource, AuthorView.Of(previous.Author).Name, previous.Body);

                var anchor = thread.Anchor;
                var position = thread.Position;
                var feedback = new FeedbackComment(
                    thread.Id,
                    comment.Id,
                    position?.File ?? anchor.File,
                    ThreadView.SideName(thread.Side),
                    position is null ? [anchor.StartLine, anchor.EndLine] : [position.StartLine, position.EndLine],
                    position?.Commit ?? anchor.Commit,
                    anchor.Code,
                    comment.Body,
                    thread.Outdated,
                    replyTo,
                    WorkingTree: anchor.WorkingTree ? true : null);
                found.Add((feedback, feedback.Lines?[0] ?? 0, comment.CreatedAt));
            }
        }

        return
        [
            .. found
                .OrderBy(entry => entry.Comment.File is null)
                .ThenBy(entry => entry.Comment.File, StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.Line)
                .ThenBy(entry => entry.CreatedAt)
                .Select(entry => entry.Comment),
        ];
    }

    /// <summary>
    /// Feedback for the local replies in an Azure DevOps thread, located where the thread is now (or its reported
    /// lines when outdated), with no location for a thread without lines.
    /// </summary>
    private static IEnumerable<(FeedbackComment Comment, DateTime CreatedAt)> AzureDevOpsFeedback(
        ReviewThread thread, HashSet<string> ids, PullRequestSnapshot pullRequest)
    {
        var adoThreadId = thread.AdoThreadId ?? 0;
        var placed = pullRequest.Find(adoThreadId);
        var comments = ThreadViews.Comments(adoThreadId, placed, thread);
        var anchor = placed?.Anchor;
        var position = placed?.Position;

        for (var index = 0; index < comments.Count; index++)
        {
            if (comments[index].Local is not { } comment || !ids.Contains(comment.Id))
            {
                continue;
            }

            var previous = index > 0 ? comments[index - 1] : null;
            var replyTo = previous switch
            {
                null => null,
                { Ado: { } ado } => new ReplyTo(ReviewThread.AzureDevOpsSource, ado.Author, ado.Body),
                { Local: { } local } => new ReplyTo(ReviewThread.ExoCodeSource, AuthorView.Of(local.Author).Name, local.Body),
                _ => null,
            };

            var located = placed?.Side is { } side && anchor is not null;
            var feedback = new FeedbackComment(
                thread.Id,
                comment.Id,
                position?.File ?? anchor?.File ?? placed?.File,
                located ? ThreadView.SideName(placed!.Side!.Value) : null,
                !located ? null : position is null ? [anchor!.StartLine, anchor.EndLine] : [position.StartLine, position.EndLine],
                located ? position?.Commit ?? anchor!.Commit : null,
                located ? anchor!.Code : null,
                comment.Body,
                placed?.Outdated ?? true,
                replyTo,
                pullRequest.DiscussionUrl(adoThreadId));
            yield return (feedback, comment.CreatedAt);
        }
    }
}
