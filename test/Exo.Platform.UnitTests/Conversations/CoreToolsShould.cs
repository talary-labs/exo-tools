using Exo.Platform.Conversations;
using ModelContextProtocol;

namespace Exo.Platform.UnitTests.Conversations;

public sealed class CoreToolsShould
{
    private readonly ConversationTestKit kit = new();

    private CoreTools Tools => new(new OneSession(kit.Session), new AgentFeedback(kit.Time));

    [Fact]
    public async Task RefuseAReply_WhenTheThreadBelongsToAnotherContext()
    {
        var thread = await kit.StartAsync();

        var exception = await Should.ThrowAsync<McpException>(() => Tools.ReplyInThreadAsync(thread.Id, "Done", null, "repo-2", TestContext.Current.CancellationToken));

        exception.Message.ShouldContain("belongs to another context");
        thread.Comments.Count.ShouldBe(1);
    }

    [Fact]
    public async Task ReplyByThreadId()
    {
        var thread = await kit.StartAsync();

        var result = await Tools.ReplyInThreadAsync(thread.Id, "Done", true, "repo-1", TestContext.Current.CancellationToken);

        result.Resolved.ShouldBeTrue();
        thread.Comments[^1].Body.ShouldBe("Done");
    }

    [Fact]
    public async Task KeepTheThreadOpen_WhenTheReplyAsksSomething()
    {
        var thread = await kit.StartAsync();

        var result = await Tools.ReplyInThreadAsync(thread.Id, "Done. Should the retry also cover Prod?", true, "repo-1", TestContext.Current.CancellationToken);

        result.Resolved.ShouldBeFalse();
        result.Note.ShouldBe(ReplyText.KeptOpen);
        thread.Resolved.ShouldBeFalse();
    }

    [Fact]
    public void GiveTheSelectionWithItsContextHeader()
    {
        kit.Session.Select(new Selection("repo-1", "stage", "run/1/stage/Build", new AnchorSnapshot("Build"), DateTime.UtcNow));

        Tools.GetSelection().Header.ShouldBe(@"repo: cargo-api · path: C:\src\cargo-api · branch: main · stage: Build");
    }

    private sealed class OneSession(ExoSession session) : IExoSessions
    {
        public ExoSession? Find(string? sessionId) => sessionId is null || sessionId == session.Id ? session : null;
    }
}
