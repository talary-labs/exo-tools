using System.Text.Json;
using System.Text.RegularExpressions;
using ExoInvestigate.Kql;

namespace ExoInvestigate.Investigations;

public sealed record ValueCount(string Value, int Count);

/// <param name="Distinct">How many distinct values the column holds; <see cref="Top"/> lists the commonest.</param>
public sealed record KeyColumn(string Column, int Distinct, IReadOnlyList<ValueCount> Top);

public sealed record TimeRangeView(string Column, DateTimeOffset First, DateTimeOffset Last);

/// <param name="Index">The row's place in the saved result, from 0, so more rows around it can be asked for.</param>
/// <param name="Reasons">Why the row was picked, such as <c>error</c> or <c>after a gap of 8 min</c>.</param>
public sealed record SampleRow(int Index, IReadOnlyList<string> Reasons, IReadOnlyDictionary<string, JsonElement> Row);

/// <summary>What a result holds, for an agent that does not get every row.</summary>
public sealed record ResultSummary(
    int RowCount,
    bool Capped,
    IReadOnlyList<string> Columns,
    TimeRangeView? Time,
    IReadOnlyList<KeyColumn> KeyColumns,
    IReadOnlyDictionary<string, JsonElement>? FirstRow,
    IReadOnlyDictionary<string, JsonElement>? LastRow);

/// <summary>Summarises a large result and picks the rows the agent reads first, with care rather than at random.</summary>
public static partial class Sampling
{
    public const int DefaultSampleSize = 20;

    public const string SampleNote =
        "The sample rows are chosen, not random: errors, one row of each key value, the first and last, the edges of gaps and bursts, and new versions. " +
        "Never read frequencies from them; use the counts in keyColumns and rowCount.";

    private static readonly string[] KeyNames =
    [
        "Name", "ResultCode", "AppRoleName", "cloud_RoleName", "Type", "itemType", "SeverityLevel", "Success", "AppVersion",
        "application_Version", "ExceptionType", "ProblemId", "OperationName", "operation_Name", "Target", "type", "eventType",
    ];

    private static readonly string[] VersionNames = ["AppVersion", "application_Version"];

    public static ResultSummary Summarise(KqlTable table, bool capped)
    {
        var timeColumn = table.TimeColumn();
        TimeRangeView? time = null;
        if (timeColumn >= 0)
        {
            var times = table.Rows.Select(r => KqlTable.Time(r[timeColumn])).OfType<DateTimeOffset>().ToList();
            if (times.Count > 0)
            {
                time = new TimeRangeView(table.Columns[timeColumn].Name, times.Min(), times.Max());
            }
        }

        var ordered = OrderedByTime(table, timeColumn);
        return new ResultSummary(
            table.Rows.Count,
            capped,
            [.. table.Columns.Select(c => c.Name)],
            time,
            [.. KeyColumns(table).Select(i => KeyColumnOf(table, i))],
            ordered.Count > 0 ? table.Named(table.Rows[ordered[0]]) : null,
            ordered.Count > 0 ? table.Named(table.Rows[ordered[^1]]) : null);
    }

    /// <summary>
    /// Up to <paramref name="size"/> rows, labelled with why each was picked and shown in time order. When the query set
    /// its own order, its first rows are the sample.
    /// </summary>
    public static IReadOnlyList<SampleRow> Sample(KqlTable table, bool queryOrdered, int size = DefaultSampleSize)
    {
        if (table.Rows.Count == 0 || size <= 0)
        {
            return [];
        }

        if (queryOrdered)
        {
            return [.. table.Rows.Take(size).Select((row, i) => new SampleRow(i, [$"row {i + 1} in the query's order"], table.Named(row)))];
        }

        var picked = new Dictionary<int, List<string>>();
        void Pick(int index, string reason)
        {
            if (!picked.TryGetValue(index, out var reasons))
            {
                if (picked.Count >= size)
                {
                    return;
                }

                picked[index] = reasons = [];
            }

            if (!reasons.Contains(reason))
            {
                reasons.Add(reason);
            }
        }

        var timeColumn = table.TimeColumn();
        var byTime = OrderedByTime(table, timeColumn);

        // 1. Errors and failures: the issue is usually in a rare row. Up to half the sample, so other rules still show.
        var errors = byTime.Where(i => IsError(table, table.Rows[i])).ToList();
        foreach (var index in Spread(errors, Math.Max(1, size / 2)))
        {
            Pick(index, errors.Count == 1 ? "the only error" : "error");
        }

        // 2. One row of each distinct value in the key columns, rare values first.
        foreach (var column in KeyColumns(table))
        {
            var groups = byTime.GroupBy(i => KqlTable.Text(table.Rows[i][column])).OrderBy(g => g.Count()).ToList();
            if (groups.Count <= 1)
            {
                continue;
            }

            foreach (var group in groups)
            {
                var value = group.Key.Length == 0 ? "(empty)" : Shorten(group.Key);
                Pick(group.First(), group.Count() == 1 ? $"only {value} row" : $"first {value} row");
            }
        }

        // 3. Where the story starts and ends.
        if (byTime.Count > 0)
        {
            Pick(byTime[0], "first");
            Pick(byTime[^1], "last");
        }

        if (timeColumn >= 0)
        {
            // 4. The edges of the largest time gaps, and the start of bursts.
            foreach (var (before, after, gap) in Gaps(table, byTime, timeColumn))
            {
                Pick(after, $"after a gap of {Format(gap)}");
                Pick(before, $"before a gap of {Format(gap)}");
            }

            foreach (var (start, count) in Bursts(table, byTime, timeColumn))
            {
                Pick(start, $"start of a burst of {count} rows in a minute");
            }

            // 5. The first row of each new version, which is where a deploy shows.
            if (VersionNames.Select(table.IndexOf).FirstOrDefault(i => i >= 0, -1) is >= 0 and var version)
            {
                foreach (var first in byTime.GroupBy(i => KqlTable.Text(table.Rows[i][version])).Select(g => g.First()).Skip(1))
                {
                    Pick(first, $"first row of version {KqlTable.Text(table.Rows[first][version])}");
                }
            }
        }

        var order = byTime.Select((row, place) => (row, place)).ToDictionary(x => x.row, x => x.place);
        return
        [
            .. picked.OrderBy(p => order.GetValueOrDefault(p.Key, p.Key))
                .Select(p => new SampleRow(p.Key, p.Value, table.Named(table.Rows[p.Key]))),
        ];
    }

    /// <summary>True when a row reports a failure: an exception, a failed call, a dead letter, an error status or high severity.</summary>
    public static bool IsError(KqlTable table, JsonElement[] row)
    {
        for (var i = 0; i < table.Columns.Count && i < row.Length; i++)
        {
            var name = table.Columns[i].Name;
            var text = KqlTable.Text(row[i]);
            if (text.Length == 0)
            {
                continue;
            }

            if (name.Equals("Success", StringComparison.OrdinalIgnoreCase) && text.Equals("false", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (name.Equals("ResultCode", StringComparison.OrdinalIgnoreCase) && int.TryParse(text, out var code) && code >= 400)
            {
                return true;
            }

            if (name.Equals("SeverityLevel", StringComparison.OrdinalIgnoreCase) && KqlTable.Number(row[i]) >= 3)
            {
                return true;
            }

            if (name is "ExceptionType" or "problemId" or "ProblemId" or "outerType")
            {
                return true;
            }

            if (name is "Name" or "name" or "Message" or "message" or "eventType" or "type" && ErrorWords().IsMatch(text))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Row indexes sorted by time, or in the result's order when it has no time column.</summary>
    public static List<int> OrderedByTime(KqlTable table, int timeColumn)
    {
        var indexes = Enumerable.Range(0, table.Rows.Count);
        return timeColumn < 0
            ? [.. indexes]
            : [.. indexes.OrderBy(i => KqlTable.Time(table.Rows[i][timeColumn]) ?? DateTimeOffset.MaxValue).ThenBy(i => i)];
    }

    /// <summary>The columns worth counting: the usual key columns, and short text columns with few distinct values.</summary>
    private static IEnumerable<int> KeyColumns(KqlTable table)
    {
        var timeColumn = table.TimeColumn();
        for (var i = 0; i < table.Columns.Count; i++)
        {
            if (i == timeColumn)
            {
                continue;
            }

            var column = table.Columns[i];
            if (KeyNames.Contains(column.Name, StringComparer.OrdinalIgnoreCase))
            {
                yield return i;
                continue;
            }

            if (!column.Type.Equals("string", StringComparison.OrdinalIgnoreCase) || table.Rows.Count < 2)
            {
                continue;
            }

            var values = table.Rows.Select(r => KqlTable.Text(r[i])).ToList();
            var distinct = values.Distinct().Count();
            if (distinct is > 1 and <= 12 && values.All(v => v.Length <= 80) && !values.Any(v => Guid.TryParse(v, out _)))
            {
                yield return i;
            }
        }
    }

    private static KeyColumn KeyColumnOf(KqlTable table, int column)
    {
        var groups = table.Rows.GroupBy(r => KqlTable.Text(r[column])).OrderByDescending(g => g.Count()).ToList();
        return new KeyColumn(table.Columns[column].Name, groups.Count, [.. groups.Take(15).Select(g => new ValueCount(g.Key, g.Count()))]);
    }

    private static IEnumerable<(int Before, int After, TimeSpan Gap)> Gaps(KqlTable table, List<int> byTime, int timeColumn)
    {
        var times = byTime.Select(i => (Index: i, Time: KqlTable.Time(table.Rows[i][timeColumn]))).Where(x => x.Time is not null).ToList();
        if (times.Count < 3)
        {
            return [];
        }

        var deltas = times.Zip(times.Skip(1), (a, b) => (a.Index, After: b.Index, Gap: b.Time!.Value - a.Time!.Value)).ToList();
        var median = deltas.Select(d => d.Gap).Order().ElementAt(deltas.Count / 2);
        var threshold = TimeSpan.FromTicks(Math.Max(median.Ticks * 5, TimeSpan.FromMinutes(1).Ticks));
        return deltas.Where(d => d.Gap > threshold).OrderByDescending(d => d.Gap).Take(3).Select(d => (d.Index, d.After, d.Gap));
    }

    private static IEnumerable<(int Start, int Count)> Bursts(KqlTable table, List<int> byTime, int timeColumn)
    {
        var minutes = byTime
            .Select(i => (Index: i, Time: KqlTable.Time(table.Rows[i][timeColumn])))
            .Where(x => x.Time is not null)
            .GroupBy(x => x.Time!.Value.UtcTicks / TimeSpan.TicksPerMinute)
            .Select(g => (Start: g.First().Index, Count: g.Count()))
            .ToList();
        if (minutes.Count < 3)
        {
            return [];
        }

        var median = minutes.Select(m => m.Count).Order().ElementAt(minutes.Count / 2);
        return minutes.Where(m => m.Count >= Math.Max(median * 5, 10)).OrderByDescending(m => m.Count).Take(3);
    }

    /// <summary>Up to <paramref name="count"/> items spread evenly from first to last.</summary>
    private static IEnumerable<int> Spread(List<int> items, int count)
    {
        if (items.Count <= count)
        {
            return items;
        }

        return Enumerable.Range(0, count).Select(i => items[(int)Math.Round(i * (items.Count - 1) / (double)(count - 1))]).Distinct();
    }

    private static string Shorten(string value) => value.Length <= 40 ? value : $"{value[..37]}...";

    public static string Format(TimeSpan span) =>
        span.TotalDays >= 1 ? $"{span.TotalDays:0.#} days"
        : span.TotalHours >= 1 ? $"{span.TotalHours:0.#} h"
        : span.TotalMinutes >= 1 ? $"{span.TotalMinutes:0} min"
        : $"{span.TotalSeconds:0} s";

    [GeneratedRegex("dead.?letter|fail|exception|error|timeout|refused", RegexOptions.IgnoreCase)]
    private static partial Regex ErrorWords();
}
