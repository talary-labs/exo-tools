using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

namespace Exo.Platform.Web;

/// <summary>Runs a tool's web server on a random loopback port, started on first use, for the rest of the process.</summary>
/// <param name="build">Builds the tool's web app for the session, given how to choose the server.</param>
public sealed class LocalWebServer(ServerSession session, Func<ServerSession, Action<WebApplicationBuilder>, WebApplication> build)
    : IAsyncDisposable
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private WebApplication? app;

    public ServerSession Session => session;

    public int Port => session.Port;

    public string Token => session.Token;

    public async Task EnsureStartedAsync(CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (app is not null)
            {
                return;
            }

            var started = build(session, builder =>
                builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, 0)));
            await started.StartAsync(cancellationToken);

            var address = started.Services.GetRequiredService<IServer>().Features
                .Get<IServerAddressesFeature>()!.Addresses.First();
            session.Port = new Uri(address).Port;
            app = started;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>The page address of <paramref name="path"/>, carrying the token so the browser can sign in.</summary>
    public Uri PageUrl(string path) =>
        session.Port == 0
            ? throw new InvalidOperationException("The web server has not started.")
            : new Uri($"http://127.0.0.1:{session.Port}/{path.TrimStart('/')}?{ServerSession.QueryName}={session.Token}");

    public async ValueTask DisposeAsync()
    {
        if (app is not null)
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }

        gate.Dispose();
    }
}
