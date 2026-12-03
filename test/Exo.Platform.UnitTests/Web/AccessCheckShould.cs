using System.Net;
using Exo.Platform.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;

namespace Exo.Platform.UnitTests.Web;

public sealed class AccessCheckShould : IAsyncDisposable
{
    private const int Port = 5180;
    private readonly ServerSession session = new("exotest", "secret", ["/release"]) { Port = Port };
    private readonly WebApplication app;
    private readonly HttpClient client;

    public AccessCheckShould()
    {
        var builder = ExoWebApp.CreateBuilder(session, b => b.WebHost.UseTestServer(), Path.GetTempPath());
        app = builder.Build();
        app.UseExoBasics();
        app.MapGet("/api/data", () => "data");
        app.MapPost("/api/send", () => "sent");
        app.MapGet("/release", () => "shell");
        app.StartAsync().GetAwaiter().GetResult();
        client = app.GetTestClient();
        client.BaseAddress = new Uri($"http://127.0.0.1:{Port}");
    }

    [Fact]
    public async Task RefuseAnApiCallWithoutTheToken()
    {
        (await client.GetAsync("/api/data", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AnswerAnApiCallWithTheTokenHeader()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/data");
        request.Headers.Add(ServerSession.HeaderName, "secret");

        (await client.SendAsync(request, TestContext.Current.CancellationToken)).IsSuccessStatusCode.ShouldBeTrue();
    }

    [Fact]
    public async Task ServeThePageShellWithoutTheToken()
    {
        (await client.GetAsync("/release", TestContext.Current.CancellationToken)).IsSuccessStatusCode.ShouldBeTrue();
    }

    [Fact]
    public async Task RefuseOtherHostNames()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "http://evil.example:5180/release");

        (await client.SendAsync(request, TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task RefuseAChangeSentWithTheCookieFromAnotherPortsPage()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/send");
        request.Headers.Add("Cookie", $"{session.CookieName}=secret");
        request.Headers.Add("Origin", "http://127.0.0.1:3000");

        (await client.SendAsync(request, TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AcceptAChangeSentWithTheCookieFromItsOwnPage()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/send");
        request.Headers.Add("Cookie", $"{session.CookieName}=secret");
        request.Headers.Add("Origin", $"http://127.0.0.1:{Port}");

        (await client.SendAsync(request, TestContext.Current.CancellationToken)).IsSuccessStatusCode.ShouldBeTrue();
    }

    [Fact]
    public void NameTheCookieAfterTheToolAndPort()
    {
        session.CookieName.ShouldBe("exotest_token_5180");
    }

    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        await app.DisposeAsync();
    }
}
