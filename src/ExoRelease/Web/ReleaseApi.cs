using Exo.Platform.Conversations;
using ExoRelease.Release;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace ExoRelease.Web;

public sealed record NewWatchRequest(string? Commit, int? PullRequestId);

public sealed record FollowUpRequest(bool? Confirmed, string? Text);

public sealed record NewFollowUpRequest(string? Outcome, string? Text, bool? ChangesThings);

public sealed record PipelinesResponse(string RepoId, string State, string? Message, DateTimeOffset? FetchedAt, IReadOnlyList<PipelineRow> Pipelines);

/// <summary>The HTTP routes the ExoRelease page talks to.</summary>
public static class ReleaseApi
{
    public static IEndpointRouteBuilder MapReleaseApi(this IEndpointRouteBuilder app, ReleaseSession session)
    {
        var api = app.MapGroup("/api");
        api.MapGet("/session", (CancellationToken ct) => Handle(async () => Results.Ok(await session.SessionViewAsync(ct))));

        api.MapGet("/repos/{repoId}/pipelines", (string repoId, CancellationToken ct) => Handle(async () =>
        {
            var snapshot = session.SnapshotOf(repoId);
            var rows = await session.OverviewAsync(repoId, ct);
            return Results.Ok(new PipelinesResponse(repoId, snapshot.State.ToContractValue(), snapshot.Message, snapshot.FetchedAt, rows));
        }));

        api.MapPost("/repos/{repoId}/refresh", (string repoId, CancellationToken ct) => Handle(async () =>
        {
            await session.RefreshAsync(repoId, ct);
            return Results.NoContent();
        }));

        api.MapGet("/repos/{repoId}/stages/{runId:int}/{stageId}/log", (string repoId, int runId, string stageId, int? lines, CancellationToken ct) =>
            Handle(async () => Results.Ok(await session.StageLogAsync(repoId, $"{runId}/{stageId}", lines ?? 200, ct))));

        api.MapPost("/repos/{repoId}/watches", (string repoId, NewWatchRequest? request, CancellationToken ct) => Handle(async () =>
        {
            var watch = await session.WatchAsync(repoId, request?.Commit, request?.PullRequestId, toldAgent: false, ct);
            return Results.Ok(await session.ViewAsync(watch, ct));
        }));

        api.MapGet("/earlier", () => Handle(() => Task.FromResult(Results.Ok(session.EarlierSessions()))));

        api.MapPost("/earlier/{earlierId}/watches/{watchId}", (string earlierId, string watchId, CancellationToken ct) => Handle(async () =>
        {
            var watch = await session.BringInAsync(earlierId, watchId, ct);
            return Results.Ok(await session.ViewAsync(watch, ct));
        }));

        api.MapGet("/watches/{watchId}", (string watchId, CancellationToken ct) =>
            Handle(async () => Results.Ok(await session.ViewAsync(session.RequireWatch(watchId), ct))));

        api.MapDelete("/watches/{watchId}", (string watchId, CancellationToken ct) => Handle(async () =>
        {
            await session.StopWatchAsync(watchId, ct);
            return Results.NoContent();
        }));

        api.MapPost("/watches/{watchId}/follow-ups", (string watchId, NewFollowUpRequest? request, CancellationToken ct) => Handle(async () =>
        {
            if (request is not { Outcome: { } outcome, Text: { Length: > 0 } text })
            {
                return Results.BadRequest(new { error = "invalid-request", message = "A follow-up needs an outcome and a text." });
            }

            var added = await session.ProposeFollowUpsAsync(watchId, [(outcome, text, request.ChangesThings ?? true)], AuthorKinds.Developer, ct);
            return Results.Ok(WatchAnalysis.FollowUpOf(added[0]));
        }));

        api.MapPut("/watches/{watchId}/follow-ups/{followUpId}", (string watchId, string followUpId, FollowUpRequest? request, CancellationToken ct) =>
            Handle(async () =>
            {
                await session.UpdateFollowUpAsync(watchId, followUpId, request?.Confirmed, request?.Text, ct);
                return Results.NoContent();
            }));

        api.MapDelete("/watches/{watchId}/follow-ups/{followUpId}", (string watchId, string followUpId, CancellationToken ct) => Handle(async () =>
        {
            await session.RemoveFollowUpAsync(watchId, followUpId, ct);
            return Results.NoContent();
        }));

        api.MapPost("/watches/{watchId}/stages/{runId:int}/{stageId}/reopen", (string watchId, int runId, string stageId, CancellationToken ct) =>
            Handle(async () =>
            {
                await session.ReopenCoveredAsync(watchId, $"{runId}/{stageId}", ct);
                return Results.NoContent();
            }));

        api.MapGet("/events", async (HttpContext context, ReleaseEvents events, ServerSession server, IHostApplicationLifetime lifetime) =>
        {
            using var subscription = events.Subscribe(session.Session.Id);
            await EventStream.WriteAsync(context, subscription.Reader, server.KeepAliveInterval, lifetime.ApplicationStopping);
        });

        api.MapConversationApi(session);
        app.MapPageFallback();
        return app;
    }

    private static async Task<IResult> Handle(Func<Task<IResult>> action)
    {
        try
        {
            return await action();
        }
        catch (ReleaseException exception)
        {
            return exception.NotFound
                ? Results.NotFound(new { error = exception.Code, message = exception.Message })
                : Results.BadRequest(new { error = exception.Code, message = exception.Message });
        }
    }
}
