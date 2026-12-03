namespace ExoCode.Reviews;

public enum ReviewErrorKind
{
    Invalid,
    NotFound,
    Conflict,
}

/// <summary>A refused review change, with the error code the HTTP API returns for it.</summary>
public sealed class ReviewRequestException(ReviewErrorKind kind, string code, string message) : ExoCodeException(message)
{
    public ReviewErrorKind Kind { get; } = kind;

    public string Code { get; } = code;

    public static ReviewRequestException Invalid(string code, string message) => new(ReviewErrorKind.Invalid, code, message);

    public static ReviewRequestException NotFound(string code, string message) => new(ReviewErrorKind.NotFound, code, message);

    public static ReviewRequestException Conflict(string code, string message) => new(ReviewErrorKind.Conflict, code, message);

    public static ReviewRequestException Closed(string reviewId) =>
        Conflict("review-closed", $"Review {reviewId} is closed. Call open_review to reopen it.");

    public static ReviewRequestException TakenOver(string reviewId) =>
        Conflict(
            "review-taken-over",
            $"Review {reviewId} was taken over by another ExoCode session, which has its comments now. "
            + "Do not reopen it unless the developer asks.");

    /// <summary>Why <paramref name="review"/> takes no more changes: closed, or taken over by another session.</summary>
    internal static ReviewRequestException NotOpen(OpenReview review) => review.TakenOver ? TakenOver(review.Id) : Closed(review.Id);
}
