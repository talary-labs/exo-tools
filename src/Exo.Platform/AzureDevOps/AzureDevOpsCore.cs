namespace Exo.Platform.AzureDevOps;

/// <summary>How far a tool's reads from Azure DevOps got.</summary>
public enum AzureDevOpsState
{
    Ok,
    NotAzureDevOps,
    AzMissing,
    ExtensionMissing,
    NotLoggedIn,

    /// <summary>The branch has no active pull request; used by tools that read a branch's pull request.</summary>
    NoPullRequest,
    Error,
}

public static class AzureDevOpsStates
{
    /// <summary>The state as the HTTP and MCP contracts spell it, for example <c>not-logged-in</c>.</summary>
    public static string ToContractValue(this AzureDevOpsState state) => state switch
    {
        AzureDevOpsState.Ok => "ok",
        AzureDevOpsState.NotAzureDevOps => "not-azure-devops",
        AzureDevOpsState.AzMissing => "az-missing",
        AzureDevOpsState.ExtensionMissing => "extension-missing",
        AzureDevOpsState.NotLoggedIn => "not-logged-in",
        AzureDevOpsState.NoPullRequest => "no-pull-request",
        _ => "error",
    };
}

/// <summary>An Azure DevOps Git repo, as named in az arguments (project and repo unescaped).</summary>
public sealed record AzureDevOpsRepository(string Organization, string Project, string Repository)
{
    public string OrganizationUrl => $"https://dev.azure.com/{Uri.EscapeDataString(Organization)}";

    /// <summary>The web address of the project.</summary>
    public string ProjectUrl => $"{OrganizationUrl}/{Uri.EscapeDataString(Project)}";

    /// <summary>The web address of the repo.</summary>
    public string WebUrl => $"{ProjectUrl}/_git/{Uri.EscapeDataString(Repository)}";

    /// <summary>The web address of a pull request in this repo.</summary>
    public string PullRequestUrl(int pullRequestId) => $"{WebUrl}/pullrequest/{pullRequestId}";
}

/// <summary>An Azure DevOps read that did not give an answer, classified into the state it leaves the reads in.</summary>
public sealed class AzureDevOpsException(AzureDevOpsState state, string message) : ExoException(message)
{
    public AzureDevOpsState State { get; } = state;
}
