using System.Text.RegularExpressions;

namespace ExoInvestigate.Kql;

/// <summary>A query ExoInvestigate refused to run, with why.</summary>
public sealed class KqlRefusedException(string message) : ExoException(message);

/// <summary>The chart a query result shows as.</summary>
public static class ChartKinds
{
    public const string Time = "time";
    public const string Bar = "bar";
    public const string Pie = "pie";
    public const string Table = "table";
    public const string Number = "number";

    public static readonly IReadOnlyList<string> All = [Time, Bar, Pie, Table, Number];

    /// <summary>The chart for a KQL <c>render</c> visual, such as <c>timechart</c>; null for one ExoInvestigate does not draw.</summary>
    public static string? FromRender(string visual) => visual.ToLowerInvariant() switch
    {
        "timechart" or "linechart" or "areachart" or "stackedareachart" => Time,
        "columnchart" or "barchart" => Bar,
        "piechart" => Pie,
        "table" => Table,
        "card" => Number,
        _ => null,
    };
}

/// <summary>A KQL query made safe to send: read only, capped, without its <c>render</c>, with what it asks for.</summary>
/// <param name="Text">The query as sent, ending with the row cap.</param>
/// <param name="Chart">The chart its <c>render</c> asked for, if any.</param>
/// <param name="AgoRange">The widest <c>ago()</c> in the query, which bounds the time it reads.</param>
/// <param name="FixedDates">The <c>datetime()</c> values the query names, such as the ends of a fixed window.</param>
/// <param name="UnreadableTime">True when the query bounds time in a way its range cannot be read from, such as <c>ago(lookback)</c> or <c>now(-30d)</c>.</param>
/// <param name="Ordered">True when the query sorts its rows or takes the top ones, so its order matters.</param>
public sealed record PreparedQuery(
    string Original,
    string Text,
    string? Chart,
    TimeSpan? AgoRange,
    IReadOnlyList<DateTimeOffset> FixedDates,
    bool UnreadableTime,
    bool HasTimeFilter,
    bool Ordered,
    IReadOnlyList<string> Warnings);

/// <summary>Checks and prepares KQL before ExoInvestigate runs it.</summary>
public static partial class KqlQuery
{
    public const int DefaultRowCap = 10_000;
    public const int MaxRowCap = 50_000;

    /// <summary>
    /// The query ready to send with at most <paramref name="rowCap"/> rows and one more, so a capped result is known.
    /// Throws <see cref="KqlRefusedException"/> for an empty query or a management command.
    /// </summary>
    public static PreparedQuery Prepare(string? kql, int rowCap = DefaultRowCap)
    {
        if (string.IsNullOrWhiteSpace(kql))
        {
            throw new KqlRefusedException("The query is empty.");
        }

        var statements = Statements(WithoutComments(kql));
        if (statements.FirstOrDefault(s => s.StartsWith('.')) is { } command)
        {
            throw new KqlRefusedException(
                $"ExoInvestigate only reads, so it refused the management command {command.Split(' ', 2)[0]}. Queries that start with a dot change data stores.");
        }

        var body = kql.TrimEnd().TrimEnd(';');
        string? chart = null;
        var render = RenderPattern().Match(body);
        if (render.Success)
        {
            chart = ChartKinds.FromRender(render.Groups["visual"].Value);
            body = body[..render.Index].TrimEnd();
        }

        var warnings = new List<string>();
        var plain = WithoutComments(body);
        var agoRange = AgoPattern().Matches(plain).Select(m => Duration(m.Groups["n"].Value, m.Groups["unit"].Value)).Max(d => (TimeSpan?)d);
        var fixedDates = new List<DateTimeOffset>();
        var unreadable = AnyAgoPattern().Count(plain) > AgoPattern().Count(plain) || NowWithArgumentPattern().IsMatch(plain);
        foreach (Match date in DatetimePattern().Matches(plain))
        {
            if (DateTimeOffset.TryParse(
                    date.Groups["value"].Value.Trim().Trim('"', '\''),
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal,
                    out var value))
            {
                fixedDates.Add(value);
            }
            else
            {
                unreadable = true;
            }
        }

        var hasTimeFilter = agoRange is not null || fixedDates.Count > 0 || unreadable || TimeFilterPattern().IsMatch(plain);
        if (!hasTimeFilter)
        {
            warnings.Add("The query has no time filter, so it reads every day the store keeps.");
        }

        if (HasPattern().IsMatch(plain))
        {
            warnings.Add("The query uses has, which matches whole words only. A partial word matches nothing; use contains for that.");
        }

        var cap = Math.Clamp(rowCap, 1, MaxRowCap);
        return new PreparedQuery(kql, $"{body}\n| take {cap + 1}", chart, agoRange, fixedDates, unreadable, hasTimeFilter, OrderPattern().IsMatch(plain), warnings);
    }

    private static string WithoutComments(string kql) => CommentPattern().Replace(kql, "");

    private static IEnumerable<string> Statements(string kql) =>
        kql.Split([';', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(s => s.Length > 0);

    private static TimeSpan Duration(string number, string unit)
    {
        var value = double.Parse(number, System.Globalization.CultureInfo.InvariantCulture);
        return unit switch
        {
            "d" => TimeSpan.FromDays(value),
            "h" => TimeSpan.FromHours(value),
            "m" => TimeSpan.FromMinutes(value),
            "s" => TimeSpan.FromSeconds(value),
            _ => TimeSpan.FromMilliseconds(value),
        };
    }

    [GeneratedRegex(@"//[^\n]*")]
    private static partial Regex CommentPattern();

    [GeneratedRegex(@"\|\s*render\s+(?<visual>\w+)[^|]*$", RegexOptions.IgnoreCase)]
    private static partial Regex RenderPattern();

    [GeneratedRegex(@"ago\(\s*(?<n>\d+(?:\.\d+)?)\s*(?<unit>d|h|m|s|ms)\s*\)", RegexOptions.IgnoreCase)]
    private static partial Regex AgoPattern();

    [GeneratedRegex(@"\bago\(", RegexOptions.IgnoreCase)]
    private static partial Regex AnyAgoPattern();

    [GeneratedRegex(@"\bnow\(\s*[^)\s]", RegexOptions.IgnoreCase)]
    private static partial Regex NowWithArgumentPattern();

    [GeneratedRegex(@"\bdatetime\((?<value>[^)]*)\)", RegexOptions.IgnoreCase)]
    private static partial Regex DatetimePattern();

    [GeneratedRegex(@"\b(TimeGenerated|timestamp|OccurredAt)\b\s*(>|>=|<|<=|between)|\bdatetime\(", RegexOptions.IgnoreCase)]
    private static partial Regex TimeFilterPattern();

    [GeneratedRegex(@"\s!?has\s+['""]")]
    private static partial Regex HasPattern();

    [GeneratedRegex(@"\|\s*(order|sort)\s+by\b|\|\s*top\s+\d+", RegexOptions.IgnoreCase)]
    private static partial Regex OrderPattern();
}
