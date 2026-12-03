using ExoCode.Git;

namespace ExoCode.UnitTests.Git;

public sealed class RepoWebUrlShould
{
    [Theory]
    [InlineData("https://contoso@dev.azure.com/contoso/Contoso%20Engineering/_git/Contoso.Team",
        "https://dev.azure.com/contoso/Contoso%20Engineering/_git/Contoso.Team")]
    [InlineData("git@ssh.dev.azure.com:v3/contoso/Project/repo", "https://dev.azure.com/contoso/Project/_git/repo")]
    [InlineData("https://github.com/marctalary/LightBDD.git", "https://github.com/marctalary/LightBDD")]
    [InlineData("git@github.com:marctalary/LightBDD.git", "https://github.com/marctalary/LightBDD")]
    [InlineData("ssh://git@gitlab.com/group/repo.git", "https://gitlab.com/group/repo")]
    [InlineData("https://user:secret@example.com/team/repo.git", "https://example.com/team/repo")]
    public void NameTheRepoWebPage_ForAWebRemote(string remote, string expected) =>
        RepoWebUrl.From(remote).ShouldBe(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("C:/repos/upstream.git")]
    [InlineData("file:///C:/repos/upstream.git")]
    [InlineData("../upstream")]
    public void ReturnNull_ForARemoteWithNoWebPage(string? remote) =>
        RepoWebUrl.From(remote).ShouldBeNull();
}
