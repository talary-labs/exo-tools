using Exo.Platform.Conversations;
using Microsoft.Extensions.Time.Testing;

namespace Exo.Platform.UnitTests.Conversations;

internal sealed class ConversationTestKit
{
    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 10, 26, 9, 0, 0, TimeSpan.Zero));

    public ConversationState State { get; } = new();

    public List<string> Announced { get; } = [];

    public int Saves { get; private set; }

    public ExoSession Session { get; }

    public ExoContextInfo Repo { get; } = new("repo-1", "repo", "cargo-api", @"C:\src\cargo-api", [new("branch", "main")]);

    public ConversationTestKit()
    {
        Session = new ExoSession("s1", new Conversation(State, Time, () => Saves++, Announced.Add), Time);
        Session.AddContext(Repo);
    }

    public Conversation Conversation => Session.Conversation;

    public Task<ConversationThread> StartAsync(string body = "Why did this fail?") =>
        Conversation.StartThreadAsync(Repo.Id, "stage", "run/1/stage/Deploy_Prod", new AnchorSnapshot("Deploy to Prod", "CI/CD · run 7"), body, "You", default);
}
