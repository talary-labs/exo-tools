using Exo.Platform.Conversations;
using ExoInvestigate.Investigations;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace ExoInvestigate.Web;

public sealed record NewFindingRequest(string? Statement, IReadOnlyList<string>? EvidenceIds, string? CaseId);

public sealed record FindingDecisionRequest(string? Status, bool? InReport);

public sealed record ReportOrderRequest(IReadOnlyList<string>? Order);

public sealed record SectionRequest(string? Text);

public sealed record FinishRequest(string? Outcome, bool? IncludeUnconfirmed, bool? IncludeThreads);

public sealed record NextStepRequest(bool? Confirmed, string? Text);

public sealed record NewNextStepRequest(string? Text, bool? ChangesThings);

public sealed record NewCaseRequest(string? Title, IReadOnlyList<LinkedId>? Ids, string? Note);

public sealed record ReportPreview(string Markdown, int Redacted);

public sealed record ConfirmScopeRequest(int? Version);

/// <summary>The HTTP routes the ExoInvestigate page talks to.</summary>
public static class InsightsApi
{
    public static IEndpointRouteBuilder MapInsightsApi(this IEndpointRouteBuilder app, InsightsSession session)
    {
        var api = app.MapGroup("/api");
        api.MapGet("/session", () => Handle(() => Results.Ok(session.SessionView())));

        api.MapGet("/investigations/{id}", (string id) => Handle(() => Results.Ok(session.View(id))));

        api.MapGet("/earlier", () => Handle(() => Results.Ok(session.EarlierSessions())));

        api.MapPost("/investigations/{id}/bring-in", (string id, CancellationToken ct) => Handle(async () =>
        {
            var investigation = await session.OpenAsync(id, ct);
            return Results.Ok(session.View(investigation.Id));
        }));

        api.MapGet("/investigations/{id}/timeline", (string id, string? caseId) => Handle(() => Results.Ok(session.TimelineOf(id, caseId))));

        api.MapPost("/investigations/{id}/scope/confirm", (string id, ConfirmScopeRequest? request, CancellationToken ct) => Handle(async () =>
        {
            await session.ConfirmScopeAsync(id, "page", request?.Version ?? -1, ct);
            return Results.NoContent();
        }));

        api.MapPost("/investigations/{id}/cases", (string id, NewCaseRequest? request, CancellationToken ct) => Handle(async () =>
            Results.Ok(await session.AddCaseAsync(id, request?.Title ?? "", request?.Ids ?? [], request?.Note, AuthorKinds.Developer, ct))));

        api.MapPost("/investigations/{id}/findings", (string id, NewFindingRequest? request, CancellationToken ct) => Handle(async () =>
            Results.Ok(await session.AddFindingAsync(id, request?.Statement ?? "", request?.EvidenceIds ?? [], request?.CaseId, null, null, AuthorKinds.Developer, ct))));

        api.MapPut("/findings/{findingId}", (string findingId, FindingDecisionRequest? request, CancellationToken ct) => Handle(async () =>
        {
            await session.DecideFindingAsync(findingId, request?.Status, request?.InReport, ct);
            return Results.NoContent();
        }));

        api.MapPut("/investigations/{id}/report/order", (string id, ReportOrderRequest? request, CancellationToken ct) => Handle(async () =>
        {
            await session.ReorderReportAsync(id, request?.Order ?? [], ct);
            return Results.NoContent();
        }));

        api.MapPut("/investigations/{id}/report/sections/{section}", (string id, string section, SectionRequest? request, CancellationToken ct) => Handle(async () =>
        {
            await session.SetReportSectionAsync(id, section, request?.Text ?? "", ct);
            return Results.NoContent();
        }));

        api.MapGet("/investigations/{id}/report", (string id, bool? includeUnconfirmed, bool? includeThreads) => Handle(() =>
        {
            var (markdown, redacted) = session.ReportPreview(id, new ReportOptions(includeUnconfirmed == true, includeThreads == true));
            return Results.Ok(new ReportPreview(markdown, redacted));
        }));

        api.MapPost("/investigations/{id}/finish", (string id, FinishRequest? request, CancellationToken ct) => Handle(async () =>
        {
            var finished = await session.FinishAsync(id, request?.Outcome ?? "", new ReportOptions(request?.IncludeUnconfirmed == true, request?.IncludeThreads == true), ct);
            return Results.Ok(new { finished.ReportFile });
        }));

        api.MapPost("/investigations/{id}/reopen", (string id, CancellationToken ct) => Handle(async () =>
        {
            await session.ReopenAsync(id, ct);
            return Results.NoContent();
        }));

        api.MapPost("/investigations/{id}/next-steps", (string id, NewNextStepRequest? request, CancellationToken ct) => Handle(async () =>
        {
            if (request is not { Text: { Length: > 0 } text })
            {
                return Results.BadRequest(new { error = "invalid-request", message = "A next step needs a text." });
            }

            var added = await session.ProposeNextStepsAsync(id, [(text, request.ChangesThings ?? true)], AuthorKinds.Developer, ct);
            return Results.Ok(InsightsViews.NextStepOf(added[0]));
        }));

        api.MapPut("/investigations/{id}/next-steps/{stepId}", (string id, string stepId, NextStepRequest? request, CancellationToken ct) => Handle(async () =>
        {
            await session.UpdateNextStepAsync(id, stepId, request?.Confirmed, request?.Text, ct);
            return Results.NoContent();
        }));

        api.MapDelete("/investigations/{id}/next-steps/{stepId}", (string id, string stepId, CancellationToken ct) => Handle(async () =>
        {
            await session.RemoveNextStepAsync(id, stepId, ct);
            return Results.NoContent();
        }));

        api.MapGet("/evidence/{evidenceId}/rows", (string evidenceId, int? offset, int? limit, string? column, string? contains) =>
            Handle(() => Results.Ok(session.Rows(evidenceId, offset ?? 0, limit ?? 100, column, contains))));

        api.MapPost("/evidence/{evidenceId}/rerun", (string evidenceId, CancellationToken ct) => Handle(async () =>
            Results.Ok(InsightsViews.EvidenceOf((await session.RerunAsync(evidenceId, ct)).Evidence))));

        api.MapPost("/evidence/{evidenceId}/save-query", (string evidenceId, CancellationToken ct) => Handle(async () =>
            Results.Ok(InsightsViews.SavedQueryOf(await session.SaveEvidenceQueryAsync(evidenceId, ct)))));

        api.MapDelete("/saved-queries/{queryId}", (string queryId, CancellationToken ct) => Handle(async () =>
        {
            await session.RemoveSavedQueryAsync(queryId, ct);
            return Results.NoContent();
        }));

        api.MapGet("/events", async (HttpContext context, InsightsEvents events, ServerSession server, IHostApplicationLifetime lifetime) =>
        {
            using var subscription = events.Subscribe(session.Session.Id);
            await EventStream.WriteAsync(context, subscription.Reader, server.KeepAliveInterval, lifetime.ApplicationStopping);
        });

        api.MapConversationApi(session);
        app.MapPageFallback();
        return app;
    }

    private static IResult Handle(Func<IResult> action) => Handle(() => Task.FromResult(action())).GetAwaiter().GetResult();

    private static async Task<IResult> Handle(Func<Task<IResult>> action)
    {
        try
        {
            return await action();
        }
        catch (InsightsException exception)
        {
            return exception.NotFound
                ? Results.NotFound(new { error = exception.Code, message = exception.Message })
                : Results.BadRequest(new { error = exception.Code, message = exception.Message });
        }
    }
}
