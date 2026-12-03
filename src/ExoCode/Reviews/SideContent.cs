using ExoCode.Git;

namespace ExoCode.Reviews;

/// <summary>The content a review shows for a file on one side.</summary>
/// <param name="Path">The file's path in <paramref name="Commit"/>.</param>
/// <param name="WorkingTree">True when <paramref name="Blob"/> is uncommitted working tree content.</param>
internal sealed record SideBlob(string Commit, string Path, string Blob, bool WorkingTree)
{
    /// <summary>The code on lines <paramref name="startLine"/> to <paramref name="endLine"/>.</summary>
    /// <exception cref="ReviewRequestException">The lines are not in the content.</exception>
    public async Task<string> CodeAsync(GitReader git, string repoRoot, int startLine, int endLine, CancellationToken cancellationToken)
    {
        var lines = await BlobLines.ReadAsync(git, repoRoot, Blob, cancellationToken);
        return startLine < 1 || startLine > endLine || endLine > lines.Count
            ? throw ReviewRequestException.Invalid(
                "invalid-lines",
                $"'{Path}' has {lines.Count} lines on this side. Lines must be within 1 and {lines.Count}, with the first line not after the last.")
            : lines.Slice(startLine, endLine);
    }
}

/// <summary>Finds the content a review shows for a file on one side, for the comments and explanations written on it.</summary>
internal static class SideContent
{
    public static async Task<SideBlob> FindAsync(
        GitReader git, OpenReview review, ReviewSnapshot snapshot, string? file, ReviewSide side, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(file))
        {
            throw ReviewRequestException.Invalid("invalid-file", "The file is missing.");
        }

        if (snapshot.FindFile(file) is { } changed)
        {
            if (changed.Binary)
            {
                throw ReviewRequestException.Invalid("invalid-file", $"'{file}' is binary.");
            }

            return side == ReviewSide.Head
                ? new SideBlob(snapshot.Head, changed.Path,
                    changed.HeadBlob ?? throw ReviewRequestException.Invalid("invalid-side", $"'{file}' is deleted on the branch."),
                    changed.Uncommitted)
                : new SideBlob(snapshot.MergeBase, changed.OldPath ?? changed.Path,
                    changed.BaseBlob ?? throw ReviewRequestException.Invalid("invalid-side", $"'{file}' does not exist at the merge base."),
                    false);
        }

        var tree = await review.TreeAsync(git, cancellationToken);
        var unchanged = tree.FirstOrDefault(entry => string.Equals(entry.Path, file, StringComparison.Ordinal))
            ?? throw ReviewRequestException.Invalid("invalid-file", $"'{file}' is not in the review.");

        return side == ReviewSide.Head
            ? new SideBlob(snapshot.Head, unchanged.Path, unchanged.Blob, false)
            : throw ReviewRequestException.Invalid("invalid-side", $"'{file}' is unchanged; use the branch side.");
    }
}
