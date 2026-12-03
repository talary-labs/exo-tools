using Microsoft.Extensions.Logging;

namespace ExoCode.Reviews;

/// <summary>Which ExoCode process holds each branch, through the session files in the git folder.</summary>
public sealed class BranchSessions(
    IReviewServer server, ReviewRegistryOptions options, TimeProvider time, ILogger<BranchSessions> logger)
{
    /// <summary>The session of another running process that has the branch open, or null when this process may open it.</summary>
    public SessionInfo? OtherHolder(string gitDir, string branch) =>
        SessionFile.Read(SessionFile.PathFor(gitDir, branch)) is { } session
        && session.Pid != Environment.ProcessId
        && options.Running(session)
            ? session
            : null;

    /// <summary>Records this process as the holder of the branch; does nothing until the server listens.</summary>
    public void Claim(ReviewTarget target, string reviewId)
    {
        if (server.Port == 0)
        {
            return;
        }

        try
        {
            SessionFile.Write(
                SessionFile.PathFor(target.Location.GitDir, target.Branch),
                new SessionInfo(SessionInfo.CurrentVersion, Environment.ProcessId, server.Port, server.Token, reviewId, time.GetUtcNow().UtcDateTime));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "Could not write the session file of review {ReviewId}; exocode watch will not find it", reviewId);
        }
    }

    /// <summary>Gives up the branch of <paramref name="review"/> when this process still holds it for that review.</summary>
    public void Release(OpenReview review) => Release(review.Target, review.Id);

    /// <summary>Gives up <paramref name="target"/>'s branch when this process still holds it for that review.</summary>
    public void Release(ReviewTarget target, string reviewId) =>
        SessionFile.Delete(SessionFile.PathFor(target.Location.GitDir, target.Branch), reviewId);
}
