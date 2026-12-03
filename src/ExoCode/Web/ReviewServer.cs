using ExoCode.Reviews;

namespace ExoCode.Web;

/// <summary>Runs the review web server on a random loopback port for the rest of the process.</summary>
public sealed class ReviewServer(IServiceProvider services) : IReviewServer, IAsyncDisposable
{
    private readonly LocalWebServer server = new(
        ReviewSession.Create(),
        (session, configureHost) => ReviewWebApp.Build(services, session, configureHost));

    public Task EnsureStartedAsync(CancellationToken cancellationToken) => server.EnsureStartedAsync(cancellationToken);

    public int Port => server.Port;

    public string Token => server.Token;

    public Uri ReviewUrl(string reviewId) => server.PageUrl($"reviews/{reviewId}");

    public ValueTask DisposeAsync() => server.DisposeAsync();
}
