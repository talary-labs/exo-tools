namespace Exo.Platform.AzureDevOps;

/// <summary>Recognises the Azure DevOps forms of a git remote address.</summary>
public static class AzureDevOpsRemote
{
    /// <summary>The repo an <c>origin</c> address points at, or null when it is not on Azure DevOps.</summary>
    public static AzureDevOpsRepository? Parse(string? remoteUrl)
    {
        if (string.IsNullOrWhiteSpace(remoteUrl))
        {
            return null;
        }

        var url = remoteUrl.Trim();
        return TryParseScpSsh(url) ?? TryParseUri(url);
    }

    // git@ssh.dev.azure.com:v3/{org}/{project}/{repo} and {org}@vs-ssh.visualstudio.com:v3/{org}/{project}/{repo}
    private static AzureDevOpsRepository? TryParseScpSsh(string url)
    {
        if (url.Contains("://", StringComparison.Ordinal))
        {
            return null;
        }

        var colon = url.IndexOf(':');
        var at = url.IndexOf('@');
        if (colon < 0 || at < 0 || at > colon)
        {
            return null;
        }

        var host = url[(at + 1)..colon];
        return IsSshHost(host) ? FromSshPath(url[(colon + 1)..]) : null;
    }

    private static AzureDevOpsRepository? TryParseUri(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return null;
        }

        var host = uri.Host.ToLowerInvariant();
        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (uri.Scheme == "ssh")
        {
            return IsSshHost(host) ? FromSshPath(string.Join('/', segments)) : null;
        }

        if (uri.Scheme is not ("https" or "http"))
        {
            return null;
        }

        if (host == "dev.azure.com")
        {
            return segments.Length > 0 ? FromGitPath(segments[0], segments[1..]) : null;
        }

        const string legacySuffix = ".visualstudio.com";
        if (host.EndsWith(legacySuffix, StringComparison.Ordinal) && host.Length > legacySuffix.Length)
        {
            var organization = host[..^legacySuffix.Length];
            var rest = segments.Length > 0 && segments[0].Equals("DefaultCollection", StringComparison.OrdinalIgnoreCase)
                ? segments[1..]
                : segments;
            return FromGitPath(organization, rest);
        }

        return null;
    }

    private static bool IsSshHost(string host) =>
        host.Equals("ssh.dev.azure.com", StringComparison.OrdinalIgnoreCase)
        || host.Equals("vs-ssh.visualstudio.com", StringComparison.OrdinalIgnoreCase);

    // v3/{org}/{project}/{repo}
    private static AzureDevOpsRepository? FromSshPath(string path)
    {
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments is ["v3", var organization, var project, var repository]
            ? Create(organization, project, repository)
            : null;
    }

    // [{project}/]_git/{repo}; a repo without a project segment lives in the project of the same name.
    private static AzureDevOpsRepository? FromGitPath(string organization, string[] segments) => segments switch
    {
        [var project, "_git", var repository] => Create(organization, project, repository),
        ["_git", var repository] => Create(organization, repository, repository),
        _ => null,
    };

    private static AzureDevOpsRepository? Create(string organization, string project, string repository)
    {
        organization = Uri.UnescapeDataString(organization);
        project = Uri.UnescapeDataString(project);
        repository = Uri.UnescapeDataString(repository);
        if (repository.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
        {
            repository = repository[..^4];
        }

        return organization.Length > 0 && project.Length > 0 && repository.Length > 0
            ? new AzureDevOpsRepository(organization, project, repository)
            : null;
    }
}
