using System.Text.Json;

namespace ExoCode.Reviews;

/// <summary>Something the review page should learn about; <see cref="PageEvent.Name"/> is the event stream's event name.</summary>
public abstract record ReviewEvent(string ReviewId) : PageEvent(ReviewId)
{
    public override string Data() => this switch
    {
        ReviewUpdated updated => Json(new { updated.ReviewId, updated.Head }),
        ThreadsUpdated threads => Json(new { threads.ReviewId, threads.Reason }),
        AzureDevOpsUpdated azureDevOps => Json(new { azureDevOps.ReviewId, azureDevOps.State, azureDevOps.Loading }),
        AgentStatus status => Json(new { status.ReviewId, status.Waiting, status.LastDeliveredBatchId }),
        ExplanationsUpdated explanations => Json(new { explanations.ReviewId, explanations.Count }),
        AgentPointed pointed => Json(new
        {
            pointed.ReviewId,
            pointed.Kind,
            pointed.File,
            pointed.Side,
            pointed.StartLine,
            pointed.EndLine,
            pointed.ExplanationId,
            pointed.Title,
        }),
        ReviewClosed closed => Json(new { closed.ReviewId, closed.TakenOver }),
        ReviewOpened opened => Json(new { opened.ReviewId, opened.OpenedId }),
        _ => Json(new { ReviewId }),
    };

    private static string Json(object value) => JsonSerializer.Serialize(value, JsonSerializerOptions.Web);
}

/// <summary>The review was rebuilt at a new branch tip, finished or reopened.</summary>
public sealed record ReviewUpdated(string ReviewId, string Head) : ReviewEvent(ReviewId)
{
    public override string Name => "review-updated";
}

/// <summary>An Azure DevOps fetch started or ended.</summary>
/// <param name="State">The contract value of the fetch's state, for example <c>not-logged-in</c>.</param>
public sealed record AzureDevOpsUpdated(string ReviewId, string State, bool Loading) : ReviewEvent(ReviewId)
{
    public override string Name => "azure-devops-updated";
}

/// <param name="Reason">One of <c>agent-reply</c>, <c>resolved</c>, <c>drafts</c>, <c>sent</c>, <c>reanchored</c>, <c>azure-devops</c>.</param>
public sealed record ThreadsUpdated(string ReviewId, string Reason) : ReviewEvent(ReviewId)
{
    public override string Name => "threads-updated";
}

/// <summary>The agent started or stopped waiting for feedback.</summary>
public sealed record AgentStatus(string ReviewId, bool Waiting, string? LastDeliveredBatchId) : ReviewEvent(ReviewId)
{
    public override string Name => "agent-status";
}

/// <summary>An explanation was made, dismissed or answered; <see cref="Count"/> is how many the review has.</summary>
public sealed record ExplanationsUpdated(string ReviewId, int Count) : ReviewEvent(ReviewId)
{
    public override string Name => "explanations-updated";
}

/// <summary>The agent pointed at lines or explained code, for the page to offer.</summary>
/// <param name="Kind"><c>lines</c> or <c>explanation</c>.</param>
public sealed record AgentPointed(
    string ReviewId, string Kind, string? File, string? Side, int? StartLine, int? EndLine, string? ExplanationId, string? Title)
    : ReviewEvent(ReviewId)
{
    public override string Name => "agent-pointed";

    public static AgentPointed AtLines(string reviewId, string file, string side, int startLine, int endLine) =>
        new(reviewId, "lines", file, side, startLine, endLine, null, null);

    public static AgentPointed AtExplanation(string reviewId, string explanationId, string title) =>
        new(reviewId, "explanation", null, null, null, null, explanationId, title);
}

/// <param name="TakenOver">True when another session took the review over, rather than the agent closing it.</param>
public sealed record ReviewClosed(string ReviewId, bool TakenOver = false) : ReviewEvent(ReviewId)
{
    public override string Name => "review-closed";
}

/// <summary>Tells an open page of this session to switch to a review the agent just opened, so no second tab opens.</summary>
public sealed record ReviewOpened(string ReviewId, string OpenedId) : ReviewEvent(ReviewId)
{
    public override string Name => "review-opened";
}

/// <summary>Fans review events out to every open page of that review.</summary>
public sealed class ReviewEvents : EventHub<ReviewEvent>;
