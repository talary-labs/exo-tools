namespace ExoCode.Reviews;

/// <summary>The local web server that shows reviews, started on first use.</summary>
public interface IReviewServer
{
    /// <summary>Starts the server unless it is already running.</summary>
    Task EnsureStartedAsync(CancellationToken cancellationToken);

    /// <summary>The address that opens a review in the browser, token included; valid once started.</summary>
    Uri ReviewUrl(string reviewId);

    /// <summary>The port the server listens on; zero until started.</summary>
    int Port { get; }

    /// <summary>The token every request must carry.</summary>
    string Token { get; }
}
