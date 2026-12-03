using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Exo.Platform.Conversations;
using ExoInvestigate.Kql;

namespace ExoInvestigate.Investigations;

/// <summary>The report's written sections, in the investigation skill's order.</summary>
public static class ReportSections
{
    public const string Summary = "summary";
    public const string RootCause = "rootCause";
    public const string Impact = "impact";
    public const string Resolution = "resolution";

    public static readonly IReadOnlyList<string> All = [Summary, RootCause, Impact, Resolution];

    public static string Title(string section) => section switch
    {
        Summary => "Summary",
        RootCause => "Root Cause",
        Impact => "Impact",
        Resolution => "Resolution",
        _ => section,
    };
}

/// <summary>What to put in an exported report beyond the confirmed findings.</summary>
/// <param name="IncludeUnconfirmed">Also the open, inconclusive and rejected findings in the report.</param>
/// <param name="IncludeThreads">The threads, as an appendix.</param>
public sealed record ReportOptions(bool IncludeUnconfirmed, bool IncludeThreads);

/// <summary>Removes customer data a report must not carry off the machine.</summary>
public static partial class Redaction
{
    public const string Mark = "[redacted]";

    /// <summary>The text with emails, phone numbers and ID numbers replaced, and how many were.</summary>
    public static (string Text, int Count) Redact(string text)
    {
        var count = 0;
        string Replace(Match _)
        {
            count++;
            return Mark;
        }

        var result = EmailPattern().Replace(text, Replace);
        result = NumberPattern().Replace(result, Replace);
        return (result, count);
    }

    [GeneratedRegex(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}")]
    private static partial Regex EmailPattern();

    // Seven to nineteen digits, optionally spaced or dashed: phone, ID and card numbers. Not GUIDs, dates, times, or
    // build numbers such as 20261023.4.
    [GeneratedRegex(@"(?<![\w-])(?!\d{4}-\d{2}-\d{2})\+?\d(?:[ -]?\d){6,18}(?![\w:-]|\.\d)")]
    private static partial Regex NumberPattern();
}

/// <summary>Writes the report as Markdown, in the investigation skill's sections, so anyone can rerun every query.</summary>
public static class Report
{
    public static (string Markdown, int Redacted) Write(InvestigationRecord investigation, IReadOnlyList<ConversationThread> threads, ReportOptions options)
    {
        var text = new StringBuilder();
        var scope = investigation.Scope;
        text.AppendLine($"## Investigation: {investigation.Title}").AppendLine();
        if (scope.StreamId is { } stream)
        {
            text.AppendLine($"**Stream ID:** `{stream}`  ");
        }

        if (scope.Service is { } service)
        {
            text.AppendLine($"**Service:** {service}  ");
        }

        text.AppendLine($"**Environment:** {scope.Environment}  ");
        text.AppendLine($"**Date:** {investigation.CreatedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}  ");
        text.AppendLine($"**Type:** {InvestigationKinds.Label(investigation.Kind)}  ");
        if (investigation.StartedFrom is { } from)
        {
            text.AppendLine($"**Started from:** {from}  ");
        }

        text.AppendLine($"**Outcome:** {(investigation.Outcome == "inconclusive" ? "Inconclusive" : investigation.Outcome is null ? "Open" : "Root cause found")}");
        text.AppendLine();

        Section(text, investigation, ReportSections.Summary);
        Section(text, investigation, ReportSections.RootCause);

        text.AppendLine("### Timeline").AppendLine();
        var markers = investigation.TimelineEvents.OrderBy(e => e.At).ToList();
        if (markers.Count == 0)
        {
            text.AppendLine("_No timeline events were marked._").AppendLine();
        }
        else
        {
            text.AppendLine("| Time (UTC) | Event | Detail |").AppendLine("|------------|-------|--------|");
            foreach (var marker in markers)
            {
                text.AppendLine($"| {marker.At.UtcDateTime:yyyy-MM-dd HH:mm:ss} | {Cell(marker.Label)} | {Cell(marker.Lane)} |");
            }

            text.AppendLine();
        }

        var inReport = InReport(investigation).ToList();
        var shown = inReport.Where(f => f.Status == FindingStatuses.Confirmed || options.IncludeUnconfirmed).ToList();
        text.AppendLine("### Evidence").AppendLine();
        if (shown.Count == 0)
        {
            text.AppendLine("_No finding is in the report._").AppendLine();
        }

        var number = 0;
        foreach (var finding in shown.Where(f => f.Status != FindingStatuses.Rejected))
        {
            Finding(text, investigation, finding, ++number);
        }

        var ruledOut = shown.Where(f => f.Status == FindingStatuses.Rejected).ToList();
        if (ruledOut.Count > 0)
        {
            text.AppendLine("#### Ruled out").AppendLine();
            foreach (var finding in ruledOut)
            {
                Finding(text, investigation, finding, ++number);
            }
        }

        Section(text, investigation, ReportSections.Impact);
        Section(text, investigation, ReportSections.Resolution);

        text.AppendLine("### Queries Used").AppendLine();
        var queries = investigation.Evidence
            .Where(e => e.Kind == EvidenceKinds.Kql && e.Status == EvidenceStatuses.Done)
            .Where(e => shown.Count == 0 || shown.Any(f => f.EvidenceIds.Contains(e.Id)))
            .DistinctBy(e => (e.Query, e.Target))
            .ToList();
        if (queries.Count == 0)
        {
            text.AppendLine("_No query backs the findings in the report._").AppendLine();
        }

        foreach (var query in queries)
        {
            text.AppendLine($"**{query.Title}** · {query.Target?.Describe()}{(query.Timespan is null ? "" : $" · timespan {query.Timespan}")}").AppendLine();
            text.AppendLine("```kql").AppendLine(query.Query.Trim()).AppendLine("```").AppendLine();
        }

        if (options.IncludeThreads)
        {
            var ofThis = threads.Where(t => t.ContextId == investigation.Id && t.Comments.Count > 0).ToList();
            if (ofThis.Count > 0)
            {
                text.AppendLine("### Appendix: threads").AppendLine();
                foreach (var thread in ofThis)
                {
                    text.AppendLine($"#### {thread.Anchor.Title}").AppendLine();
                    foreach (var comment in thread.Comments.Where(c => c.State == CommentState.Sent))
                    {
                        text.AppendLine($"**{(comment.AuthorKind == AuthorKinds.Agent ? "Agent" : "Engineer")}:** {comment.Body}").AppendLine();
                    }
                }
            }
        }

        var (redacted, count) = Redaction.Redact(text.ToString().ReplaceLineEndings("\n"));
        var footer = $"---\n_Written by ExoInvestigate. The redact step replaced {count} values that looked like emails, phone numbers or ID numbers. " +
            "It does not find names: check the report before you share it._\n";
        return (redacted + footer, count);
    }

    /// <summary>The findings in the report, in the engineer's order.</summary>
    public static IEnumerable<FindingRecord> InReport(InvestigationRecord investigation) =>
        investigation.ReportOrder
            .Select(id => investigation.Findings.FirstOrDefault(f => f.Id == id))
            .OfType<FindingRecord>()
            .Where(f => f.InReport);

    private static void Section(StringBuilder text, InvestigationRecord investigation, string section)
    {
        text.AppendLine($"### {ReportSections.Title(section)}").AppendLine();
        text.AppendLine(investigation.ReportSections.GetValueOrDefault(section) is { Length: > 0 } body ? body.Trim() : "_Not written yet._").AppendLine();
    }

    private static void Finding(StringBuilder text, InvestigationRecord investigation, FindingRecord finding, int number)
    {
        var (strength, weak) = InsightsViews.StrengthOf(finding, investigation.Evidence);
        text.AppendLine($"#### {number}. {finding.Statement}").AppendLine();
        text.AppendLine($"_{Capital(finding.Status)} · {(strength == "unbacked" ? "unbacked" : Strengths.Label(strength))}{(weak is null ? "" : $" · {weak}")}_").AppendLine();
        if (finding.Explanation is { Length: > 0 } explanation)
        {
            text.AppendLine(explanation.Trim()).AppendLine();
        }

        foreach (var evidence in investigation.Evidence.Where(e => finding.EvidenceIds.Contains(e.Id)))
        {
            var rows = evidence.Kind == EvidenceKinds.Stream
                ? $"{evidence.Retrieved ?? evidence.RowCount} events{(evidence.ReachedEnd == true ? ", reached the end" : ", did not reach the end")}"
                : $"{evidence.RowCount} rows{(evidence.Capped ? " (capped: more rows exist)" : "")}";
            text.AppendLine($"- **{evidence.Title}** · {Routes.Label(evidence.Route)} · {evidence.Environment} · {rows} · {Strengths.Label(evidence.Strength)}" +
                $"{(evidence.AsAt is { } at ? $" · as at {at:yyyy-MM-dd HH:mm} UTC" : "")}");
            if (evidence.DataFile is { } file)
            {
                text.AppendLine($"  Saved rows: `{file}`");
            }
        }

        text.AppendLine();
    }

    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    private static string Cell(string? text) => (text ?? "").Replace("|", "\\|").Replace("\n", " ");
}
