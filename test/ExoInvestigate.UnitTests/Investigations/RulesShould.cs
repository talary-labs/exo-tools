using System.Text.Json;
using ExoInvestigate.Investigations;
using ExoInvestigate.Kql;
using ExoInvestigate.UnitTests.Support;

namespace ExoInvestigate.UnitTests.Investigations;

/// <summary>The investigation skill's rules: denominators, redaction, stream completeness and quoting service results.</summary>
public sealed class RulesShould
{
    [Fact]
    public void AcceptAFailureChart_WithSuccessesBesideTheFailures() =>
        Checks.Denominator(Fixtures.Table(Fixtures.TimeChart), ChartKinds.Time).ShouldBeNull();

    [Fact]
    public void FlagAFailureCount_WithoutItsDenominator()
    {
        var table = Fixtures.Table(Fixtures.TimeChart);
        var failuresOnly = new KqlTable([table.Columns[0], table.Columns[2]], [.. table.Rows.Select(r => new[] { r[0], r[2] })]);

        Checks.Denominator(failuresOnly, ChartKinds.Time).ShouldBe(Checks.NoDenominator);
    }

    [Fact]
    public void FlagFailuresSplitByName_WhenNoSeriesCountsAttempts()
    {
        var table = new KqlTable(
            [new("day", "string"), new("Name", "string"), new("n", "long")],
            [
                [Json("\"2026-10-25\""), Json("\"CustomsCallbackFailed\""), Json("4")],
                [Json("\"2026-10-25\""), Json("\"CustomsCallbackDeadLettered\""), Json("1")],
            ]);

        Checks.Denominator(new KqlTable([table.Columns[1], table.Columns[2]], [.. table.Rows.Select(r => new[] { r[1], r[2] })]), ChartKinds.Bar)
            .ShouldBe(Checks.NoDenominator);
    }

    [Theory]
    [InlineData("call +44 7700 900123 now", "call [redacted] now")]
    [InlineData("ID 4920731508362 matched", "ID [redacted] matched")]
    [InlineData("mail jane.doe@example.com", "mail [redacted]")]
    [InlineData("stream 019cd7fe-cdaa-73d7-af1e-2169d0b223f0 at 2026-10-26 10:02", "stream 019cd7fe-cdaa-73d7-af1e-2169d0b223f0 at 2026-10-26 10:02")]
    [InlineData("run 20261023.4 and event #41", "run 20261023.4 and event #41")]
    [InlineData("ID number 12345678.", "ID number [redacted].")]
    [InlineData("card 4111 1111 1111 1111", "card [redacted]")]
    [InlineData("50000 rows from 1.0.1998.0", "50000 rows from 1.0.1998.0")]
    public void RedactCustomerData_ButNotIdsDatesOrRunNumbers(string text, string redacted) =>
        Redaction.Redact(text).Text.ShouldBe(redacted);

    [Fact]
    public void FindTheMissingEventNumbersOfAStreamRead()
    {
        var read = McpResults.Stream(Json("""
            [
              {"eventNumber": 1, "eventType": "CargoBookingStarted", "body": {"OccurredAt": "2026-10-26T10:00:00Z"}},
              {"eventNumber": 2, "eventType": "DockingFeeRequested", "body": {"OccurredAt": "2026-10-26T10:05:00Z"}},
              {"eventNumber": 5, "eventType": "AccountClosed", "body": {"OccurredAt": "2026-10-26T11:12:40Z"}}
            ]
            """));

        read.EventNumberGaps.ShouldBe([3, 4]);
        read.Table.Rows.Count.ShouldBe(3);
        KqlTable.Time(read.Table.Rows[2][2]).ShouldBe(DateTimeOffset.Parse("2026-10-26T11:12:40Z"));
    }

    [Fact]
    public void QuoteAStateSummaryAsTheServiceReturnedIt()
    {
        var table = McpResults.Table(Json("""{"recordFound": true, "summary": {"status": "Closed", "outstandingBalance": 1234.5, "phone": "[redacted]"}, "state": {}}"""));

        table.Columns.Select(c => c.Name).ShouldBe(["field", "value"]);
        table.Rows.Select(r => KqlTable.Text(r[0])).ShouldBe(["status", "outstandingBalance", "phone"]);
        KqlTable.Text(table.Rows[1][1]).ShouldBe("1234.5");
    }

    private static JsonElement Json(string json) => Fixtures.Json(json);
}
