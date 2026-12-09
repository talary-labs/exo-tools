using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using ExoCode.Git;
using ExoCode.Reviews;

namespace ExoCode.Web;

/// <summary>Builds the web app that serves the review page and its API.</summary>
public static class ReviewWebApp
{
    /// <param name="services">The process's services, which own the open reviews.</param>
    /// <param name="configureHost">Chooses the server, for example Kestrel or an in-memory test server.</param>
    /// <param name="webRootPath">The built page; defaults to <c>wwwroot</c> beside the tool.</param>
    public static WebApplication Build(
        IServiceProvider services,
        ServerSession session,
        Action<WebApplicationBuilder> configureHost,
        string? webRootPath = null)
    {
        var builder = ExoWebApp.CreateBuilder(session, configureHost, webRootPath);
        builder.Services.AddSingleton(_ => services.GetRequiredService<ReviewRegistry>());
        builder.Services.AddSingleton(_ => services.GetRequiredService<ReviewEvents>());
        builder.Services.AddSingleton(_ => services.GetRequiredService<GitReader>());
        builder.Services.AddSingleton(_ => services.GetRequiredService<ReviewContentReader>());
        builder.Services.AddSingleton(_ => services.GetRequiredService<ReviewComments>());
        builder.Services.AddSingleton(_ => services.GetRequiredService<ReviewExplanations>());
        builder.Services.AddSingleton(_ => services.GetRequiredService<FeedbackWaiter>());
        builder.Services.AddSingleton(_ => services.GetRequiredService<PullRequestSync>());
        builder.Services.AddSingleton(_ => services.GetRequiredService<IFolderOpener>());

        var app = builder.Build();
        app.UseMiddleware<AccessCheckMiddleware>();

        // Answers a request any route refused with its error response.
        app.Use(async (context, next) =>
        {
            try
            {
                await next(context);
            }
            catch (ReviewRequestException exception) when (!context.Response.HasStarted)
            {
                await ThreadApi.ErrorResult(exception).ExecuteAsync(context);
            }
        });
        app.UseStaticFiles();
        app.UseRouting();
        app.MapReviewApi();
        return app;
    }
}
