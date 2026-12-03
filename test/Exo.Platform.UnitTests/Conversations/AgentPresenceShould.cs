using Exo.Platform.Conversations;
using Microsoft.Extensions.Time.Testing;

namespace Exo.Platform.UnitTests.Conversations;

public sealed class AgentPresenceShould
{
    private readonly FakeTimeProvider time = new();
    private readonly AgentPresence presence;
    private int changes;

    public AgentPresenceShould() => presence = new AgentPresence(time, () => changes++);

    [Fact]
    public void SayWaiting_WhileTheAgentIsInAVisit()
    {
        using var visit = presence.Enter();

        presence.Waiting.ShouldBeTrue();
        changes.ShouldBe(1);
    }

    [Fact]
    public void StayWaiting_ForTheGraceAfterACheckEnds()
    {
        presence.Enter().Dispose();
        time.Advance(AgentPresence.Grace - TimeSpan.FromSeconds(1));

        presence.Waiting.ShouldBeTrue();
    }

    [Fact]
    public void StopWaiting_OnceTheGraceHasPassed()
    {
        presence.Enter().Dispose();
        time.Advance(AgentPresence.Grace);

        presence.Waiting.ShouldBeFalse();
        changes.ShouldBe(2);
    }

    [Fact]
    public void NotFlicker_WhenTheWatcherChecksAgainInsideTheGrace()
    {
        presence.Enter().Dispose();
        time.Advance(TimeSpan.FromSeconds(1));
        using var next = presence.Enter();
        time.Advance(AgentPresence.Grace);

        presence.Waiting.ShouldBeTrue();
        changes.ShouldBe(1);
    }

    [Fact]
    public void StopWaitingAtOnce_WhenTheAgentTookWork()
    {
        using (var visit = presence.Enter())
        {
            visit.TookWork();
        }

        presence.Waiting.ShouldBeFalse();
        changes.ShouldBe(2);
    }

    [Fact]
    public void KeepWaiting_WhileAnotherVisitGoesOn()
    {
        using var watcher = presence.Enter();
        using (var wait = presence.Enter())
        {
            wait.TookWork();
        }

        presence.Waiting.ShouldBeTrue();
    }
}
