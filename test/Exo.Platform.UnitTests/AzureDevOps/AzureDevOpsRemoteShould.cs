using Exo.Platform.AzureDevOps;

namespace Exo.Platform.UnitTests.AzureDevOps;

public sealed class AzureDevOpsRemoteShould
{
    [Theory]
    [InlineData("https://dev.azure.com/contoso/Contoso%20Engineering/_git/Contoso.Cargo.Inspection", "contoso", "Contoso Engineering", "Contoso.Cargo.Inspection")]
    [InlineData("https://contoso@dev.azure.com/contoso/Contoso%20Engineering/_git/Contoso.Cargo.Inspection", "contoso", "Contoso Engineering", "Contoso.Cargo.Inspection")]
    [InlineData("https://DEV.AZURE.COM/contoso/Project/_git/Repo.git", "contoso", "Project", "Repo")]
    [InlineData("https://dev.azure.com/contoso/Project/_git/Repo/", "contoso", "Project", "Repo")]
    [InlineData("https://dev.azure.com/contoso/_git/Repo", "contoso", "Repo", "Repo")]
    [InlineData("https://contoso.visualstudio.com/Project/_git/Repo", "contoso", "Project", "Repo")]
    [InlineData("https://contoso.visualstudio.com/DefaultCollection/Project/_git/Repo", "contoso", "Project", "Repo")]
    [InlineData("https://user@contoso.visualstudio.com/My%20Project/_git/My%20Repo", "contoso", "My Project", "My Repo")]
    [InlineData("git@ssh.dev.azure.com:v3/contoso/Project/Repo", "contoso", "Project", "Repo")]
    [InlineData("git@ssh.dev.azure.com:v3/contoso/Contoso%20Engineering/Contoso.Cargo.Inspection", "contoso", "Contoso Engineering", "Contoso.Cargo.Inspection")]
    [InlineData("contoso@vs-ssh.visualstudio.com:v3/contoso/Project/Repo", "contoso", "Project", "Repo")]
    [InlineData("ssh://git@ssh.dev.azure.com/v3/contoso/Project/Repo", "contoso", "Project", "Repo")]
    [InlineData("  https://dev.azure.com/contoso/Project/_git/Repo\n", "contoso", "Project", "Repo")]
    public void RecogniseTheRepo_WhenTheAddressIsOnAzureDevOps(string url, string organization, string project, string repository)
    {
        // Act
        var result = AzureDevOpsRemote.Parse(url);

        // Assert
        result.ShouldBe(new AzureDevOpsRepository(organization, project, repository));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://github.com/contoso/Repo.git")]
    [InlineData("git@github.com:contoso/Repo.git")]
    [InlineData("C:/dev/Contoso.Cargo.Inspection")]
    [InlineData("/home/dev/repo.git")]
    [InlineData("https://dev.azure.com/contoso/Project/Repo")]
    [InlineData("https://dev.azure.com/contoso")]
    [InlineData("https://visualstudio.com/Project/_git/Repo")]
    [InlineData("git@ssh.dev.azure.com:v2/contoso/Project/Repo")]
    [InlineData("file:///C:/dev/repo")]
    public void ReturnNothing_WhenTheAddressIsNotOnAzureDevOps(string? url)
    {
        // Act
        var result = AzureDevOpsRemote.Parse(url);

        // Assert
        result.ShouldBeNull();
    }

    [Fact]
    public void BuildThePullRequestAddress_WithTheProjectAndRepoEscaped()
    {
        // Act
        var url = Fixtures.Inspection.PullRequestUrl(111709);

        // Assert
        url.ShouldBe("https://dev.azure.com/contoso/Contoso%20Engineering/_git/Contoso.Cargo.Inspection/pullrequest/111709");
        Fixtures.Inspection.OrganizationUrl.ShouldBe("https://dev.azure.com/contoso");
    }
}
