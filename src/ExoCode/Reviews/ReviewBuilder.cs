using System.Text.RegularExpressions;
using ExoCode.Git;

namespace ExoCode.Reviews;

/// <summary>Compares a branch, or its working tree, with its base.</summary>
public sealed partial class ReviewBuilder(GitReader git)
{
    /// <summary>
    /// Resolves the base, tries to bring its remote copy up to date, then compares in <paramref name="mode"/>, or in
    /// committed mode when the branch is not checked out.
    /// </summary>
    public async Task<ReviewSnapshot> OpenAsync(ReviewTarget target, ReviewMode mode, CancellationToken cancellationToken)
    {
        var root = target.Location.Root;
        var baseBranch = target.RequestedBase is { } requested
            ? BranchName(requested)
            : await git.FindDefaultBranchAsync(root, cancellationToken);
        var baseStale = !await git.FetchAsync(root, baseBranch, cancellationToken);
        var repoUrl = RepoWebUrl.From(await git.RemoteUrlAsync(root, cancellationToken));
        return await CompareAsync(target, baseBranch, baseStale, repoUrl, mode, cancellationToken);
    }

    /// <summary>Compares again in <paramref name="mode"/>, against the same base and without fetching.</summary>
    public Task<ReviewSnapshot> RebuildAsync(
        ReviewTarget target, ReviewSnapshot previous, ReviewMode mode, CancellationToken cancellationToken) =>
        CompareAsync(target, previous.Base, previous.BaseStale, previous.RepoUrl, mode, cancellationToken);

    private async Task<ReviewSnapshot> CompareAsync(
        ReviewTarget target, string baseBranch, bool baseStale, string? repoUrl, ReviewMode mode, CancellationToken cancellationToken)
    {
        var root = target.Location.Root;
        var remoteBase = $"refs/remotes/{GitReader.Remote}/{baseBranch}";
        var localBase = $"refs/heads/{baseBranch}";
        var branchRef = $"refs/heads/{target.Branch}";
        var refs = await git.ReadRefsAsync(root, [remoteBase, localBase, branchRef], cancellationToken);

        // The remote copy of the base wins over the local branch.
        var baseRef = refs.ContainsKey(remoteBase) ? $"{GitReader.Remote}/{baseBranch}"
            : refs.ContainsKey(localBase) ? baseBranch
            : throw new ExoCodeException($"Base branch '{baseBranch}' does not exist.");
        var head = refs.GetValueOrDefault(branchRef)
            ?? throw new ExoCodeException($"Branch '{target.Branch}' does not exist.");
        var mergeBase = await git.MergeBaseAsync(root, baseRef, target.Branch, cancellationToken);

        var status = await git.StatusAsync(root, cancellationToken);
        var checkedOut = status.Branch == target.Branch;
        var workingTree = mode == ReviewMode.WorkingTree && checkedOut;

        // In working tree mode the uncommitted files are part of the review, so none are left out of it.
        var uncommitted = checkedOut && !workingTree ? status.UncommittedCount : 0;

        var files = workingTree
            ? await git.WorkingTreeChangesAsync(root, mergeBase, status.UncommittedPaths ?? new HashSet<string>(), cancellationToken)
            : await git.ChangesAsync(root, mergeBase, head, cancellationToken);

        return new ReviewSnapshot(
            RepoName: RepoName(target.Location, repoUrl),
            RepoRoot: root,
            Branch: target.Branch,
            Base: baseBranch,
            BaseRef: baseRef,
            MergeBase: mergeBase,
            Head: head,
            BaseStale: baseStale,
            UncommittedCount: uncommitted,
            Files: files,
            Mode: workingTree ? ReviewMode.WorkingTree : ReviewMode.Committed,
            ModeReason: checkedOut ? null : ReviewSnapshot.BranchNotCheckedOut,
            WorkingTreeVersion: workingTree ? ReviewSnapshot.VersionOf(files) : null,
            RepoUrl: repoUrl);
    }

    /// <summary>The branch a base names, so <c>origin/main</c> and <c>refs/heads/main</c> both mean <c>main</c>.</summary>
    /// <exception cref="ExoCodeException">The name is not a plain branch name, so git could read it as an option or a refspec.</exception>
    public static string BranchName(string requestedBase)
    {
        var name = requestedBase;
        foreach (var prefix in (string[])["refs/heads/", $"refs/remotes/{GitReader.Remote}/", $"{GitReader.Remote}/"])
        {
            if (requestedBase.StartsWith(prefix, StringComparison.Ordinal))
            {
                name = requestedBase[prefix.Length..];
                break;
            }
        }

        return name.Length == 0 || name[0] is '-' or '+' || NotInBranchNames().IsMatch(name)
            ? throw new ExoCodeException($"'{requestedBase}' is not a valid base branch name.")
            : name;
    }

    /// <summary>Text git never allows in a branch name; ':' would also make the name a refspec.</summary>
    [GeneratedRegex(@"[\s:~^?*\[\\]|\.\.|@\{")]
    private static partial Regex NotInBranchNames();

    /// <summary>
    /// The repo's name on its web host, else the name of the repo's main folder, which a linked worktree's own
    /// folder is not.
    /// </summary>
    public static string RepoName(RepoLocation location, string? repoUrl)
    {
        if (repoUrl is not null)
        {
            return Uri.UnescapeDataString(repoUrl.TrimEnd('/').Split('/')[^1]);
        }

        var worktrees = location.GitDir.IndexOf("/.git/worktrees/", StringComparison.Ordinal);
        var mainFolder = worktrees >= 0 ? location.GitDir[..worktrees] : location.Root;
        return mainFolder.TrimEnd('/').Split('/')[^1];
    }
}
