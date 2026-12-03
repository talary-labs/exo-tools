using System.Text;

namespace ExoRelease.Release;

/// <summary>What the agent is told when a watched change reaches an outcome: what happened, the follow-ups, and the rules.</summary>
public static class NoticeText
{
    public static (string Title, string Body) Of(
        RepoRecord repo, WatchRecord watch, WatchView view, string outcome, MapRow? row, StageView? stage, StageLog? log)
    {
        var title = outcome switch
        {
            Outcomes.Failed => $"{row!.PipelineName} failed at {stage!.Name}",
            Outcomes.WaitingForApproval => $"{row!.PipelineName} waits for approval at {stage!.Name}",
            Outcomes.Stuck => $"{row!.PipelineName} is stuck at {stage!.Name}",
            Outcomes.Merged => $"Merged: {watch.Title}",
            _ => $"Released to Prod: {watch.Title}",
        };

        var text = new StringBuilder();
        text.AppendLine($"**{title}**");
        text.AppendLine();
        text.AppendLine($"- Change: {(watch.AwaitingMerge ? "not merged yet" : WatchAnalysis.Short(watch.Commit))} {watch.Title}{(watch.PullRequestId is { } pr ? $" (PR {pr})" : "")}");
        text.AppendLine($"- Watch: {watch.Id}");
        if (row is not null)
        {
            text.AppendLine($"- Run: {row.BuildNumber} of {row.PipelineName}{(row.Later ? ", a later run that contains the change" : "")}: {row.Url}");
        }

        if (stage is not null)
        {
            text.AppendLine($"- Stage: {stage.Name} (stage key {stage.Key})");
        }

        text.AppendLine($"- Now: {view.Banner.Text}");

        var followUps = watch.FollowUps.Where(f => f.Outcome == outcome && !f.Done).ToList();
        text.AppendLine();
        if (followUps.Count == 0)
        {
            text.AppendLine(outcome switch
            {
                Outcomes.Failed => "No follow-up is set. Read the log below, find the cause and tell the developer.",
                Outcomes.WaitingForApproval => "No follow-up is set. Tell the developer which environment waits and who can approve.",
                Outcomes.Stuck => "No follow-up is set. Tell the developer which stage is stuck and how long it has waited.",
                Outcomes.Merged => "No follow-up is set. Tell the developer the pull request merged.",
                _ => "No follow-up is set. Tell the developer the change is live.",
            });
        }
        else
        {
            text.AppendLine("Follow-ups:");
            foreach (var followUp in followUps)
            {
                var permission = followUp.MayRun
                    ? followUp.ChangesThings ? "confirmed by the developer, do it" : "runs on its own"
                    : "NOT confirmed: ask the developer before doing it";
                text.AppendLine($"- [{followUp.Id}] {followUp.Text} ({permission})");
            }

            text.AppendLine("Call mark_follow_up_done for each one you finish.");
        }

        if (outcome == Outcomes.Failed)
        {
            text.AppendLine();
            text.AppendLine("Before any fix, classify the failure with classify_failure: our code, a flaky test, infrastructure or an external check. For an external check never try a fix: tell the developer the next step.");
            if (log is { Lines.Count: > 0 })
            {
                text.AppendLine();
                text.AppendLine($"End of the log of the failed step \"{log.StepName}\":");
                text.AppendLine("```text");
                foreach (var line in log.Lines)
                {
                    text.AppendLine(line);
                }

                text.AppendLine("```");
            }
        }

        if (outcome == Outcomes.Merged)
        {
            text.AppendLine();
            text.AppendLine("The watch now follows the merge commit through the pipelines. If no pipeline deploys this repo, the change is done at merge: do the follow-ups for when it is released, then stop the watch.");
        }

        if (outcome == Outcomes.WaitingForApproval)
        {
            text.AppendLine();
            if (stage is { Approvers.Count: > 0 })
            {
                text.AppendLine($"Who can approve: {string.Join(", ", stage.Approvers)}.");
            }

            text.AppendLine("Never approve a deployment yourself. Approval stays with a person, in Azure DevOps.");
        }

        text.AppendLine();
        text.AppendLine($"Act in {repo.Root}. ExoRelease only reads Azure DevOps; anything that changes things needs the developer's confirm.");
        return (title, text.ToString().TrimEnd());
    }
}
