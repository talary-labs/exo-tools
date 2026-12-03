using Exo.Platform.Conversations;

namespace Exo.Platform.UnitTests.Conversations;

public sealed class ConversationShould
{
    private readonly ConversationTestKit kit = new();

    [Fact]
    public async Task StartAThreadAsADraftInItsContext()
    {
        var thread = await kit.StartAsync();

        thread.ContextId.ShouldBe("repo-1");
        thread.Comments.Single().State.ShouldBe(CommentState.Draft);
        kit.Saves.ShouldBeGreaterThan(0);
        kit.Announced.ShouldContain("threads");
    }

    [Fact]
    public async Task SendEveryDraftAsOneBatch()
    {
        var first = await kit.StartAsync();
        await kit.Conversation.AddDraftReplyAsync(first.Id, "And this?", "You", TestContext.Current.CancellationToken);

        var batch = await kit.Conversation.SendAsync(TestContext.Current.CancellationToken);

        batch.CommentIds.Count.ShouldBe(2);
        kit.State.Threads.SelectMany(t => t.Comments).ShouldAllBe(c => c.State == CommentState.Sent);
    }

    [Fact]
    public async Task RefuseToSend_WhenThereAreNoDrafts()
    {
        var exception = await Should.ThrowAsync<ConversationException>(() => kit.Conversation.SendAsync(TestContext.Current.CancellationToken));

        exception.Code.ShouldBe("no-drafts");
    }

    [Fact]
    public async Task RefuseToEditACommentThatWasSent()
    {
        var thread = await kit.StartAsync();
        await kit.Conversation.SendAsync(TestContext.Current.CancellationToken);

        var exception = await Should.ThrowAsync<ConversationException>(() =>
            kit.Conversation.EditDraftAsync(thread.Comments[0].Id, "Changed", TestContext.Current.CancellationToken));

        exception.Code.ShouldBe("not-a-draft");
    }

    [Fact]
    public async Task RemoveTheThread_WhenItsOnlyDraftIsDeleted()
    {
        var thread = await kit.StartAsync();

        await kit.Conversation.DeleteDraftAsync(thread.Comments[0].Id, TestContext.Current.CancellationToken);

        kit.State.Threads.ShouldBeEmpty();
    }

    [Fact]
    public async Task ResolveTheThread_WhenTheAgentRepliesWithResolved()
    {
        var thread = await kit.StartAsync();

        await kit.Conversation.AgentReplyAsync(thread.Id, "Fixed.", resolve: true, TestContext.Current.CancellationToken);

        thread.Resolved.ShouldBeTrue();
        thread.Comments[^1].AuthorKind.ShouldBe(AuthorKinds.Agent);
    }

    [Fact]
    public async Task ReopenAThread_WhenTheDeveloperReplies()
    {
        var thread = await kit.StartAsync();
        await kit.Conversation.SetResolvedAsync(thread.Id, true, TestContext.Current.CancellationToken);

        await kit.Conversation.AddDraftReplyAsync(thread.Id, "Not quite.", "You", TestContext.Current.CancellationToken);

        thread.Resolved.ShouldBeFalse();
    }

    [Fact]
    public async Task ShowASentCommentAsDelivered_OnceTheAgentTookIt()
    {
        await kit.StartAsync();
        await kit.Conversation.SendAsync(TestContext.Current.CancellationToken);
        (await kit.Conversation.ReadAsync(ConversationViews.Threads, TestContext.Current.CancellationToken))[0].Comments[0].Delivered.ShouldBe(false);

        await new AgentFeedback(kit.Time).WaitAsync(kit.Session, TimeSpan.FromSeconds(1), null, TestContext.Current.CancellationToken);

        (await kit.Conversation.ReadAsync(ConversationViews.Threads, TestContext.Current.CancellationToken))[0].Comments[0].Delivered.ShouldBe(true);
    }

    [Fact]
    public void StartEveryHeaderWithTheContextAndItsLocalPath()
    {
        kit.Repo.Header("stage: Deploy to Prod").ShouldBe(@"repo: cargo-api · path: C:\src\cargo-api · branch: main · stage: Deploy to Prod");
    }
}
