using System.ComponentModel;
using ExoRelease.Release;
using ExoRelease.Web;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace ExoRelease.Mcp;

public sealed record PipelineSummary(int DefinitionId, string Name, string Kind, string Level, string StatusLine, string? LatestRun, bool Watched);

public sealed record OpenReleaseResult(
    string Url,
    string SessionId,
    string RepoId,
    string Header,
    string AzureDevOps,
    string? Message,
    int PipelineCount,
    IReadOnlyList<WatchSummary> Watches,
    bool PageOpen,
    [property: Description("Watches of this repo that earlier Claude sessions left open. Watching the same change brings one here; the developer can also bring them in on the page.")]
    int EarlierWatches);

public sealed record StageSummary(string Key, string Name, string? Environment, string State, string? Note);

/// <param name="AlsoIn">Later runs of the pipeline that also carry the change, such as "1.0.127: Passed".</param>
public sealed record RowSummary(string Pipeline, string Run, string Url, IReadOnlyList<StageSummary> Stages, IReadOnlyList<string> AlsoIn);

public sealed record WatchStatus(
    string WatchId,
    string Url,
    string Header,
    string Commit,
    string Title,
    int? PullRequestId,
    string? PullRequestStatus,
    string Level,
    string Banner,
    string? Detail,
    bool Released,
    IReadOnlyList<string> AlsoNeedsYou,
    IReadOnlyList<RowSummary> Rows,
    IReadOnlyList<FollowUpView> FollowUps);

public sealed record FollowUpProposal(
    [property: Description("One of merged, failed, released, waitingForApproval, stuck.")] string Outcome,
    [property: Description("What you will do, in plain words, such as 'Close task 1234 and raise the next pull request'.")] string Text,
    [property: Description("True when doing it changes something, such as closing a task or raising a pull request; it then waits for the developer's confirm. False for reading and reporting.")] bool ChangesThings);

/// <summary>The ExoRelease tools: open a repo's pipelines, watch a change until it is released, and handle what happens.</summary>
[McpServerToolType]
public sealed class ReleaseTools(ReleaseSession session, ReleaseServer server, IBrowserLauncher browser, ILogger<ReleaseTools> logger)
{
    [McpServerTool(Name = "open_release")]
    [Description("Opens ExoRelease for a repo on its watch page: the changes watched in it, and how many pipelines it has (list_pipelines lists them). Tell the developer the url.")]
    public async Task<OpenReleaseResult> OpenReleaseAsync(
        [Description("A folder inside the repo.")] string repoPath,
        [Description("True only after the developer agreed to move ExoRelease from another session to this one.")] bool? takeOver = null,
        CancellationToken cancellationToken = default)
    {
        await server.EnsureStartedAsync(cancellationToken);
        await Run(() =>
        {
            session.Claim(server.Port, server.Token, takeOver == true);
            return Task.FromResult(true);
        });
        var repo = await Run(() => session.OpenRepoAsync(repoPath, cancellationToken));
        var url = server.PageUrl(repo.Id);
        var pageOpen = server.HasPageOpen(session.Session.Id);
        if (!pageOpen)
        {
            browser.Open(url);
        }

        var context = await session.ContextViewAsync(repo, cancellationToken);
        var rows = await session.OverviewAsync(repo.Id, cancellationToken);
        logger.LogInformation("Opened ExoRelease for {Repo}", repo.Name);
        return new OpenReleaseResult(
            url.ToString(),
            session.Session.Id,
            repo.Id,
            session.Session.FindContext(repo.Id)!.Header(),
            context.AzureDevOpsState,
            context.AzureDevOpsMessage,
            rows.Count,
            context.Watches,
            pageOpen,
            session.EarlierSessions().Where(e => !e.Running).SelectMany(e => e.Watches).Count(w => w.RepoName == repo.Name));
    }

    [McpServerTool(Name = "list_pipelines")]
    [Description("Every pipeline of a repo with its newest run, the ones that need the developer first.")]
    public async Task<IReadOnlyList<PipelineSummary>> ListPipelinesAsync([Description("The repo id from open_release.")] string repoId, CancellationToken cancellationToken = default)
    {
        await Run(async () =>
        {
            await session.RefreshAsync(repoId, cancellationToken);
            return true;
        });
        return [.. (await Run(() => session.OverviewAsync(repoId, cancellationToken))).Select(Summary)];
    }

    [McpServerTool(Name = "watch_change")]
    [Description("Tracks one change until it is released: its pull request's validation run first, then every run that carries its merge commit, one lane per pipeline. Pass the pull request, active or completed; an active one is followed onto its merge commit when it completes. Pass a commit only for a direct push (a commit that merged a pull request is watched as that pull request), or neither for the repo's HEAD. Never a branch. Then propose follow-ups with propose_follow_ups and wait with wait_for_feedback: it returns when the pull request merges, a stage fails, waits for approval or is stuck, and when the change is released.")]
    public async Task<WatchStatus> WatchChangeAsync(
        [Description("The repo id from open_release.")] string repoId,
        [Description("A commit to track when there is no pull request; a short id is fine when the repo has it.")] string? commit = null,
        [Description("The pull request to track, active or completed. Prefer it over a commit.")] int? pullRequestId = null,
        CancellationToken cancellationToken = default)
    {
        var watch = await Run(() => session.WatchAsync(repoId, commit, pullRequestId, toldAgent: true, cancellationToken));
        return await StatusAsync(watch, cancellationToken);
    }

    [McpServerTool(Name = "get_watch_status")]
    [Description("Where a watched change is now: the banner, each pipeline's stages and the follow-ups.")]
    public async Task<WatchStatus> GetWatchStatusAsync([Description("The watch id.")] string watchId, CancellationToken cancellationToken = default)
    {
        var watch = await Run(() => Task.FromResult(session.RequireWatch(watchId)));
        await Run(async () =>
        {
            await session.RefreshAsync(watch.RepoId, cancellationToken);
            return true;
        });
        return await StatusAsync(watch, cancellationToken);
    }

    [McpServerTool(Name = "propose_follow_ups")]
    [Description("Proposes what you will do for each outcome of a watch. Reading and reporting run on their own; anything that changes things shows on the page as 'Needs your confirm' and you must not do it until the developer confirms it. You never approve a deployment.")]
    public async Task<IReadOnlyList<FollowUpView>> ProposeFollowUpsAsync(
        [Description("The watch id.")] string watchId,
        [Description("One follow-up per item.")] IReadOnlyList<FollowUpProposal> followUps,
        CancellationToken cancellationToken = default)
    {
        var added = await Run(() => session.ProposeFollowUpsAsync(
            watchId, [.. followUps.Select(f => (f.Outcome, f.Text, f.ChangesThings))], Exo.Platform.Conversations.AuthorKinds.Agent, cancellationToken));
        return [.. added.Select(WatchAnalysis.FollowUpOf)];
    }

    [McpServerTool(Name = "mark_follow_up_done")]
    [Description("Marks a follow-up done after you did it. Refused for a follow-up that changes things and the developer has not confirmed.")]
    public async Task<FollowUpView> MarkFollowUpDoneAsync(
        [Description("The watch id.")] string watchId,
        [Description("The follow-up id.")] string followUpId,
        [Description("What you did, in one line.")] string? note = null,
        CancellationToken cancellationToken = default) =>
        WatchAnalysis.FollowUpOf(await Run(() => session.MarkFollowUpDoneAsync(watchId, followUpId, note, cancellationToken)));

    [McpServerTool(Name = "classify_failure")]
    [Description("Records what kind of failure a failed stage is, before you try any fix: ourCode, flakyTest, infrastructure or externalCheck. The page shows it on the stage.")]
    public async Task<string> ClassifyFailureAsync(
        [Description("The watch id.")] string watchId,
        [Description("The stage key, such as 875035/StagingServiceTests.")] string stageKey,
        [Description("ourCode, flakyTest, infrastructure or externalCheck.")] string kind,
        [Description("Why, in one line.")] string note,
        CancellationToken cancellationToken = default)
    {
        await Run(async () =>
        {
            await session.ClassifyFailureAsync(watchId, stageKey, kind, note, cancellationToken);
            return true;
        });
        return kind == "externalCheck"
            ? "Recorded. For an external check do not try a fix: tell the developer the next step."
            : "Recorded.";
    }

    [McpServerTool(Name = "get_stage_log")]
    [Description("The end of a stage's log: the failed step's log, or the last step's when none failed.")]
    public async Task<StageLog> GetStageLogAsync(
        [Description("The repo id.")] string repoId,
        [Description("The stage key, such as 875035/StagingServiceTests.")] string stageKey,
        [Description("How many lines from the end, 1 to 2000. Default 200.")] int? lines = null,
        CancellationToken cancellationToken = default) =>
        await Run(() => session.StageLogAsync(repoId, stageKey, lines ?? 200, cancellationToken));

    [McpServerTool(Name = "stop_watch")]
    [Description("Stops watching a change. Call it when the developer asks, or after the change is released and every follow-up is done.")]
    public async Task<string> StopWatchAsync([Description("The watch id.")] string watchId, CancellationToken cancellationToken = default)
    {
        await Run(async () =>
        {
            await session.StopWatchAsync(watchId, cancellationToken);
            return true;
        });
        return "Stopped.";
    }

    private async Task<WatchStatus> StatusAsync(WatchRecord watch, CancellationToken cancellationToken = default)
    {
        var view = await session.ViewAsync(watch, cancellationToken);
        return new WatchStatus(
            watch.Id,
            server.Port == 0 ? "" : server.PageUrl(watch.RepoId, watch.Id).ToString(),
            session.Session.FindContext(watch.RepoId)?.Header() ?? watch.RepoId,
            watch.Commit,
            watch.Title,
            view.PullRequestId,
            view.PullRequestStatus,
            LevelText(view.Banner.Level),
            view.Banner.Text,
            view.Banner.Detail,
            view.Released,
            [.. view.Strips.Select(s => s.Text)],
            [
                .. view.Rows.Where(row => !row.Later).Select(row => new RowSummary(
                    row.PipelineName,
                    row.BuildNumber,
                    row.Url,
                    [
                        .. row.Stages.Select(stage => new StageSummary(
                            stage.Key,
                            stage.Name,
                            stage.Environment,
                            stage.State.ToString(),
                            stage.CoveredBy is { } cover ? $"covered by run {cover.BuildNumber}" : stage.Classification?.Kind)),
                    ],
                    [.. row.AlsoIn.Select(later => $"{later.BuildNumber}: {later.Status}")])),
            ],
            view.FollowUps);
    }

    private static PipelineSummary Summary(PipelineRow row) =>
        new(row.DefinitionId, row.Name, row.Kind, LevelText(row.Level), row.StatusLine, row.BuildNumber, row.Watched);

    private static string LevelText(Exo.Platform.Conversations.ContextLevel level) => level switch
    {
        Exo.Platform.Conversations.ContextLevel.NeedsYou => "needs-you",
        Exo.Platform.Conversations.ContextLevel.Waiting => "waiting",
        Exo.Platform.Conversations.ContextLevel.InProgress => "in-progress",
        _ => "done",
    };

    private static async Task<T> Run<T>(Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (ExoException exception)
        {
            throw new McpException(exception.Message);
        }
        catch (Exception exception) when (ToolFailure.IsUnexpected(exception))
        {
            throw ToolFailure.Unexpected(exception);
        }
    }
}
