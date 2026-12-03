using ExoInvestigate.Kql;

namespace ExoInvestigate.UnitTests.Kql;

public sealed class KqlQueryShould
{
    [Theory]
    [InlineData(".drop table AppEvents")]
    [InlineData("  .show tables")]
    [InlineData("// look first\n.set-or-append T <| AppEvents")]
    [InlineData("let x = 1;\n.drop table T")]
    public void RefuseAManagementCommand(string kql)
    {
        var refused = Should.Throw<KqlRefusedException>(() => KqlQuery.Prepare(kql));

        refused.Message.ShouldContain("only reads");
    }

    [Fact]
    public void RefuseAnEmptyQuery() =>
        Should.Throw<KqlRefusedException>(() => KqlQuery.Prepare("  ")).Message.ShouldBe("The query is empty.");

    [Fact]
    public void CapTheRows_AskingForOneMoreSoACappedResultIsKnown()
    {
        var prepared = KqlQuery.Prepare("AppEvents | where TimeGenerated > ago(1h)", rowCap: 500);

        prepared.Text.ShouldEndWith("| take 501");
    }

    [Fact]
    public void ReadTheChartFromRender_AndLeaveRenderOutOfTheQuery()
    {
        var prepared = KqlQuery.Prepare("AppRequests | where TimeGenerated > ago(1d) | summarize count() by bin(TimeGenerated, 1h) | render timechart");

        prepared.Chart.ShouldBe(ChartKinds.Time);
        prepared.Text.ShouldNotContain("render");
    }

    [Fact]
    public void FindTheWidestAgo()
    {
        var prepared = KqlQuery.Prepare("let a = AppEvents | where TimeGenerated > ago(24h); AppTraces | where TimeGenerated > ago(7d)");

        prepared.AgoRange.ShouldBe(TimeSpan.FromDays(7));
        prepared.HasTimeFilter.ShouldBeTrue();
    }

    [Fact]
    public void WarnWhenTheQueryHasNoTimeFilter() =>
        KqlQuery.Prepare("AppEvents | where Name == 'X'").Warnings.ShouldContain(w => w.Contains("no time filter"));

    [Fact]
    public void TakeAFixedWindowAsATimeFilter()
    {
        var prepared = KqlQuery.Prepare("AppEvents | where TimeGenerated >= datetime(2026-03-18T10:00:00Z)");

        prepared.HasTimeFilter.ShouldBeTrue();
        prepared.AgoRange.ShouldBeNull();
    }

    [Fact]
    public void WarnThatHasMatchesWholeWordsOnly() =>
        KqlQuery.Prepare("AppEvents | where TimeGenerated > ago(1h) | where Name has 'Supersed'").Warnings.ShouldContain(w => w.Contains("contains"));

    [Theory]
    [InlineData("AppEvents | where TimeGenerated > ago(1h) | order by TimeGenerated asc", true)]
    [InlineData("AppEvents | where TimeGenerated > ago(1h) | top 10 by DurationMs", true)]
    [InlineData("AppEvents | where TimeGenerated > ago(1h)", false)]
    public void KnowWhenTheQuerySetsItsOwnOrder(string kql, bool ordered) =>
        KqlQuery.Prepare(kql).Ordered.ShouldBe(ordered);
}
