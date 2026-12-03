namespace ExoCode.Reviews;

/// <summary>What changed in a review since the agent last saw it through open_review or refresh_review.</summary>
/// <param name="PreviousHead">The branch tip the agent last saw; the current tip when it has seen nothing yet.</param>
/// <param name="ChangedFiles">Files whose branch blob changed or that left the review, ordered by path.</param>
/// <param name="OutdatedThreads">Threads that became outdated.</param>
public sealed record AgentViewChanges(
    string PreviousHead, IReadOnlyList<ChangedFileResult> ChangedFiles, IReadOnlyList<string> OutdatedThreads)
{
    public static AgentViewChanges Since(AgentView? seen, ReviewSnapshot snapshot, IReadOnlyList<ThreadView> threads)
    {
        var seenFiles = seen?.Files ?? [];
        var seenOutdated = (seen?.OutdatedThreads ?? []).ToHashSet();

        List<ChangedFileResult> changed = [];
        foreach (var file in snapshot.Files)
        {
            if (!seenFiles.TryGetValue(file.Path, out var blob) || blob != file.HeadBlob)
            {
                changed.Add(new ChangedFileResult(file.Path, file.Status.ToString().ToLowerInvariant()));
            }
        }

        changed.AddRange(seenFiles.Keys
            .Where(path => snapshot.FindFile(path) is null)
            .Select(path => new ChangedFileResult(path, "removed-from-review")));

        var outdated = threads
            .Where(thread => thread.Outdated && !seenOutdated.Contains(thread.Id))
            .Select(thread => thread.Id)
            .ToList();

        return new AgentViewChanges(
            seen?.Head ?? snapshot.Head,
            [.. changed.OrderBy(file => file.Path, StringComparer.OrdinalIgnoreCase)],
            outdated);
    }
}
