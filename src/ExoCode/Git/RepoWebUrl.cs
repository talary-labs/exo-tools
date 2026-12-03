using ExoCode.AzureDevOps;

namespace ExoCode.Git;

/// <summary>Turns a git remote address into the address of the repo's web page.</summary>
public static class RepoWebUrl
{
    /// <summary>The repo's web page, or null when the remote is not a web host ExoCode can name, such as a folder.</summary>
    public static string? From(string? remoteUrl)
    {
        if (string.IsNullOrWhiteSpace(remoteUrl))
        {
            return null;
        }

        var url = remoteUrl.Trim();
        if (AzureDevOpsRemote.Parse(url) is { } azureDevOps)
        {
            return azureDevOps.WebUrl;
        }

        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return uri.Scheme is "https" or "http" or "ssh" or "git" && uri.Host.Length > 0
                ? Web(uri.Host, uri.AbsolutePath)
                : null;
        }

        // user@host:owner/repo, the scp form of an ssh address.
        var colon = url.IndexOf(':');
        var at = url.IndexOf('@');
        return colon > 0 && at >= 0 && at < colon ? Web(url[(at + 1)..colon], url[(colon + 1)..]) : null;
    }

    private static string? Web(string host, string path)
    {
        path = path.Trim('/');
        if (path.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
        {
            path = path[..^4];
        }

        return path.Length > 0 ? $"https://{host}/{path}" : null;
    }
}
