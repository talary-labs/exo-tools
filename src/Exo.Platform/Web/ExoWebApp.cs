using System.Text.Json;
using System.Text.Json.Serialization;
using Exo.Platform.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Exo.Platform.Web;

/// <summary>The parts every tool's web app shares: stderr logging, camelCase enums, the access check and the page fallback.</summary>
public static class ExoWebApp
{
    /// <param name="configureHost">Chooses the server, for example Kestrel or an in-memory test server.</param>
    /// <param name="webRootPath">The built page; defaults to <c>wwwroot</c> beside the tool.</param>
    public static WebApplicationBuilder CreateBuilder(ServerSession session, Action<WebApplicationBuilder> configureHost, string? webRootPath = null)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            ContentRootPath = AppContext.BaseDirectory,
            WebRootPath = webRootPath ?? Path.Combine(AppContext.BaseDirectory, "wwwroot"),
        });

        builder.Logging.AddStandardErrorLogging();
        builder.Services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
        builder.Services.AddSingleton(session);
        configureHost(builder);
        return builder;
    }

    /// <summary>Adds the access check and static files; call before mapping the tool's routes.</summary>
    public static WebApplication UseExoBasics(this WebApplication app)
    {
        app.UseMiddleware<AccessCheckMiddleware>();
        app.UseStaticFiles();
        app.UseRouting();
        return app;
    }

    /// <summary>
    /// Serves the page's <c>index.html</c> for every path that is not an API route or a file, and <c>/api/version</c>,
    /// which the page asks for its update notice.
    /// </summary>
    public static Microsoft.AspNetCore.Routing.IEndpointRouteBuilder MapPageFallback(this Microsoft.AspNetCore.Routing.IEndpointRouteBuilder app)
    {
        app.MapGet("/api/version", () => Results.Ok(ToolUpdates.Check()));
        app.MapFallback("{*path:nonfile}", ServeIndexAsync);
        return app;
    }

    public static async Task ServeIndexAsync(HttpContext context, IWebHostEnvironment environment)
    {
        var index = environment.WebRootFileProvider.GetFileInfo("index.html");
        if (context.Request.Path.StartsWithSegments("/api") || !index.Exists)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        context.Response.ContentType = "text/html; charset=utf-8";
        context.Response.Headers.CacheControl = "no-cache";
        await context.Response.SendFileAsync(index, context.RequestAborted);
    }
}
