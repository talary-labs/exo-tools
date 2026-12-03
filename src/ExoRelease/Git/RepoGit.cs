namespace ExoRelease.Git;

/// <summary>Where a repo lives on disk and where it lives in Azure DevOps.</summary>
public sealed record RepoLocation(string Root, string Name, string? OriginUrl);

/// <summary>Whether one commit holds another; <see cref="Unknown"/> when git does not have the commits.</summary>
public enum Ancestry
{
    Yes,
    No,
    Unknown,
}

/// <summary>The git questions ExoRelease asks: where the repo is, which commit, and whether a later commit holds it.</summary>
public interface IRepoGit
{
    Task<RepoLocation> LocateAsync(string path, CancellationToken cancellationToken);

    /// <summary>The full id of <paramref name="revision"/>, such as <c>HEAD</c> or a short id; null when git does not know it.</summary>
    Task<string?> ResolveAsync(string root, string revision, CancellationToken cancellationToken);

    /// <summary>The first line of the commit's message, null when git does not have the commit.</summary>
    Task<string?> SubjectAsync(string root, string commit, CancellationToken cancellationToken);

    /// <summary>Whether <paramref name="later"/> contains <paramref name="commit"/>, fetching from origin once when a commit is missing.</summary>
    Task<Ancestry> IsAncestorAsync(string root, string commit, string later, CancellationToken cancellationToken);
}

public sealed class RepoGit(GitRunner git, TimeProvider time) : IRepoGit
{
    /// <summary>How often a missing commit may start a fetch, so a refresh loop never fetches on every tick.</summary>
    public static readonly TimeSpan FetchInterval = TimeSpan.FromMinutes(5);

    private readonly Dictionary<string, DateTimeOffset> lastFetch = [];
    private readonly Dictionary<(string, string, string), Ancestry> known = [];
    private readonly Lock gate = new();

    public async Task<RepoLocation> LocateAsync(string path, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(path))
        {
            throw new ExoException($"The folder {path} does not exist.");
        }

        var root = await git.TryRunAsync(path, ["rev-parse", "--show-toplevel"], cancellationToken);
        if (!root.Succeeded)
        {
            throw new ExoException($"{path} is not inside a git repo.");
        }

        var top = root.StandardOutput.Trim().Replace('\\', '/');
        var origin = await git.TryRunAsync(top, ["remote", "get-url", "origin"], cancellationToken);
        return new RepoLocation(top, Path.GetFileName(top.TrimEnd('/')), origin.Succeeded ? origin.StandardOutput.Trim() : null);
    }

    public async Task<string?> ResolveAsync(string root, string revision, CancellationToken cancellationToken)
    {
        var result = await git.TryRunAsync(root, ["rev-parse", "--verify", "--quiet", $"{revision}^{{commit}}"], cancellationToken);
        return result.Succeeded ? result.StandardOutput.Trim() : null;
    }

    public async Task<string?> SubjectAsync(string root, string commit, CancellationToken cancellationToken)
    {
        var result = await git.TryRunAsync(root, ["log", "-1", "--format=%s", commit], cancellationToken);
        return result.Succeeded ? result.StandardOutput.Trim() : null;
    }

    public async Task<Ancestry> IsAncestorAsync(string root, string commit, string later, CancellationToken cancellationToken)
    {
        if (string.Equals(commit, later, StringComparison.OrdinalIgnoreCase))
        {
            return Ancestry.Yes;
        }

        lock (gate)
        {
            if (known.TryGetValue((root, commit, later), out var answer))
            {
                return answer;
            }
        }

        var result = await AskAsync(root, commit, later, cancellationToken);
        if (result == Ancestry.Unknown && MayFetch(root))
        {
            await git.TryRunAsync(root, ["fetch", "--quiet", "--no-tags", "origin"], cancellationToken);
            result = await AskAsync(root, commit, later, cancellationToken);
        }

        if (result != Ancestry.Unknown)
        {
            lock (gate)
            {
                known[(root, commit, later)] = result;
            }
        }

        return result;
    }

    private async Task<Ancestry> AskAsync(string root, string commit, string later, CancellationToken cancellationToken)
    {
        var result = await git.TryRunAsync(root, ["merge-base", "--is-ancestor", commit, later], cancellationToken);
        return result.ExitCode switch
        {
            0 => Ancestry.Yes,
            1 => Ancestry.No,
            _ => Ancestry.Unknown,
        };
    }

    private bool MayFetch(string root)
    {
        lock (gate)
        {
            var now = time.GetUtcNow();
            if (lastFetch.TryGetValue(root, out var last) && now - last < FetchInterval)
            {
                return false;
            }

            lastFetch[root] = now;
            return true;
        }
    }
}
