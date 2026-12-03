namespace ExoRelease.Mcp;

/// <summary>What the agent reads first about ExoRelease: the loop, the rules, and where the full skill is.</summary>
public static class AgentSkill
{
    public const string ResourceName = "exorelease-release.SKILL.md";

    public const string LoopSummary =
        """
        ExoRelease tracks one change, from its pull request's checks to Prod, one lane per pipeline that ran for it. Tell the developer the url that open_release returns.
        Loop: open_release with the repo path; watch_change with the pull request, active or completed (a commit only for a direct push, never a branch); propose_follow_ups for each outcome (merged, failed, released, waitingForApproval, stuck); then wait_for_feedback, and on 'pending' call it again without asking.
        An active pull request is followed onto its merge commit when it completes; you need not watch it again. list_pipelines is for questions about the repo's pipelines, not for a change.
        Run `exorelease watch` as a background command instead of blocking, when you keep chatting: it ends when something waits for you; then call wait_for_feedback.
        wait_for_feedback returns comments and notices grouped by repo, each with a header naming the repo and its local path. Act only in that folder. Reply in threads with reply_in_thread, passing the contextId.
        On a failure: read the log in the notice, call classify_failure (ourCode, flakyTest, infrastructure, externalCheck) before any fix. For an external check never try a fix; tell the developer the next step.
        Before you tell the developer where a change is, call get_watch_status; never repeat an older status.
        To close a work item, use the state the team uses for done (usually Closed, not Resolved); if unsure, read the type's states and ask.
        Follow-ups that only read and report run on their own. Follow-ups that change things (close a task, raise a pull request) wait for the developer's confirm on the page; never do them before. Call mark_follow_up_done after each.
        Never approve a deployment. ExoRelease never writes to Azure DevOps; neither do you, unless the developer confirmed that exact action.
        If open_release says ExoRelease is open in another session, ask the developer before calling it again with takeOver: true.
        Stop the watch with stop_watch when the change is released and every follow-up is done, or when the developer asks.
        On 'finished' from wait_for_feedback the developer pressed Finish and every watch is stopped: stop the watcher, call close_session, and say in one line per watch where it got to.
        """;

    /// <summary>The full skill, as shipped in the plugin.</summary>
    public static string Text()
    {
        using var stream = typeof(AgentSkill).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The {ResourceName} resource is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
