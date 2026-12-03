using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using ExoCode.Reviews;

namespace ExoCode.Web;

public sealed record ThreadsResponse(IReadOnlyList<ThreadView> Threads);

public sealed record BodyRequest(string? Body);

public sealed record ResolvedRequest(bool Resolved);

public sealed record ExplanationsResponse(IReadOnlyList<ExplanationView> Explanations);

/// <summary>The HTTP endpoints for a review's threads, drafts, agent explanations, send and finish.</summary>
public static class ThreadApi
{
    public static RouteGroupBuilder MapThreadApi(this RouteGroupBuilder reviews)
    {
        reviews.MapGet("/threads", (string id, ReviewRegistry registry, ReviewComments comments, CancellationToken cancellationToken) =>
            Handle(registry, id, async review => Results.Ok(new ThreadsResponse(await comments.ListAsync(review, cancellationToken)))));

        reviews.MapPost("/threads", (string id, NewThread? request, ReviewRegistry registry, ReviewComments comments, CancellationToken cancellationToken) =>
            Handle(registry, id, async review =>
            {
                var thread = await comments.CreateThreadAsync(
                    review, request ?? new NewThread(null, null, 0, 0, null), cancellationToken);
                return Results.Created($"/api/reviews/{id}/threads/{thread.Id}", thread);
            }));

        reviews.MapPost("/threads/{threadId}/comments", (string id, string threadId, BodyRequest? request, ReviewRegistry registry, ReviewComments comments, CancellationToken cancellationToken) =>
            Handle(registry, id, async review =>
            {
                var comment = await comments.AddDraftReplyAsync(review, threadId, request?.Body, cancellationToken);
                return Results.Created($"/api/reviews/{id}/comments/{comment.Id}", comment);
            }));

        reviews.MapPatch("/comments/{commentId}", (string id, string commentId, BodyRequest? request, ReviewRegistry registry, ReviewComments comments, CancellationToken cancellationToken) =>
            Handle(registry, id, async review =>
                Results.Ok(await comments.EditDraftAsync(review, commentId, request?.Body, cancellationToken))));

        reviews.MapDelete("/comments/{commentId}", (string id, string commentId, ReviewRegistry registry, ReviewComments comments, CancellationToken cancellationToken) =>
            Handle(registry, id, async review =>
            {
                await comments.DeleteDraftAsync(review, commentId, cancellationToken);
                return Results.NoContent();
            }));

        reviews.MapPut("/threads/{threadId}/resolved", (string id, string threadId, ResolvedRequest? request, ReviewRegistry registry, ReviewComments comments, CancellationToken cancellationToken) =>
            Handle(registry, id, async review =>
            {
                if (request is null)
                {
                    return Results.BadRequest(new { error = "invalid-request", message = "The body must hold 'resolved'." });
                }

                await comments.SetResolvedAsync(review, threadId, request.Resolved, cancellationToken);
                return Results.NoContent();
            }));

        reviews.MapPost("/threads/{threadId}/dismiss", (string id, string threadId, ReviewRegistry registry, ReviewComments comments, CancellationToken cancellationToken) =>
            Handle(registry, id, async review =>
            {
                await comments.DismissThreadAsync(review, threadId, cancellationToken);
                return Results.NoContent();
            }));

        reviews.MapGet("/explanations", (string id, ReviewRegistry registry, ReviewExplanations explanations, CancellationToken cancellationToken) =>
            Handle(registry, id, async review =>
                Results.Ok(new ExplanationsResponse(await explanations.ListAsync(review, cancellationToken)))));

        reviews.MapDelete("/explanations/{explanationId}", (string id, string explanationId, ReviewRegistry registry, ReviewExplanations explanations, CancellationToken cancellationToken) =>
            Handle(registry, id, async review =>
            {
                await explanations.DismissAsync(review, explanationId, cancellationToken);
                return Results.NoContent();
            }));

        reviews.MapPost("/explanations/{explanationId}/steps/{index:int}/reply", (string id, string explanationId, int index, BodyRequest? request, ReviewRegistry registry, ReviewComments comments, CancellationToken cancellationToken) =>
            Handle(registry, id, async review =>
            {
                var thread = await comments.ReplyToStepAsync(review, explanationId, index, request?.Body, cancellationToken);
                return Results.Created($"/api/reviews/{id}/threads/{thread.Id}", thread);
            }));

        reviews.MapPost("/send", (string id, ReviewRegistry registry, ReviewComments comments, CancellationToken cancellationToken) =>
            Handle(registry, id, async review => Results.Ok(await comments.SendAsync(review, cancellationToken))));

        reviews.MapPost("/finish", (string id, HttpRequest request, ReviewRegistry registry, ReviewComments comments, CancellationToken cancellationToken) =>
            Handle(registry, id, async review =>
            {
                var choices = await FinishChoicesAsync(request, cancellationToken);
                return Results.Ok(await comments.FinishAsync(review, choices, cancellationToken));
            }));

        reviews.MapPost("/reopen", (string id, ReviewRegistry registry, ReviewComments comments, CancellationToken cancellationToken) =>
            Handle(registry, id, async review =>
            {
                await comments.ReopenAsync(review, cancellationToken);
                return Results.NoContent();
            }));

        return reviews;
    }

    /// <summary>The response for a refused request: 400 or 404 with the error code and a message, or 409 with the error code.</summary>
    internal static IResult ErrorResult(ReviewRequestException exception) => exception.Kind switch
    {
        ReviewErrorKind.Invalid => Results.BadRequest(new { error = exception.Code, message = exception.Message }),
        ReviewErrorKind.NotFound => Results.NotFound(new { error = exception.Code, message = exception.Message }),
        _ => Results.Conflict(new { error = exception.Code }),
    };

    /// <summary>Reads the optional <see cref="FinishChoices"/> body; no body asks for nothing once the review closes.</summary>
    /// <exception cref="ReviewRequestException">The body is not a finish request, or asks for more than one choice.</exception>
    private static async Task<FinishChoices> FinishChoicesAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (!request.HasJsonContentType())
        {
            return FinishChoices.None;
        }

        FinishChoices choices;
        try
        {
            choices = await request.ReadFromJsonAsync<FinishChoices>(cancellationToken) ?? FinishChoices.None;
        }
        catch (JsonException)
        {
            throw ReviewRequestException.Invalid("invalid-finish", "The finish request is not valid JSON.");
        }

        if (!choices.IsSingle)
        {
            throw ReviewRequestException.Invalid(
                "invalid-finish", "A finish can request a human review, a new pull request or a review outcome, only one of them.");
        }

        return choices;
    }

    private static async Task<IResult> Handle(ReviewRegistry registry, string id, Func<OpenReview, Task<IResult>> action)
    {
        if (registry.Find(id) is not { } review)
        {
            return Results.NotFound();
        }

        return await action(review);
    }
}
