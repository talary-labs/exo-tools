using Microsoft.AspNetCore.Http;

namespace Exo.Platform.Web;

/// <summary>Lets through only requests for the local address, and except for the page shell only those that carry the session token.</summary>
public sealed class AccessCheckMiddleware(RequestDelegate next, ServerSession session)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;

        // Rejecting other host names stops DNS rebinding pages from reaching the server.
        if (!IsLocalHost(request.Host))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        if (session.IsToken(request.Query[ServerSession.QueryName]))
        {
            context.Response.Cookies.Append(session.CookieName, session.Token, new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Strict,
                Path = "/",
            });
            var query = QueryString.Create(request.Query.Where(pair => pair.Key != ServerSession.QueryName));
            context.Response.Redirect($"{request.PathBase}{request.Path}{query}");
            return;
        }

        // The shell holds no tool data, so a link to a page can open it before this browser has the token.
        if (IsPageShell(request))
        {
            await next(context);
            return;
        }

        var header = request.Headers[ServerSession.HeaderName].FirstOrDefault();
        if (!session.IsToken(header))
        {
            if (!session.IsToken(request.Cookies[session.CookieName]))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            // Every port on the machine counts as the same site for cookies, so a change sent with the cookie alone must
            // come from this server's own page.
            if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method) && !FromOwnPage(request))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
        }

        await next(context);
    }

    private bool IsPageShell(HttpRequest request) =>
        (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
        && session.ShellPaths.Any(path => request.Path.StartsWithSegments(path));

    private bool FromOwnPage(HttpRequest request)
    {
        if (request.Headers.Origin.FirstOrDefault() is { Length: > 0 } origin)
        {
            return Uri.TryCreate(origin, UriKind.Absolute, out var uri) && IsLocalHost(new HostString(uri.Host, uri.Port));
        }

        return string.Equals(request.Headers["Sec-Fetch-Site"].FirstOrDefault(), "same-origin", StringComparison.OrdinalIgnoreCase);
    }

    private bool IsLocalHost(HostString host) =>
        host.Port == session.Port
        && (host.Host == "127.0.0.1" || string.Equals(host.Host, "localhost", StringComparison.OrdinalIgnoreCase));
}
