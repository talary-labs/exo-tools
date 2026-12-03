using Microsoft.Extensions.Logging;
using ExoCode.Git;

namespace ExoCode.Reviews;

/// <summary>One step the agent asks for: a note on lines of a file.</summary>
/// <param name="EndLine">Defaults to <paramref name="StartLine"/>.</param>
/// <param name="Side"><c>head</c> or <c>base</c>; defaults to <c>head</c>.</param>
public sealed record ExplanationStepRequest(string? File, int StartLine, int? EndLine, string? Side, string? Note);

/// <param name="Links">A pointer link for each step, in step order.</param>
public sealed record ExplainResult(string ExplanationId, bool PageOpen, IReadOnlyList<string> Links);

/// <summary>An explanation as the review page sees it, each step at its current lines.</summary>
public sealed record ExplanationView(string Id, string Title, string Summary, DateTime CreatedAt, IReadOnlyList<ExplanationStepView> Steps);

/// <param name="Changed">True when the lines changed since the step was made; the lines are then the saved ones.</param>
/// <param name="Code">The code the step was made on.</param>
/// <param name="ThreadId">The thread the developer's reply started, or null.</param>
public sealed record ExplanationStepView(
    int Index, string File, string Side, int StartLine, int EndLine, string Note, string Code, bool Changed, string? ThreadId);

/// <summary>Saves the agent's explanations of a review and follows their steps to the code the review shows now.</summary>
public sealed class ReviewExplanations(
    GitReader git,
    ThreadReanchorer reanchorer,
    ReviewPointers pointers,
    ReviewEvents events,
    TimeProvider time,
    ILogger<ReviewExplanations> logger)
{
    public const int MaxExplanations = 20;

    public const int MaxSteps = 12;

    public const int MaxTitleLength = 120;

    public const int MaxSummaryLength = 4000;

    public const int MaxNoteLength = 1000;

    /// <summary>Saves an explanation and offers it to the open review page.</summary>
    /// <exception cref="ReviewRequestException">The text, steps or lines are not valid, the limit is reached or the review is closed.</exception>
    public async Task<ExplainResult> ExplainAsync(
        OpenReview review, string? title, string? summary, IReadOnlyList<ExplanationStepRequest>? steps, CancellationToken cancellationToken)
    {
        var validTitle = ValidText(title, "title", MaxTitleLength);
        var validSummary = ValidText(summary, "summary", MaxSummaryLength);
        if (steps is null || steps.Count == 0)
        {
            throw ReviewRequestException.Invalid("invalid-steps", "Give at least one step: a file, its lines and a note.");
        }

        if (steps.Count > MaxSteps)
        {
            throw ReviewRequestException.Invalid(
                "invalid-steps", $"The explanation has {steps.Count} steps. Use at most {MaxSteps}, or split it into two explanations.");
        }

        List<ExplanationStep> saved = [];
        foreach (var (step, index) in steps.Select((step, index) => (step, index)))
        {
            var note = ValidText(step.Note, $"note of step {index + 1}", MaxNoteLength);
            var lines = await pointers.ResolveAsync(review, step.File, step.Side, step.StartLine, step.EndLine, cancellationToken);
            saved.Add(new ExplanationStep
            {
                File = lines.File,
                Side = lines.Side,
                StartLine = lines.StartLine,
                EndLine = lines.EndLine,
                Note = note,
                Code = lines.Code,
                Blob = lines.Blob,
            });
        }

        var explanation = new AgentExplanation
        {
            Id = ReviewComments.NewId("x_"),
            Title = validTitle,
            Summary = validSummary,
            CreatedAt = time.GetUtcNow().UtcDateTime,
            Steps = saved,
        };

        int count;
        using (await review.LockAsync(cancellationToken))
        {
            var state = review.State;
            if (state.Closed)
            {
                throw ReviewRequestException.NotOpen(review);
            }

            if (state.Explanations.Count >= MaxExplanations)
            {
                throw ReviewRequestException.Conflict(
                    "explanation-limit",
                    $"The review holds {MaxExplanations} explanations, the most it keeps. Ask the developer to dismiss the ones they are done with.");
            }

            state.Explanations.Add(explanation);
            review.Save();
            count = state.Explanations.Count;
        }

        events.Publish(new ExplanationsUpdated(review.Id, count));
        events.Publish(AgentPointed.AtExplanation(review.Id, explanation.Id, explanation.Title));
        return new ExplainResult(
            explanation.Id,
            pointers.PageOpen(review.Id),
            [.. saved.Select(step => pointers.Link(review.Id, step.File, step.Side, step.StartLine, step.EndLine))]);
    }

    /// <summary>Every explanation of the review with its steps at their current lines, newest first.</summary>
    public async Task<IReadOnlyList<ExplanationView>> ListAsync(OpenReview review, CancellationToken cancellationToken)
    {
        List<AgentExplanation> explanations;
        using (await review.LockAsync(cancellationToken))
        {
            explanations = [.. review.State.Explanations];
        }

        var snapshot = review.Snapshot;
        var cache = new ChangesCache();
        List<ExplanationView> views = [];
        for (var index = explanations.Count - 1; index >= 0; index--)
        {
            var explanation = explanations[index];
            List<ExplanationStepView> steps = [];
            for (var step = 0; step < explanation.Steps.Count; step++)
            {
                steps.Add((await FollowAsync(review, snapshot, explanation.Steps[step], step, cache, cancellationToken)).View);
            }

            views.Add(new ExplanationView(explanation.Id, explanation.Title, explanation.Summary, explanation.CreatedAt, steps));
        }

        return views;
    }

    /// <summary>Removes the explanation; threads started from its steps stay.</summary>
    /// <exception cref="ReviewRequestException">The explanation does not exist or the review is closed.</exception>
    public async Task DismissAsync(OpenReview review, string explanationId, CancellationToken cancellationToken)
    {
        int count;
        using (await review.LockAsync(cancellationToken))
        {
            var state = review.State;
            if (state.Closed)
            {
                throw ReviewRequestException.NotOpen(review);
            }

            var explanation = Find(review, explanationId);
            state.Explanations.Remove(explanation);
            review.Save();
            count = state.Explanations.Count;
        }

        events.Publish(new ExplanationsUpdated(review.Id, count));
    }

    /// <summary>The step at its current lines, its side, and the content those lines are in; null content when the lines changed.</summary>
    /// <exception cref="ReviewRequestException">The explanation or the step does not exist.</exception>
    internal async Task<(ExplanationStepView View, ReviewSide Side, SideBlob? Content)> FindStepAsync(
        OpenReview review, string explanationId, int index, CancellationToken cancellationToken)
    {
        ExplanationStep step;
        using (await review.LockAsync(cancellationToken))
        {
            var explanation = Find(review, explanationId);
            step = index >= 0 && index < explanation.Steps.Count
                ? explanation.Steps[index]
                : throw ReviewRequestException.NotFound(
                    "step-not-found", $"Explanation {explanationId} has no step {index}; its steps are 0 to {explanation.Steps.Count - 1}.");
        }

        var (view, content) = await FollowAsync(review, review.Snapshot, step, index, new ChangesCache(), cancellationToken);
        return (view, step.Side, content);
    }

    /// <summary>The saved explanation; call under the review's lock.</summary>
    internal static AgentExplanation Find(OpenReview review, string explanationId) =>
        review.State.Explanations.FirstOrDefault(candidate => candidate.Id == explanationId)
        ?? throw ReviewRequestException.NotFound(
            "explanation-not-found", $"Explanation {explanationId} does not exist in review {review.Id}; it may have been dismissed.");

    private static string ValidText(string? text, string name, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw ReviewRequestException.Invalid("invalid-explanation", $"The {name} is empty.");
        }

        return text.Length > maxLength
            ? throw ReviewRequestException.Invalid(
                "invalid-explanation", $"The {name} is {text.Length} characters long. Keep it to at most {maxLength} characters.")
            : text;
    }

    /// <summary>Maps the step from its saved lines to the content the review shows now; keeps the saved lines when they changed.</summary>
    private async Task<(ExplanationStepView View, SideBlob? Content)> FollowAsync(
        OpenReview review, ReviewSnapshot snapshot, ExplanationStep step, int index, ChangesCache cache, CancellationToken cancellationToken)
    {
        SideBlob? content = null;
        var (file, startLine, endLine) = (step.File, step.StartLine, step.EndLine);
        try
        {
            var (path, current) = await CurrentContentAsync(review, snapshot, step, cancellationToken);
            if (current is not null
                && await reanchorer.MapAsync(
                    snapshot.RepoRoot, step.Blob, current.Blob, step.StartLine, step.EndLine, step.Code, cache, cancellationToken) is { } range)
            {
                (file, startLine, endLine) = (path!, range.StartLine, range.EndLine);
                content = current;
            }
        }
        catch (GitCommandException exception)
        {
            logger.LogWarning(exception, "Could not follow step {Step} of an explanation in review {ReviewId}", index, review.Id);
        }

        var view = new ExplanationStepView(
            index, file, ThreadView.SideName(step.Side), startLine, endLine, step.Note, step.Code, content is null, step.ThreadId);
        return (view, content);
    }

    /// <returns>The review path of the step's file and its content, or nulls when the file is no longer on the step's side.</returns>
    private async Task<(string? Path, SideBlob? Content)> CurrentContentAsync(
        OpenReview review, ReviewSnapshot snapshot, ExplanationStep step, CancellationToken cancellationToken)
    {
        string[] candidates =
        [
            step.File,
            .. snapshot.Files
                .Where(file => step.Side == ReviewSide.Head && file.Status == ChangeStatus.Renamed && file.OldPath == step.File)
                .Select(file => file.Path),
        ];
        foreach (var path in candidates)
        {
            try
            {
                return (path, await SideContent.FindAsync(git, review, snapshot, path, step.Side, cancellationToken));
            }
            catch (ReviewRequestException)
            {
            }
        }

        return (null, null);
    }
}
