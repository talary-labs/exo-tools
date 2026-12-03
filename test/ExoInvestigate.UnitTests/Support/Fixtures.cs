using System.Text.Json;
using ExoInvestigate.Kql;

namespace ExoInvestigate.UnitTests.Support;

/// <summary>Recorded Log Analytics answers from the staging workspace: event names, versions and counts, no customer data.</summary>
public static class Fixtures
{
    /// <summary>196 custom events from several services, in no order.</summary>
    public const string Events = "la-events.json";

    /// <summary>60 exceptions from several services.</summary>
    public const string Exceptions = "la-exceptions.json";

    /// <summary>Requests per 30 minutes: Succeeded and Failed.</summary>
    public const string TimeChart = "la-timechart.json";

    /// <summary>The 400 answer to a query on a column that does not exist.</summary>
    public const string Error = "la-error.json";

    public static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Kql", "Fixtures", name));

    public static KqlTable Table(string name) => KqlClient.ParseTables(Read(name));

    public static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();
}

/// <summary>Answers every query with a recorded table, and remembers what was sent.</summary>
public sealed class FakeKql : IKqlClient
{
    public KqlTable Answer { get; set; } = Fixtures.Table(Fixtures.Events);

    public Exception? Failure { get; set; }

    public List<(KqlTarget Target, PreparedQuery Query, string? Timespan)> Sent { get; } = [];

    public Task<KqlTable> RunAsync(KqlTarget target, PreparedQuery query, string? timespan, CancellationToken cancellationToken)
    {
        Sent.Add((target, query, timespan));
        return Failure is null ? Task.FromResult(Answer) : Task.FromException<KqlTable>(Failure);
    }
}
