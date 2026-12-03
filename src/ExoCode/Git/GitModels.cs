namespace ExoCode.Git;

/// <summary>The working tree root and git folder of a repo, both with forward slashes.</summary>
public sealed record RepoLocation(string Root, string GitDir);

public enum ChangeStatus
{
    Added,
    Modified,
    Deleted,
    Renamed,
}

/// <summary>A file that differs between the merge base and the branch tip, or the working tree.</summary>
/// <param name="BaseBlob">The blob at the merge base, or null when the file was added.</param>
/// <param name="HeadBlob">The blob on the branch side, or null when the file was deleted.</param>
/// <param name="Uncommitted">True when the branch side is working tree content that differs from the branch tip.</param>
public sealed record ChangedFile(
    string Path,
    string? OldPath,
    ChangeStatus Status,
    bool Binary,
    bool Large,
    string? BaseBlob,
    string? HeadBlob,
    bool Uncommitted = false);

/// <summary>The working tree's checked-out branch, null when HEAD is detached, and its count of uncommitted files.</summary>
/// <param name="UncommittedPaths">The paths that differ from HEAD, untracked files and both sides of a rename included.</param>
public sealed record WorkingTreeStatus(string? Branch, int UncommittedCount, IReadOnlySet<string>? UncommittedPaths = null);

/// <summary>A file in a commit's tree.</summary>
public sealed record TreeFile(string Path, string Blob);

/// <summary>A commit on the branch, as a pull request's commit list shows it.</summary>
/// <param name="FileCount">Files changed against the first parent.</param>
public sealed record CommitSummary(string Sha, string Subject, string Author, DateTimeOffset AuthoredAt, int FileCount);
