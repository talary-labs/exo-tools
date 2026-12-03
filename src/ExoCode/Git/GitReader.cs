using System.Globalization;

namespace ExoCode.Git;

/// <summary>Reads repos through git without changing anything but remote-tracking refs.</summary>
public sealed class GitReader(GitRunner git)
{
    public const string Remote = "origin";

    /// <summary>Files over this many bytes count as large.</summary>
    public const long LargeFileBytes = 1024 * 1024;

    /// <summary>Files over this many lines count as large.</summary>
    public const int LargeFileLines = 5000;

    public static readonly TimeSpan NetworkTimeout = TimeSpan.FromSeconds(20);

    private const string MissingBlob = "0000000000000000000000000000000000000000";

    /// <summary>The id git gives the tree with no files, which a root commit is compared with.</summary>
    private const string EmptyTree = "4b825dc642cb6eb9a060e54bf8d69288fbee4904";

    private const char FieldSeparator = '\u001f';

    /// <summary>Finds the repo that holds <paramref name="path"/>.</summary>
    public async Task<RepoLocation> LocateAsync(string path, CancellationToken cancellationToken)
    {
        var fullPath = Path.GetFullPath(path);
        if (!Directory.Exists(fullPath))
        {
            throw new ExoCodeException($"'{fullPath}' does not exist.");
        }

        var result = await git.TryRunAsync(fullPath, ["rev-parse", "--show-toplevel", "--absolute-git-dir"], cancellationToken);
        var lines = result.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (!result.Succeeded || lines is not [var root, var gitDir])
        {
            throw new ExoCodeException($"'{fullPath}' is not a git repo.");
        }

        return new RepoLocation(ToForwardSlashes(root), ToForwardSlashes(gitDir));
    }

    /// <summary>The commit <paramref name="branch"/> points at, or null when there is no such branch.</summary>
    public async Task<string?> BranchTipAsync(string root, string branch, CancellationToken cancellationToken)
    {
        var result = await git.TryRunAsync(
            root, ["rev-parse", "--verify", "--quiet", $"refs/heads/{branch}^{{commit}}"], cancellationToken);
        return result.Succeeded ? result.StandardOutput.Trim() : null;
    }

    /// <summary>The object each of <paramref name="references"/> points at, for the full ref names that exist.</summary>
    public async Task<IReadOnlyDictionary<string, string>> ReadRefsAsync(
        string root, IReadOnlyCollection<string> references, CancellationToken cancellationToken)
    {
        var output = await git.RunAsync(
            root, ["for-each-ref", "--format=%(objectname) %(refname)", .. references], cancellationToken);

        // A pattern also matches refs below it, so keep exact names only.
        var found = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var space = line.IndexOf(' ');
            var name = line[(space + 1)..];
            if (references.Contains(name))
            {
                found[name] = line[..space];
            }
        }

        return found;
    }

    /// <summary>The checked-out branch, or null when HEAD is detached.</summary>
    public async Task<string?> CurrentBranchAsync(string root, CancellationToken cancellationToken)
    {
        var result = await git.TryRunAsync(root, ["symbolic-ref", "--quiet", "--short", "HEAD"], cancellationToken);
        return result.Succeeded ? result.StandardOutput.Trim() : null;
    }

    public Task<bool> BranchExistsAsync(string root, string branch, CancellationToken cancellationToken) =>
        RefExistsAsync(root, $"refs/heads/{branch}", cancellationToken);

    public async Task<bool> RefExistsAsync(string root, string reference, CancellationToken cancellationToken)
    {
        var result = await git.TryRunAsync(
            root, ["rev-parse", "--verify", "--quiet", $"{reference}^{{commit}}"], cancellationToken);
        return result.Succeeded;
    }

    public async Task<bool> HasRemoteAsync(string root, CancellationToken cancellationToken)
    {
        var remotes = await git.RunAsync(root, ["remote"], cancellationToken);
        return remotes.Split('\n', StringSplitOptions.TrimEntries).Contains(Remote);
    }

    /// <summary>The address of the remote, or null when the repo has none.</summary>
    public async Task<string?> RemoteUrlAsync(string root, CancellationToken cancellationToken)
    {
        var result = await git.TryRunAsync(root, ["remote", "get-url", Remote], cancellationToken);
        return result.Succeeded ? result.StandardOutput.Trim() : null;
    }

    /// <summary>
    /// The branch the remote reports as its default, else <c>main</c>, else <c>master</c>.
    /// </summary>
    public async Task<string> FindDefaultBranchAsync(string root, CancellationToken cancellationToken)
    {
        if (await HasRemoteAsync(root, cancellationToken))
        {
            var remoteDefault = await RemoteDefaultBranchAsync(root, cancellationToken);
            if (remoteDefault is null)
            {
                await RunWithTimeoutAsync(root, ["remote", "set-head", Remote, "--auto"], cancellationToken);
                remoteDefault = await RemoteDefaultBranchAsync(root, cancellationToken);
            }

            if (remoteDefault is not null)
            {
                return remoteDefault;
            }
        }

        foreach (var candidate in (string[])["main", "master"])
        {
            if (await BranchExistsAsync(root, candidate, cancellationToken)
                || await RefExistsAsync(root, $"refs/remotes/{Remote}/{candidate}", cancellationToken))
            {
                return candidate;
            }
        }

        throw new ExoCodeException(
            "Could not find the default branch: the remote reports none and there is no main or master branch. Name a base branch.");
    }

    /// <summary>Brings the remote copy of <paramref name="branch"/> up to date; false when that failed.</summary>
    public async Task<bool> FetchAsync(string root, string branch, CancellationToken cancellationToken)
    {
        if (!await HasRemoteAsync(root, cancellationToken))
        {
            return true;
        }

        var result = await RunWithTimeoutAsync(root, ["fetch", "--no-tags", "--", Remote, branch], cancellationToken);
        return result?.Succeeded == true;
    }

    /// <summary>Downloads commits from the remote by id without moving any ref; false when that failed.</summary>
    public async Task<bool> FetchCommitsAsync(string root, IReadOnlyCollection<string> commits, CancellationToken cancellationToken)
    {
        string[] ids = [.. commits.Where(IsCommitId)];
        if (ids.Length == 0 || !await HasRemoteAsync(root, cancellationToken))
        {
            return false;
        }

        var result = await RunWithTimeoutAsync(root, ["fetch", "--no-tags", "--no-write-fetch-head", "--", Remote, .. ids], cancellationToken);
        return result?.Succeeded == true;
    }

    private static bool IsCommitId(string commit) => commit.Length is >= 4 and <= 64 && commit.All(char.IsAsciiHexDigit);

    public async Task<bool> CommitExistsAsync(string root, string commit, CancellationToken cancellationToken)
    {
        var result = await git.TryRunAsync(root, ["cat-file", "-e", $"{commit}^{{commit}}"], cancellationToken);
        return result.Succeeded;
    }

    /// <summary>The blob of <paramref name="path"/> in <paramref name="commit"/>, or null when there is no such file.</summary>
    public async Task<string?> BlobAtAsync(string root, string commit, string path, CancellationToken cancellationToken)
    {
        var result = await git.TryRunAsync(root, ["rev-parse", "--verify", "--quiet", $"{commit}:{path}"], cancellationToken);
        return result.Succeeded ? result.StandardOutput.Trim() : null;
    }

    public async Task<string> MergeBaseAsync(string root, string baseRef, string branch, CancellationToken cancellationToken)
    {
        var result = await git.TryRunAsync(root, ["merge-base", baseRef, $"refs/heads/{branch}"], cancellationToken);
        return result.Succeeded
            ? result.StandardOutput.Trim()
            : throw new ExoCodeException($"Branch '{branch}' has no common history with '{baseRef}'.");
    }

    /// <summary>The files that differ between two commits, sorted by path ignoring case.</summary>
    public async Task<IReadOnlyList<ChangedFile>> ChangesAsync(
        string root, string fromCommit, string toCommit, CancellationToken cancellationToken)
    {
        var output = await git.RunAsync(
            root,
            ["diff", "--raw", "--numstat", "-z", "-M", "--no-abbrev", "--no-ext-diff", "--no-textconv", fromCommit, toCommit],
            cancellationToken);

        var (entries, binaryPaths) = ParseDiff(output);
        var sizes = await BlobSizesAsync(
            root,
            [.. entries.SelectMany(entry => (string?[])[entry.BaseBlob, entry.HeadBlob]).OfType<string>()],
            cancellationToken);

        return
        [
            .. entries
                .Select(entry => entry with
                {
                    Binary = binaryPaths.Contains(entry.Path),
                    Large = IsOverSize(entry.BaseBlob) || IsOverSize(entry.HeadBlob),
                })
                .OrderBy(entry => entry.Path, StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.Path, StringComparer.Ordinal),
        ];

        bool IsOverSize(string? blob) => blob is not null && sizes.GetValueOrDefault(blob) > LargeFileBytes;
    }

    /// <summary>The commits in <paramref name="fromCommit"/>..<paramref name="toCommit"/>, newest first, at most <paramref name="limit"/>.</summary>
    public async Task<IReadOnlyList<CommitSummary>> CommitsAsync(
        string root, string fromCommit, string toCommit, int limit, CancellationToken cancellationToken)
    {
        var output = await git.RunAsync(
            root,
            ["log", $"--max-count={limit}", "--diff-merges=first-parent", "--shortstat", "--format=%x1f%H%x1f%an%x1f%aI%x1f%s", $"{fromCommit}..{toCommit}"],
            cancellationToken);

        List<CommitSummary> commits = [];
        foreach (var line in output.Split('\n'))
        {
            if (line.StartsWith(FieldSeparator))
            {
                var fields = line[1..].Split(FieldSeparator);
                commits.Add(new CommitSummary(fields[0], fields[3], fields[1], DateTimeOffset.Parse(fields[2], CultureInfo.InvariantCulture), 0));
            }
            else if (commits.Count > 0 && line.Trim() is { Length: > 0 } stat && int.TryParse(stat.Split(' ')[0], CultureInfo.InvariantCulture, out var files))
            {
                commits[^1] = commits[^1] with { FileCount = files };
            }
        }

        return commits;
    }

    /// <summary>The files <paramref name="commit"/> changed against its first parent, or against nothing for a root commit.</summary>
    public async Task<IReadOnlyList<ChangedFile>> CommitChangesAsync(string root, string commit, CancellationToken cancellationToken)
    {
        var parent = await git.TryRunAsync(root, ["rev-parse", "--verify", "--quiet", $"{commit}^1"], cancellationToken);
        return await ChangesAsync(root, parent.Succeeded ? parent.StandardOutput.Trim() : EmptyTree, commit, cancellationToken);
    }

    /// <summary>The files that differ between two commits, following renames, without binary or size checks.</summary>
    public async Task<IReadOnlyList<ChangedFile>> RawChangesAsync(
        string root, string fromCommit, string toCommit, CancellationToken cancellationToken) =>
        ParseDiff(await git.RunAsync(
            root, ["diff", "--raw", "-z", "-M", "--no-abbrev", "--no-ext-diff", fromCommit, toCommit], cancellationToken)).Entries;

    /// <summary>The zero-context diff between two blobs.</summary>
    public Task<string> DiffBlobsAsync(string root, string oldBlob, string newBlob, CancellationToken cancellationToken) =>
        git.RunAsync(
            root, ["diff", "--no-color", "--no-ext-diff", "--no-textconv", "--unified=0", oldBlob, newBlob], cancellationToken);

    /// <summary>The size in bytes of each blob that exists.</summary>
    public async Task<IReadOnlyDictionary<string, long>> BlobSizesAsync(
        string root, IReadOnlyCollection<string> blobs, CancellationToken cancellationToken)
    {
        if (blobs.Count == 0)
        {
            return new Dictionary<string, long>();
        }

        var output = await git.RunAsync(
            root, ["cat-file", "--batch-check"], cancellationToken, string.Join('\n', blobs.Distinct()) + "\n");

        var sizes = new Dictionary<string, long>();
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = line.Split(' ');
            if (parts is [var blob, "blob", var size])
            {
                sizes[blob] = long.Parse(size, CultureInfo.InvariantCulture);
            }
        }

        return sizes;
    }

    public Task<byte[]> ReadBlobAsync(string root, string blob, CancellationToken cancellationToken) =>
        git.RunForBytesAsync(root, ["cat-file", "blob", blob], cancellationToken);

    /// <summary>
    /// How many lines of each text file hold <paramref name="text"/>, in any case: in <paramref name="commit"/>, or with
    /// it null in the working tree, untracked files included and ignored ones left out.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, int>> GrepAsync(string root, string text, string? commit, CancellationToken cancellationToken)
    {
        List<string> arguments = ["grep", "--no-color", "-I", "-i", "-F", "-c", "-z", "--full-name"];
        if (commit is null)
        {
            arguments.AddRange(["--untracked", "--exclude-standard"]);
        }

        arguments.AddRange(["-e", text]);
        if (commit is not null)
        {
            arguments.Add(commit);
        }

        var result = await git.TryRunAsync(root, [.. arguments, "--"], cancellationToken);

        // Exit code 1 means no line matched.
        if (result.ExitCode == 1)
        {
            return new Dictionary<string, int>();
        }

        if (!result.Succeeded)
        {
            throw new GitCommandException($"git grep failed: {result.StandardError}");
        }

        var prefix = commit is null ? "" : commit + ":";
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var line in result.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var nul = line.IndexOf('\0');
            if (nul > prefix.Length && int.TryParse(line.AsSpan(nul + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var count))
            {
                counts[line[prefix.Length..nul]] = count;
            }
        }

        return counts;
    }

    /// <summary>Every file in a commit's tree, in git's order.</summary>
    public async Task<IReadOnlyList<TreeFile>> ListTreeAsync(string root, string commit, CancellationToken cancellationToken)
    {
        var output = await git.RunAsync(root, ["ls-tree", "-r", "-z", "--full-tree", commit], cancellationToken);

        List<TreeFile> files = [];
        foreach (var entry in output.Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            var tab = entry.IndexOf('\t');
            var meta = entry[..tab].Split(' ');
            if (meta is [_, "blob", var blob])
            {
                files.Add(new TreeFile(entry[(tab + 1)..], blob));
            }
        }

        return files;
    }

    /// <summary>The checked-out branch and how many files have uncommitted changes, untracked files included.</summary>
    public async Task<WorkingTreeStatus> StatusAsync(string root, CancellationToken cancellationToken)
    {
        var output = await git.RunAsync(root, ["status", "--porcelain=v2", "--branch", "-z"], cancellationToken);
        var tokens = output.Split('\0', StringSplitOptions.RemoveEmptyEntries);

        string? branch = null;
        var count = 0;
        HashSet<string> paths = new(StringComparer.Ordinal);
        for (var index = 0; index < tokens.Length; index++)
        {
            var token = tokens[index];
            if (token.StartsWith("# branch.head ", StringComparison.Ordinal))
            {
                var name = token["# branch.head ".Length..];
                branch = name == "(detached)" ? null : name;
                continue;
            }

            if (token.StartsWith('#'))
            {
                continue;
            }

            count++;

            // The path follows a fixed number of space-separated fields, which depends on the entry type.
            var fields = token[0] switch
            {
                '1' => 8,
                '2' => 9,
                'u' => 10,
                _ => 1,
            };
            var parts = token.Split(' ', fields + 1);
            if (parts.Length == fields + 1)
            {
                paths.Add(parts[fields]);
            }

            // A rename or copy entry is followed by a token holding its original path.
            if (token.StartsWith('2') && index + 1 < tokens.Length)
            {
                paths.Add(tokens[++index]);
            }
        }

        return new WorkingTreeStatus(branch, count, paths);
    }

    /// <summary>
    /// The files that differ between <paramref name="fromCommit"/> and the working tree, untracked files included and
    /// ignored files left out, sorted like <see cref="ChangesAsync"/>. Working tree content is written to the object store.
    /// </summary>
    /// <param name="uncommittedPaths">The paths that differ from the branch tip, which marks files as uncommitted.</param>
    public async Task<IReadOnlyList<ChangedFile>> WorkingTreeChangesAsync(
        string root, string fromCommit, IReadOnlySet<string> uncommittedPaths, CancellationToken cancellationToken)
    {
        var diff = await git.RunAsync(
            root,
            ["diff", "--raw", "--numstat", "-z", "-M", "--no-abbrev", "--no-ext-diff", "--no-textconv", fromCommit],
            cancellationToken);
        var untracked = await git.RunAsync(root, ["ls-files", "--others", "--exclude-standard", "-z"], cancellationToken);

        var (entries, binaryPaths) = ParseDiff(diff);

        // A nested repo is listed as a folder ending in a slash; it has no blob of its own.
        entries.AddRange(untracked
            .Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Where(path => !path.EndsWith('/'))
            .Select(path => new ChangedFile(path, null, ChangeStatus.Added, false, false, null, null)));

        // git reports a zero blob for working tree content it has not hashed, and an unsaved one for a renamed file.
        var reported = await BlobSizesAsync(
            root, [.. entries.Select(entry => entry.HeadBlob).OfType<string>()], cancellationToken);
        var unhashed = entries
            .Where(entry => entry.Status != ChangeStatus.Deleted && (entry.HeadBlob is null || !reported.ContainsKey(entry.HeadBlob)))
            .Select(entry => entry.Path)
            .ToList();
        var hashed = await HashFilesAsync(root, unhashed, cancellationToken);

        List<ChangedFile> files = [];
        foreach (var entry in entries)
        {
            var headBlob = entry.Status == ChangeStatus.Deleted ? null : hashed.GetValueOrDefault(entry.Path) ?? entry.HeadBlob;

            // No blob means the file vanished or is a submodule; a matching blob means only its stat was stale.
            if ((entry.Status != ChangeStatus.Deleted && headBlob is null)
                || (entry.Status == ChangeStatus.Modified && headBlob == entry.BaseBlob))
            {
                continue;
            }

            var binary = binaryPaths.Contains(entry.Path) || (entry.BaseBlob is null && LooksBinaryOnDisk(root, entry.Path));
            files.Add(entry with
            {
                HeadBlob = headBlob,
                Binary = binary,
                Uncommitted = uncommittedPaths.Contains(entry.Path)
                    || (entry.OldPath is { } oldPath && uncommittedPaths.Contains(oldPath)),
            });
        }

        var sizes = await BlobSizesAsync(
            root, [.. files.SelectMany(file => (string?[])[file.BaseBlob, file.HeadBlob]).OfType<string>()], cancellationToken);

        return
        [
            .. files
                .Select(file => file with { Large = IsOverSize(file.BaseBlob) || IsOverSize(file.HeadBlob) })
                .OrderBy(file => file.Path, StringComparer.OrdinalIgnoreCase)
                .ThenBy(file => file.Path, StringComparer.Ordinal),
        ];

        bool IsOverSize(string? blob) => blob is not null && sizes.GetValueOrDefault(blob) > LargeFileBytes;
    }

    /// <summary>Writes the working tree files at <paramref name="paths"/> into the object store and returns their blobs.</summary>
    /// <remarks>Paths that are not files when the call starts are left out.</remarks>
    public async Task<IReadOnlyDictionary<string, string>> HashFilesAsync(
        string root, IReadOnlyCollection<string> paths, CancellationToken cancellationToken)
    {
        var files = paths.Where(path => !path.Contains('\n') && File.Exists(Path.Join(root, path))).ToList();
        if (files.Count == 0)
        {
            return new Dictionary<string, string>();
        }

        var output = await git.RunAsync(
            root, ["hash-object", "-w", "--stdin-paths"], cancellationToken, string.Join('\n', files) + "\n");
        var blobs = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return blobs.Length == files.Count
            ? files.Zip(blobs).ToDictionary(pair => pair.First, pair => pair.Second, StringComparer.Ordinal)
            : throw new GitCommandException($"git hash-object returned {blobs.Length} blobs for {files.Count} files.");
    }

    // The test git itself uses: a zero byte within the first 8000 bytes.
    private static bool LooksBinaryOnDisk(string root, string path)
    {
        try
        {
            using var stream = File.OpenRead(Path.Join(root, path));
            var buffer = new byte[8000];
            var read = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
            return buffer.AsSpan(0, read).Contains((byte)0);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private async Task<GitResult?> RunWithTimeoutAsync(
        string root, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(NetworkTimeout);
        try
        {
            return await git.TryRunAsync(root, arguments, timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }

    private async Task<string?> RemoteDefaultBranchAsync(string root, CancellationToken cancellationToken)
    {
        var result = await git.TryRunAsync(
            root, ["symbolic-ref", "--quiet", "--short", $"refs/remotes/{Remote}/HEAD"], cancellationToken);
        var prefix = $"{Remote}/";
        var reference = result.StandardOutput.Trim();
        return result.Succeeded && reference.StartsWith(prefix, StringComparison.Ordinal) ? reference[prefix.Length..] : null;
    }

    /// <summary>Reads the <c>--raw</c> records, and the <c>--numstat</c> records when present, of one <c>-z</c> diff.</summary>
    private static (List<ChangedFile> Entries, HashSet<string> BinaryPaths) ParseDiff(string output)
    {
        var tokens = output.Split('\0');
        List<ChangedFile> entries = [];
        HashSet<string> binary = [];

        for (var index = 0; index < tokens.Length; index++)
        {
            if (tokens[index].StartsWith(':'))
            {
                index = ReadRawRecord(tokens, index, entries);
                continue;
            }

            var parts = tokens[index].Split('\t');
            if (parts.Length != 3)
            {
                continue;
            }

            // A rename has an empty path field, followed by tokens for the old and the new path.
            var path = parts[2].Length == 0 ? tokens[index += 2] : parts[2];
            if (parts[0] == "-" && parts[1] == "-")
            {
                binary.Add(path);
            }
        }

        return (entries, binary);
    }

    /// <summary>Adds the raw record at <paramref name="index"/> and returns the index of its last path token.</summary>
    private static int ReadRawRecord(string[] tokens, int index, List<ChangedFile> entries)
    {
        // Format: ":<old mode> <new mode> <old blob> <new blob> <status letter><score>"
        var meta = tokens[index][1..].Split(' ');
        var baseBlob = meta[2] == MissingBlob ? null : meta[2];
        var headBlob = meta[3] == MissingBlob ? null : meta[3];
        var letter = meta[4][0];

        if (letter is 'R' or 'C')
        {
            var oldPath = tokens[++index];
            var newPath = tokens[++index];
            entries.Add(letter == 'R'
                ? new ChangedFile(newPath, oldPath, ChangeStatus.Renamed, false, false, baseBlob, headBlob)
                : new ChangedFile(newPath, null, ChangeStatus.Added, false, false, null, headBlob));
            return index;
        }

        var status = letter switch
        {
            'A' => ChangeStatus.Added,
            'D' => ChangeStatus.Deleted,
            _ => ChangeStatus.Modified,
        };
        entries.Add(new ChangedFile(tokens[++index], null, status, false, false, baseBlob, headBlob));
        return index;
    }

    private static string ToForwardSlashes(string path) => path.Replace('\\', '/');
}
