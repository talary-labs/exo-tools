using ExoCode.Git;

namespace ExoCode.Reviews;

/// <summary>A pointer link, and whether a review page heard about it.</summary>
public sealed record PointResult(string Url, bool PageOpen);

/// <summary>Lines of one side of a file that a pointer or an explanation step names, checked against the review.</summary>
/// <param name="Blob">The blob the lines are in, working tree content included.</param>
internal sealed record PointedLines(string File, ReviewSide Side, int StartLine, int EndLine, string Blob, string Code);

/// <summary>Makes pointer links to lines of a review and shows them on the open review page.</summary>
public sealed class ReviewPointers(GitReader git, IReviewServer server, ReviewEvents events)
{
    /// <summary>The pointer link address with <c>{path}</c>, <c>{start}</c> and <c>{end}</c> placeholders.</summary>
    public string LinkPattern(string reviewId) => PointerLinks.Pattern(server.Port, reviewId);

    /// <summary>Whether a review page follows the review's live events.</summary>
    public bool PageOpen(string reviewId) => events.SubscriberCount(reviewId) > 0;

    public string Link(string reviewId, string file, ReviewSide side, int startLine, int endLine) =>
        PointerLinks.For(server.Port, reviewId, file, side, startLine, endLine);

    /// <summary>The link to lines of a file; an open review page offers to show them.</summary>
    /// <param name="endLine">Defaults to <paramref name="startLine"/>.</param>
    /// <exception cref="ReviewRequestException">The file, side or lines are not valid.</exception>
    public async Task<PointResult> PointAsync(
        OpenReview review, string? file, string? side, int startLine, int? endLine, CancellationToken cancellationToken)
    {
        var lines = await ResolveAsync(review, file, side, startLine, endLine, cancellationToken);
        events.Publish(AgentPointed.AtLines(review.Id, lines.File, ThreadView.SideName(lines.Side), lines.StartLine, lines.EndLine));
        return new PointResult(Link(review.Id, lines.File, lines.Side, lines.StartLine, lines.EndLine), PageOpen(review.Id));
    }

    /// <exception cref="ReviewRequestException">The file, side or lines are not valid.</exception>
    internal async Task<PointedLines> ResolveAsync(
        OpenReview review, string? file, string? side, int startLine, int? endLine, CancellationToken cancellationToken)
    {
        var reviewSide = ReviewSides.Parse(side, missing: ReviewSide.Head);
        var lastLine = endLine ?? startLine;
        var snapshot = review.Snapshot;
        var content = await SideContent.FindAsync(git, review, snapshot, file, reviewSide, cancellationToken);
        var code = await content.CodeAsync(git, snapshot.RepoRoot, startLine, lastLine, cancellationToken);
        return new PointedLines(file!, reviewSide, startLine, lastLine, content.Blob, code);
    }
}

/// <summary>Addresses that open the review page at lines of a file; they never carry the session token.</summary>
public static class PointerLinks
{
    public static string For(int port, string reviewId, string file, ReviewSide side, int startLine, int endLine)
    {
        var lines = startLine == endLine ? $"{startLine}" : $"{startLine}-{endLine}";
        return $"{PageAddress(port, reviewId)}?file={EscapePath(file)}&lines={lines}&side={ThreadView.SideName(side)}";
    }

    public static string Pattern(int port, string reviewId) =>
        $"{PageAddress(port, reviewId)}?file={{path}}&lines={{start}}-{{end}}&side=head";

    private static string PageAddress(int port, string reviewId) => $"http://127.0.0.1:{port}/reviews/{reviewId}";

    // Slashes stay readable, as the page reads the path from the query either way.
    private static string EscapePath(string path) => Uri.EscapeDataString(path).Replace("%2F", "/", StringComparison.Ordinal);
}
