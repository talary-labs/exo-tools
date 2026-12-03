using ExoRelease.Release;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace ExoRelease.Web;

/// <summary>Builds and runs the ExoRelease page and its API on a random loopback port, started on first use.</summary>
public sealed class ReleaseServer(IServiceProvider services) : IAsyncDisposable
{
    public const string ToolName = "exorelease";

    /// <summary>The page shell lives under <c>/release</c> and holds no data, so it opens without the token.</summary>
    public static readonly IReadOnlyList<string> ShellPaths = ["/release"];

    private readonly LocalWebServer server = new(
        new ServerSession(ToolName, ShellPaths),
        (session, configureHost) => Build(services, session, configureHost));

    public Task EnsureStartedAsync(CancellationToken cancellationToken) => server.EnsureStartedAsync(cancellationToken);

    public int Port => server.Port;

    public string Token => server.Token;

    /// <summary>The page address, opening a repo or a watch when given.</summary>
    public Uri PageUrl(string? repoId = null, string? watchId = null)
    {
        var url = server.PageUrl("release");
        var extra = string.Join("", new[] { repoId is null ? null : $"&repo={repoId}", watchId is null ? null : $"&watch={watchId}" });
        return new Uri(url + extra);
    }

    public static WebApplication Build(IServiceProvider services, ServerSession session, Action<WebApplicationBuilder> configureHost, string? webRootPath = null)
    {
        var builder = ExoWebApp.CreateBuilder(session, configureHost, webRootPath);
        builder.Services.AddSingleton(_ => services.GetRequiredService<ReleaseEvents>());
        builder.Services.AddSingleton(_ => services.GetRequiredService<Exo.Platform.Conversations.AgentFeedback>());
        builder.Services.AddSingleton(_ => services.GetRequiredService<TimeProvider>());
        var app = builder.Build();
        app.UseExoBasics();
        app.MapReleaseApi(services.GetRequiredService<ReleaseSession>());
        return app;
    }

    /// <summary>True when a page of the session is open, so a tool does not open a second browser tab.</summary>
    public bool HasPageOpen(string sessionId) => services.GetRequiredService<ReleaseEvents>().SubscriberCount(sessionId) > 0;

    public ValueTask DisposeAsync() => server.DisposeAsync();
}
