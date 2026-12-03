namespace ExoCode.Cli;

/// <summary>The Claude Code skill shipped in the exo plugin and embedded in the tool.</summary>
public static class AgentSkill
{
    public const string ResourceName = "exocode-review.SKILL.md";

    /// <summary>The short form of the skill's two loops and how to show and explain code, for the MCP server instructions.</summary>
    public const string LoopSummary =
        """
        ExoCode has two review loops. In both, tell the developer the url that open_review returns.
        Live companion loop (the developer keeps the page open while you work and chat): call open_review with the repo path (mode defaults to workingTree; the page follows every save).
        Run its watchCommand (it ends when feedback is waiting) as a background command and keep chatting.
        When the watcher ends, call wait_for_feedback (it returns at once). On 'feedback': make the changes, call reply_to_comment once per comment (resolved: true only when fixed and the reply asks nothing), then start the watcher again.
        In the live loop commit only when the developer asks. On 'finished', or after the replies to feedback with finished: true, stop the watcher loop, call close_review and summarise the changes.
        Pre-merge loop (review of finished work): call open_review with the repo path, then wait_for_feedback; on 'pending' call it again without asking the developer.
        In both loops leave mode out (the page shows the working tree when the branch is checked out) and leave base out unless the developer named one; origin/main and main both mean the main branch.
        On 'feedback': fix, commit (never push), call reply_to_comment once per comment (resolved: true only when fixed and the reply asks nothing; give the commit sha in backticks), then refresh_review and wait again.
        On 'finished', or after the replies to feedback with finished: true, stop, call close_review and summarise the changes.
        In both loops, when that result has requestHumanReview: true, after close_review request a human review of the branch's pull request the way the developer's team does (a skill that tracks pull request reviews when one is installed, otherwise the developer's instructions or another skill, otherwise ask) and tell the developer; if it fails, say so and give the next step, and ask before trying another way.
        When it has createPullRequest: true, after close_review open a pull request for the branch the way the developer's team does (a skill that creates pull requests when one is installed, otherwise the developer's instructions or another skill, otherwise ask), do not request a human review, and tell the developer in one line with its link; if it fails, say so and give the next step, and ask before trying another way.
        When it has reviewOutcome (someone else's pull request), after close_review: post only the comments the developer agreed, vote (approve: Approved; approveWithComments: Approved with suggestions; commentsForAuthor: no vote), then complete the review the way the developer's team does (a skill that tracks pull request reviews when one is installed, otherwise the developer's instructions or another skill, otherwise skip it).
        Each of these finishes comes with nextSteps: follow them, report one line per step (done, skipped or failed), and on a failure or refusal give its message, stop and ask before trying another way.
        After the replies to a batch, tell the developer in the chat one short line per comment: what it asked, what you did, and whether it is resolved; put comments that need their decision last.
        Call close_review only when the developer finished the review or asks you to. Never push.
        If open_review says the branch is open in another ExoCode session, ask the developer before calling it again with takeOver: true.
        If a tool says the review was taken over by another session, stop the loop, tell the developer and do not reopen it unless asked.
        Replies to Azure DevOps threads stay in ExoCode: never post to the pull request or write to Azure DevOps.
        Someone else's pull request: the repo is read only. When a skill that tracks pull request reviews is installed, first ask the developer whether to mark the pull request as theirs to review, and do it only on yes. Fetch the branch, pass it to open_review, then call explain with a summary of what the pull request changes and why, and steps through its main changes in reading order, before you wait. Never change code, answer comments as discussion and leave them open.
        There, post to the pull request only the comments the developer asks you to post, in the words they agreed; vote only for the outcome they chose when finishing.
        Showing code: ExoCode is the default way to show code. Whenever you show, explain or discuss specific lines of code in a git repo, show them in ExoCode, even when the developer did not mention ExoCode.
        If no review of the repo is open in this conversation, call open_review with only the repo path, say in one line that ExoCode opened to show code, and run the live companion loop.
        open_review, explain and point_at return pageOpen. When it is true, name lines as plain path:start-end text with no link; when false, write [path:start-end](link) so the text still says where the code is after the session ends.
        Paste code only when asked or for a line or two. Use plain path and line names when the repo is not git, the file is not in the branch or open_review fails. Never take over another session's branch just to show code.
        Explaining code: whenever you describe or walk through code, call explain with a title, a Markdown summary and steps (file, startLine, endLine, note) instead of explaining at length in the chat, as often as it helps. Then mention it in one chat line and do not repeat its text.
        Pointing at one place: call point_at with the file and lines, or fill in open_review's pointerLinkPattern for a link.
        """;

    /// <summary>The skill file exactly as shipped.</summary>
    public static byte[] ReadBytes()
    {
        using var stream = typeof(AgentSkill).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The embedded resource {ResourceName} is missing.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    /// <summary>The folder Claude Code loads the skill from for every project.</summary>
    public static string DefaultInstallFolder() =>
        Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "skills", "exocode-review");

    /// <summary>Writes the skill as <c>SKILL.md</c> into <paramref name="folder"/>, creating it, and returns the file path.</summary>
    public static string Install(string folder)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Join(folder, "SKILL.md");
        File.WriteAllBytes(path, ReadBytes());
        return path;
    }
}
