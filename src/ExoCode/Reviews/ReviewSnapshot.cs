using System.Security.Cryptography;
using System.Text;
using ExoCode.Git;

namespace ExoCode.Reviews;

/// <summary>What the branch side of a review shows: the working tree or the branch tip.</summary>
public enum ReviewMode
{
    WorkingTree,
    Committed,
}

/// <summary>The names of the review modes in requests: <c>workingTree</c> and <c>committed</c>.</summary>
public static class ReviewModes
{
    public static bool TryParse(string? value, out ReviewMode mode)
    {
        switch (value)
        {
            case "workingTree":
                mode = ReviewMode.WorkingTree;
                return true;
            case "committed":
                mode = ReviewMode.Committed;
                return true;
            default:
                mode = default;
                return false;
        }
    }
}

/// <summary>Which branch of which repo a review shows, and the base the developer asked for, if any.</summary>
public sealed record ReviewTarget(RepoLocation Location, string Branch, string? RequestedBase);

/// <summary>A review's comparison at one branch tip, or at one state of the working tree.</summary>
/// <param name="BaseStale">True when the remote copy of the base could not be brought up to date.</param>
/// <param name="UncommittedCount">Uncommitted files the review leaves out: counted in committed mode when the branch is checked out.</param>
/// <param name="ModeReason">Why the review shows committed code although the working tree was asked for, or null.</param>
/// <param name="WorkingTreeVersion">Identifies the compared working tree content; null in committed mode.</param>
/// <param name="RepoUrl">The repo's web page, or null when its remote has none.</param>
public sealed record ReviewSnapshot(
    string RepoName,
    string RepoRoot,
    string Branch,
    string Base,
    string BaseRef,
    string MergeBase,
    string Head,
    bool BaseStale,
    int UncommittedCount,
    IReadOnlyList<ChangedFile> Files,
    ReviewMode Mode = ReviewMode.Committed,
    string? ModeReason = null,
    string? WorkingTreeVersion = null,
    string? RepoUrl = null)
{
    /// <summary>The <see cref="ModeReason"/> of a review whose branch is not checked out in its working tree.</summary>
    public const string BranchNotCheckedOut = "branch-not-checked-out";

    /// <summary>
    /// Whether this compares other code than <paramref name="previous"/>; with <paramref name="includeNotices"/>, also
    /// whether the mode reason or the uncommitted count changed.
    /// </summary>
    public bool ChangedFrom(ReviewSnapshot previous, bool includeNotices) =>
        previous.Head != Head
        || previous.MergeBase != MergeBase
        || previous.Mode != Mode
        || previous.WorkingTreeVersion != WorkingTreeVersion
        || (includeNotices && (previous.ModeReason != ModeReason || previous.UncommittedCount != UncommittedCount));

    public ChangedFile? FindFile(string path) =>
        Files.FirstOrDefault(file => string.Equals(file.Path, path, StringComparison.Ordinal));

    /// <summary>A hash of every changed path and its branch blob, which changes whenever the listed content does.</summary>
    public static string VersionOf(IReadOnlyList<ChangedFile> files)
    {
        var lines = files
            .Select(file => $"{file.Path}:{file.HeadBlob ?? "-"}")
            .Order(StringComparer.Ordinal);
        return Convert.ToHexStringLower(SHA1.HashData(Encoding.UTF8.GetBytes(string.Join('\n', lines))));
    }
}
