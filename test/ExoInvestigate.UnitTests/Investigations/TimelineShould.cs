using ExoInvestigate.Investigations;

namespace ExoInvestigate.UnitTests.Investigations;

public sealed class TimelineShould
{
    [Theory]
    [InlineData("Contoso.Fleet.DockSettings.AsbSubscriber", true)]
    [InlineData("contoso-fleet-docksettings-subscriber", true)]
    [InlineData("contoso-trade-tradelog-outbox", false)]
    public void KnowTheRolesOfTheServiceUnderInvestigation(string role, bool same) =>
        Timeline.SameService(role, "Contoso.Fleet.DockSettings").ShouldBe(same);

    [Fact]
    public void GiveEachDeployItsOwnId_WhenOneVersionReachesTwoRoles()
    {
        var table = new ExoInvestigate.Kql.KqlTable(
            [new("TimeGenerated", "datetime"), new("AppRoleName", "string"), new("AppVersion", "string")],
            [
                Row("2026-10-26T10:00:00Z", "contoso-a", "1.0.1"), Row("2026-10-26T11:00:00Z", "contoso-a", "1.0.2"),
                Row("2026-10-26T10:00:00Z", "contoso-b", "1.0.1"), Row("2026-10-26T11:30:00Z", "contoso-b", "1.0.2"),
            ]);
        var evidence = new EvidenceRecord { Id = "e1", Kind = EvidenceKinds.Kql, Title = "Versions", Route = "logAnalytics", Environment = "stg", Query = "", Status = EvidenceStatuses.Done };

        var deploys = Timeline.Deploys(evidence, table, 0).ToList();

        deploys.Count.ShouldBe(2);
        deploys.Select(d => d.Id).Distinct().Count().ShouldBe(2);
    }

    private static System.Text.Json.JsonElement[] Row(params string[] values) => [.. values.Select(v => System.Text.Json.JsonSerializer.SerializeToElement(v))];

    [Fact]
    public void KnowNoRoleWhenNoServiceIsNamed() =>
        Timeline.SameService("contoso-trade-tradelog-outbox", null).ShouldBeFalse();
}
