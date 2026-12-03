using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace Exo.Platform.Conversations;

public sealed record NewThreadRequest(string? ContextId, string? ItemType, string? ItemRef, AnchorSnapshot? Anchor, string? Body);

public sealed record BodyRequest(string? Body);

public sealed record ResolvedRequest(bool Resolved);

public sealed record SelectionRequest(string? ContextId, string? ItemType, string? ItemRef, AnchorSnapshot? Anchor);

public sealed record ThreadsResponse(IReadOnlyList<ThreadView> Threads);

public sealed record SendResponse(string BatchId, int CommentCount);

/// <summary>The HTTP routes every tool's page uses for its threads, the Send button and what the developer points at.</summary>
public static class ConversationApi
{
    /// <param name="sessions">Finds the session a request names, or the one session of the process.</param>
    public static RouteGroupBuilder MapConversationApi(this RouteGroupBuilder group, IExoSessions sessions)
    {
        group.MapGet("/threads", (CancellationToken ct) =>
            Handle(sessions, async session => Results.Ok(new ThreadsResponse(await session.Conversation.ReadAsync(ConversationViews.Threads, ct)))));

        group.MapPost("/threads", (NewThreadRequest? request, CancellationToken ct) =>
            Handle(sessions, async session =>
            {
                if (request is not { ContextId: { } contextId, ItemType: { } itemType, ItemRef: { } itemRef, Anchor: { } anchor })
                {
                    return Results.BadRequest(new { error = "invalid-request", message = "A thread needs its context, item type, item and anchor." });
                }

                if (session.FindContext(contextId) is null)
                {
                    return Results.BadRequest(new { error = "unknown-context", message = $"The session has no context {contextId}." });
                }

                var thread = await session.Conversation.StartThreadAsync(contextId, itemType, itemRef, anchor, request.Body, "You", ct);
                return Results.Created($"threads/{thread.Id}", new { thread.Id });
            }));

        group.MapPost("/threads/{threadId}/comments", (string threadId, BodyRequest? request, CancellationToken ct) =>
            Handle(sessions, async session =>
            {
                var comment = await session.Conversation.AddDraftReplyAsync(threadId, request?.Body, "You", ct);
                return Results.Created($"comments/{comment.Id}", new { comment.Id });
            }));

        group.MapPatch("/comments/{commentId}", (string commentId, BodyRequest? request, CancellationToken ct) =>
            Handle(sessions, async session =>
            {
                await session.Conversation.EditDraftAsync(commentId, request?.Body, ct);
                return Results.NoContent();
            }));

        group.MapDelete("/comments/{commentId}", (string commentId, CancellationToken ct) =>
            Handle(sessions, async session =>
            {
                await session.Conversation.DeleteDraftAsync(commentId, ct);
                return Results.NoContent();
            }));

        group.MapPut("/threads/{threadId}/resolved", (string threadId, ResolvedRequest? request, CancellationToken ct) =>
            Handle(sessions, async session =>
            {
                if (request is null)
                {
                    return Results.BadRequest(new { error = "invalid-request", message = "The body must hold 'resolved'." });
                }

                await session.Conversation.SetResolvedAsync(threadId, request.Resolved, ct);
                return Results.NoContent();
            }));

        group.MapPost("/threads/{threadId}/dismiss", (string threadId, CancellationToken ct) =>
            Handle(sessions, async session =>
            {
                await session.Conversation.DismissAsync(threadId, ct);
                return Results.NoContent();
            }));

        group.MapPost("/finish", (CancellationToken ct) =>
            Handle(sessions, async session =>
            {
                if (session.Finished)
                {
                    return Results.NoContent();
                }

                if (await session.Conversation.ReadAsync(state => state.Threads.Any(t => t.Comments.Any(c => c.State == CommentState.Draft)), ct))
                {
                    await session.Conversation.SendAsync(ct);
                }

                await session.FinishAsync(ct);
                return Results.NoContent();
            }));

        group.MapPost("/send", (CancellationToken ct) =>
            Handle(sessions, async session =>
            {
                var batch = await session.Conversation.SendAsync(ct);
                return Results.Ok(new SendResponse(batch.Id, batch.CommentIds.Count));
            }));

        group.MapPut("/selection", (SelectionRequest? request, TimeProvider time) =>
            Handle(sessions, session =>
            {
                if (request is not { ContextId: { } contextId, ItemType: { } itemType, ItemRef: { } itemRef, Anchor: { } anchor })
                {
                    return Task.FromResult(Results.BadRequest(new { error = "invalid-request", message = "A selection needs its context, item type, item and anchor." }));
                }

                session.Select(new Selection(contextId, itemType, itemRef, anchor, time.GetUtcNow().UtcDateTime));
                return Task.FromResult(Results.NoContent());
            }));

        group.MapGet("/feedback/pending", async (int? waitSec, AgentFeedback feedback, IHostApplicationLifetime lifetime, CancellationToken ct) =>
        {
            if (sessions.Find(null) is not { } session)
            {
                return Results.NotFound();
            }

            var seconds = waitSec ?? 60;
            if (seconds is < 1 or > 120)
            {
                return Results.BadRequest(new { error = "invalid-wait", message = "waitSec must be between 1 and 120." });
            }

            // Answering on shutdown keeps a waiting watcher from holding the server up.
            using var ended = CancellationTokenSource.CreateLinkedTokenSource(ct, lifetime.ApplicationStopping);
            try
            {
                return Results.Ok(await feedback.PeekAsync(session, TimeSpan.FromSeconds(seconds), ended.Token));
            }
            catch (OperationCanceledException) when (lifetime.ApplicationStopping.IsCancellationRequested)
            {
                return Results.Json(new { error = "stopping" }, statusCode: StatusCodes.Status503ServiceUnavailable);
            }
        });

        return group;
    }

    /// <summary>The response for a refused request: 404 for a missing thread or comment, else 400, with the code and message.</summary>
    public static IResult ErrorResult(ConversationException exception) =>
        exception.NotFound
            ? Results.NotFound(new { error = exception.Code, message = exception.Message })
            : Results.BadRequest(new { error = exception.Code, message = exception.Message });

    private static async Task<IResult> Handle(IExoSessions sessions, Func<ExoSession, Task<IResult>> action)
    {
        if (sessions.Find(null) is not { } session)
        {
            return Results.NotFound(new { error = "no-session", message = "No session is open." });
        }

        if (session.Closed)
        {
            return Results.Conflict(new { error = "session-closed", message = "The agent closed this session." });
        }

        try
        {
            return await action(session);
        }
        catch (ConversationException exception)
        {
            return ErrorResult(exception);
        }
    }
}
