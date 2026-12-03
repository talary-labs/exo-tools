using ExoInvestigate.Investigations;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace ExoInvestigate.Web;

/// <summary>Builds and runs the ExoInvestigate page and its API on a random loopback port, started on first use.</summary>
public sealed class InsightsServer(IServiceProvider services) : IAsyncDisposable
{
    public const string ToolName = "exoinvestigate";

    /// <summary>The page shell lives under <c>/investigate</c> and holds no data, so it opens without the token.</summary>
    public static readonly IReadOnlyList<string> ShellPaths = ["/investigate"];

    private readonly LocalWebServer server = new(
        new ServerSession(ToolName, ShellPaths),
        (session, configureHost) => Build(services, session, configureHost));

    public Task EnsureStartedAsync(CancellationToken cancellationToken) => server.EnsureStartedAsync(cancellationToken);

    public int Port => server.Port;

    public string Token => server.Token;

    /// <summary>The page address, opening an investigation when given.</summary>
    public Uri PageUrl(string? investigationId = null) =>
        new(server.PageUrl("investigate") + (investigationId is null ? "" : $"&investigation={investigationId}"));

    public static WebApplication Build(IServiceProvider services, ServerSession session, Action<WebApplicationBuilder> configureHost, string? webRootPath = null)
    {
        var builder = ExoWebApp.CreateBuilder(session, configureHost, webRootPath);
        builder.Services.AddSingleton(_ => services.GetRequiredService<InsightsEvents>());
        builder.Services.AddSingleton(_ => services.GetRequiredService<Exo.Platform.Conversations.AgentFeedback>());
        builder.Services.AddSingleton(_ => services.GetRequiredService<TimeProvider>());
        var app = builder.Build();
        app.UseExoBasics();
        app.MapInsightsApi(services.GetRequiredService<InsightsSession>());
        return app;
    }

    /// <summary>True when a page of the session is open, so a tool does not open a second browser tab.</summary>
    public bool HasPageOpen(string sessionId) => services.GetRequiredService<InsightsEvents>().SubscriberCount(sessionId) > 0;

    public ValueTask DisposeAsync() => server.DisposeAsync();
}
