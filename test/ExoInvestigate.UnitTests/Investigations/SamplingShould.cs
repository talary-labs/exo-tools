using System.Text.Json;
using ExoInvestigate.Investigations;
using ExoInvestigate.Kql;
using ExoInvestigate.UnitTests.Support;

namespace ExoInvestigate.UnitTests.Investigations;

public sealed class SamplingShould
{
    [Fact]
    public void CountTheValuesOfTheKeyColumns()
    {
        var summary = Sampling.Summarise(Fixtures.Table(Fixtures.Events), capped: false);

        summary.RowCount.ShouldBe(196);
        var roles = summary.KeyColumns.Single(k => k.Column == "AppRoleName");
        roles.Top[0].ShouldBe(new ValueCount("contoso-trade-tradelog-outbox", 78));
        summary.KeyColumns.ShouldContain(k => k.Column == "Name");
    }

    [Fact]
    public void GiveTheTimeSpan_AndTheFirstAndLastRowsByTime()
    {
        var table = Fixtures.Table(Fixtures.Events);

        var summary = Sampling.Summarise(table, capped: false);

        summary.Time!.Column.ShouldBe("TimeGenerated");
        summary.Time.First.ShouldBeLessThan(summary.Time.Last);
        KqlTable.Time(summary.FirstRow!["TimeGenerated"]).ShouldBe(summary.Time.First);
        KqlTable.Time(summary.LastRow!["TimeGenerated"]).ShouldBe(summary.Time.Last);
    }

    [Fact]
    public void ShowEveryRareEventName_NotOnlyTheCommonOnes()
    {
        var sample = Sampling.Sample(Fixtures.Table(Fixtures.Events), queryOrdered: false);

        sample.ShouldContain(row => row.Reasons.Contains("only ExpirationProcessorCompleted row"));
        sample.ShouldContain(row => row.Reasons.Contains("only contoso-crews-papers row"));
    }

    [Fact]
    public void LabelEveryRow_AndShowThemInTimeOrder()
    {
        var sample = Sampling.Sample(Fixtures.Table(Fixtures.Events), queryOrdered: false);

        sample.Count.ShouldBeLessThanOrEqualTo(Sampling.DefaultSampleSize);
        sample.ShouldAllBe(row => row.Reasons.Count > 0);
        var times = sample.Select(row => KqlTable.Time(row.Row["TimeGenerated"])!.Value).ToList();
        times.ShouldBe(times.Order().ToList());
        sample.ShouldContain(row => row.Reasons.Contains("first"));
        sample.ShouldContain(row => row.Reasons.Contains("last"));
    }

    [Fact]
    public void PickErrorsFirst()
    {
        var sample = Sampling.Sample(Fixtures.Table(Fixtures.Exceptions), queryOrdered: false);

        sample.Count(row => row.Reasons.Contains("error")).ShouldBeGreaterThanOrEqualTo(Sampling.DefaultSampleSize / 2);
    }

    [Fact]
    public void KeepTheQuerysOwnOrder_WhenItSetOne()
    {
        var table = Fixtures.Table(Fixtures.Events);

        var sample = Sampling.Sample(table, queryOrdered: true, size: 5);

        sample.Select(row => row.Index).ShouldBe([0, 1, 2, 3, 4]);
        sample[0].Reasons.ShouldBe(["row 1 in the query's order"]);
    }

    [Fact]
    public void MarkTheEdgesOfAGap_AndTheFirstRowOfANewVersion()
    {
        var table = new KqlTable(
            [new("TimeGenerated", "datetime"), new("Name", "string"), new("AppVersion", "string")],
            [
                Row("2026-10-26T10:00:00Z", "Received", "1.0.1"),
                Row("2026-10-26T10:00:20Z", "Received", "1.0.1"),
                Row("2026-10-26T10:00:40Z", "Received", "1.0.1"),
                Row("2026-10-26T10:01:00Z", "Received", "1.0.1"),
                Row("2026-10-26T10:09:00Z", "Received", "1.0.2"),
                Row("2026-10-26T10:09:20Z", "Received", "1.0.2"),
            ]);

        var sample = Sampling.Sample(table, queryOrdered: false);

        sample.Single(row => row.Index == 4).Reasons.ShouldContain("after a gap of 8 min");
        sample.Single(row => row.Index == 3).Reasons.ShouldContain("before a gap of 8 min");
        sample.Single(row => row.Index == 4).Reasons.ShouldContain("first row of version 1.0.2");
    }

    [Theory]
    [InlineData("Success", "false", true)]
    [InlineData("ResultCode", "503", true)]
    [InlineData("ResultCode", "200", false)]
    [InlineData("Name", "Message dead-lettered", true)]
    [InlineData("Name", "Handler completed", false)]
    public void KnowAnErrorRow(string column, string value, bool error)
    {
        var table = new KqlTable([new(column, "string")], [[JsonSerializer.SerializeToElement(value)]]);

        Sampling.IsError(table, table.Rows[0]).ShouldBe(error);
    }

    private static JsonElement[] Row(params string[] values) => [.. values.Select(v => JsonSerializer.SerializeToElement(v))];
}
