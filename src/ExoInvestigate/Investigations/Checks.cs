using System.Text.RegularExpressions;
using ExoInvestigate.Kql;

namespace ExoInvestigate.Investigations;

/// <summary>The investigation skill's rules that ExoInvestigate checks on every result.</summary>
public static partial class Checks
{
    public const string NoDenominator =
        "This counts failures without the attempts or successes beside them. A failure count means nothing alone: add the attempts and successes per day.";

    /// <summary>
    /// The no-denominator warning for a chart whose series count failures and nothing else. The series are the number
    /// columns, or the values of the one text column a count is split by.
    /// </summary>
    public static string? Denominator(KqlTable table, string? chart)
    {
        if (chart is not (ChartKinds.Time or ChartKinds.Bar) || table.Rows.Count == 0)
        {
            return null;
        }

        var time = table.TimeColumn();
        var numbers = new List<string>();
        var texts = new List<int>();
        for (var i = 0; i < table.Columns.Count; i++)
        {
            if (i == time)
            {
                continue;
            }

            if (IsNumber(table.Columns[i].Type))
            {
                numbers.Add(table.Columns[i].Name);
            }
            else
            {
                texts.Add(i);
            }
        }

        var series = texts.Count == 1
            ? table.Rows.Select(r => KqlTable.Text(r[texts[0]])).Distinct().Concat(numbers).ToList()
            : numbers;
        return series.Any(s => FailureWords().IsMatch(s)) && !series.Any(s => DenominatorWords().IsMatch(s)) ? NoDenominator : null;
    }

    public static bool IsNumber(string type) =>
        type.ToLowerInvariant() is "long" or "int" or "real" or "double" or "decimal" or "int64" or "int32" or "single";

    [GeneratedRegex("fail|error|exception|dead|reject", RegexOptions.IgnoreCase)]
    private static partial Regex FailureWords();

    [GeneratedRegex("success|succeed|attempt|total|received|request|started|(?<![a-z])all(?![a-z])", RegexOptions.IgnoreCase)]
    private static partial Regex DenominatorWords();
}
