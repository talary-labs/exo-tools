using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using ExoCode.Web;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Web;

public sealed class ImageApiShould : IAsyncLifetime
{
    private const int Port = 5173;
    private const string OldSvg = "<svg xmlns=\"http://www.w3.org/2000/svg\"><rect/></svg>\n";
    private const string NewSvg = "<svg xmlns=\"http://www.w3.org/2000/svg\"><circle/></svg>\n";
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x01];

    private readonly TempFolder temp = new();
    private readonly ServiceProvider services = Services(Port);
    private readonly ServerSession session = new(ReviewSession.ToolName, "secret-token", ReviewSession.ShellPaths) { Port = Port };
    private WebApplication app = null!;
    private string reviewId = null!;

    public async ValueTask InitializeAsync()
    {
        var repo = TestRepo.Init(temp.Combine("repo"));
        repo.Write("logo.svg", OldSvg).Write("src/a.cs", "class A {}\n").Commit("initial");
        repo.Git("checkout", "--quiet", "-b", "feature");
        repo.Write("logo.svg", NewSvg);
        await File.WriteAllBytesAsync(Path.Combine(repo.Root, "icon.png"), Png, Ct);
        repo.Commit();
        reviewId = (await services.GetRequiredService<ReviewRegistry>().OpenAsync(repo.Root, null, null, Ct)).Id;

        var webRoot = temp.Combine("wwwroot");
        Directory.CreateDirectory(webRoot);
        await File.WriteAllTextAsync(Path.Combine(webRoot, "index.html"), "<!doctype html>", Ct);
        app = ReviewWebApp.Build(services, session, builder => builder.WebHost.UseTestServer(), webRoot);
        await app.StartAsync(Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await app.DisposeAsync();
        await services.DisposeAsync();
        temp.Dispose();
    }

    [Fact]
    public async Task ServeEachSideOfAnSvg_AsAnImage()
    {
        using var client = Client();

        var head = await client.GetAsync($"/api/reviews/{reviewId}/image?path=logo.svg&side=head", Ct);
        var baseSide = await client.GetStringAsync($"/api/reviews/{reviewId}/image?path=logo.svg&side=base", Ct);

        head.Content.Headers.ContentType!.MediaType.ShouldBe("image/svg+xml");
        (await head.Content.ReadAsStringAsync(Ct)).ShouldBe(NewSvg);
        baseSide.ShouldBe(OldSvg);
    }

    [Fact]
    public async Task ServeAnImage_SandboxedSoAnSvgCannotRunScripts()
    {
        using var client = Client();

        var response = await client.GetAsync($"/api/reviews/{reviewId}/image?path=logo.svg&side=head", Ct);

        response.Headers.GetValues("Content-Security-Policy").Single().ShouldContain("sandbox");
        response.Headers.GetValues("X-Content-Type-Options").Single().ShouldBe("nosniff");
    }

    [Fact]
    public async Task ServeABinaryImage_ByteForByte()
    {
        using var client = Client();

        var response = await client.GetAsync($"/api/reviews/{reviewId}/image?path=icon.png&side=head", Ct);

        response.Content.Headers.ContentType!.MediaType.ShouldBe("image/png");
        (await response.Content.ReadAsByteArrayAsync(Ct)).ShouldBe(Png);
    }

    [Theory]
    [InlineData("src/a.cs", "head")]
    [InlineData("icon.png", "base")]
    [InlineData("missing.png", "head")]
    public async Task ReturnNotFound_ForAFileThatIsNotAnImageOnThatSide(string path, string side)
    {
        using var client = Client();

        var response = await client.GetAsync($"/api/reviews/{reviewId}/image?path={path}&side={side}", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task RejectWithoutTheToken()
    {
        var client = app.GetTestClient();
        client.BaseAddress = new Uri("http://127.0.0.1:5173/");

        var response = await client.GetAsync($"/api/reviews/{reviewId}/image?path=logo.svg&side=head", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private HttpClient Client()
    {
        var client = app.GetTestClient();
        client.BaseAddress = new Uri("http://127.0.0.1:5173/");
        client.DefaultRequestHeaders.Add(ServerSession.HeaderName, session.Token);
        return client;
    }
}
