using System.Text.Json;
using ExoInvestigate.Kql;

namespace ExoInvestigate.Investigations;

/// <summary>A stream read turned into rows, with what the read covered.</summary>
public sealed record StreamRows(KqlTable Table, IReadOnlyList<long> EventNumberGaps);

/// <summary>Turns service MCP results the agent sends into rows ExoInvestigate can show, keep and sample.</summary>
public static class McpResults
{
    private static readonly string[] NumberKeys = ["eventNumber", "number", "EventNumber", "sequenceNumber", "position"];
    private static readonly string[] TypeKeys = ["eventType", "type", "EventType", "name", "Type"];
    private static readonly string[] TimeKeys = ["occurredAt", "OccurredAt", "at", "timestamp", "Timestamp"];

    /// <summary>
    /// The events of a stream read, from a dump file or a page: a JSON array of events, or an object holding one under
    /// <c>events</c>. Each event's number, type and time are found by their usual names, the time also inside its body.
    /// </summary>
    public static StreamRows Stream(JsonElement events)
    {
        var list = events.ValueKind == JsonValueKind.Array ? events
            : events.ValueKind == JsonValueKind.Object && events.TryGetProperty("events", out var inner) && inner.ValueKind == JsonValueKind.Array ? inner
            : throw new FormatException("A stream read must be a JSON array of events, or an object with an events array.");

        var rows = new List<JsonElement[]>();
        var numbers = new List<long>();
        foreach (var item in list.EnumerateArray())
        {
            var body = Find(item, ["body", "data", "Body", "payload"]);
            var number = Find(item, NumberKeys) is { } n && KqlTable.Number(n) is { } value ? (long)value : (long?)null;
            var type = Find(item, TypeKeys) is { } t ? KqlTable.Text(t) : "";
            var at = Find(item, TimeKeys) ?? (body is { ValueKind: JsonValueKind.Object } b ? Find(b, TimeKeys) : null);
            if (number is { } known)
            {
                numbers.Add(known);
            }

            rows.Add(
            [
                number is null ? Null : JsonSerializer.SerializeToElement(number.Value),
                JsonSerializer.SerializeToElement(type),
                at is { } time ? time.Clone() : Null,
                (body ?? item).Clone(),
            ]);
        }

        var columns = new List<KqlColumn> { new("eventNumber", "long"), new("eventType", "string"), new("occurredAt", "datetime"), new("body", "dynamic") };
        return new StreamRows(new KqlTable(columns, rows), Gaps(numbers));
    }

    /// <summary>
    /// Any other MCP result as rows: an array of objects becomes one row each; an object with one array of objects
    /// becomes that array; anything else becomes one row per top-level field, so a <c>get_state</c> summary reads as
    /// a list of values quoted as the service returned them.
    /// </summary>
    public static KqlTable Table(JsonElement result)
    {
        if (result.ValueKind == JsonValueKind.Array && result.EnumerateArray().All(e => e.ValueKind == JsonValueKind.Object))
        {
            return Objects([.. result.EnumerateArray()]);
        }

        if (result.ValueKind == JsonValueKind.Object)
        {
            var arrays = result.EnumerateObject()
                .Where(p => p.Value.ValueKind == JsonValueKind.Array && p.Value.GetArrayLength() > 0 && p.Value.EnumerateArray().All(e => e.ValueKind == JsonValueKind.Object))
                .ToList();
            if (arrays.Count == 1)
            {
                return Objects([.. arrays[0].Value.EnumerateArray()]);
            }

            var source = result.TryGetProperty("summary", out var summary) && summary.ValueKind == JsonValueKind.Object ? summary : result;
            return new KqlTable(
                [new("field", "string"), new("value", "dynamic")],
                [.. source.EnumerateObject().Select(p => new[] { JsonSerializer.SerializeToElement(p.Name), p.Value.Clone() })]);
        }

        return new KqlTable([new("value", "dynamic")], [[result.Clone()]]);
    }

    /// <summary>The missing numbers between the lowest and highest event number read, up to 100 of them.</summary>
    public static IReadOnlyList<long> Gaps(IReadOnlyCollection<long> numbers)
    {
        if (numbers.Count < 2)
        {
            return [];
        }

        var present = numbers.ToHashSet();
        var gaps = new List<long>();
        for (var n = numbers.Min() + 1; n < numbers.Max() && gaps.Count < 100; n++)
        {
            if (!present.Contains(n))
            {
                gaps.Add(n);
            }
        }

        return gaps;
    }

    private static KqlTable Objects(IReadOnlyList<JsonElement> items)
    {
        var names = items.SelectMany(i => i.EnumerateObject().Select(p => p.Name)).Distinct().Take(40).ToList();
        var columns = names.Select(name => new KqlColumn(name, TypeOf(items, name))).ToList();
        var rows = items.Select(item => names.Select(name => item.TryGetProperty(name, out var value) ? value.Clone() : Null).ToArray()).ToList();
        return new KqlTable(columns, rows);
    }

    private static string TypeOf(IReadOnlyList<JsonElement> items, string name)
    {
        var values = items.Select(i => i.TryGetProperty(name, out var v) ? v : Null).Where(v => v.ValueKind != JsonValueKind.Null).Take(20).ToList();
        if (values.Count > 0 && values.All(v => v.ValueKind == JsonValueKind.String && KqlTable.Time(v) is not null && v.GetString()!.Contains('T')))
        {
            return "datetime";
        }

        if (values.Count > 0 && values.All(v => v.ValueKind == JsonValueKind.Number))
        {
            return "real";
        }

        return values.All(v => v.ValueKind == JsonValueKind.String) ? "string" : "dynamic";
    }

    private static JsonElement? Find(JsonElement item, string[] keys)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var key in keys)
        {
            if (item.TryGetProperty(key, out var value) && value.ValueKind != JsonValueKind.Null)
            {
                return value;
            }
        }

        return null;
    }

    private static readonly JsonElement Null = JsonDocument.Parse("null").RootElement.Clone();
}
