using System.ComponentModel;
using System.Text.Json;
using Exo.Platform.Conversations;
using ExoInvestigate.Investigations;
using ExoInvestigate.Kql;
using ExoInvestigate.Web;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace ExoInvestigate.Mcp;

public sealed record OpenInvestigationResult(
    string Url,
    string SessionId,
    string InvestigationId,
    string Header,
    string Folder,
    string Kind,
    ScopeView Scope,
    string StatusLine,
    IReadOnlyList<CaseView> Cases,
    int Findings,
    int Evidence,
    IReadOnlyList<SavedQueryView> SavedQueries,
    bool PageOpen);

/// <summary>A query's result as the agent gets it: every row when it is small, else a summary and chosen rows.</summary>
/// <param name="Rows">Every row, when the result fits the inline limit; otherwise null.</param>
/// <param name="Sample">The chosen rows of a large result, each with why it was picked.</param>
public sealed record QueryResult(
    string EvidenceId,
    string Header,
    string Title,
    string Target,
    string Environment,
    string? Timespan,
    int RowCount,
    bool Capped,
    string? Chart,
    IReadOnlyList<string> Warnings,
    string DataFile,
    IReadOnlyList<IReadOnlyDictionary<string, JsonElement>>? Rows,
    ResultSummary? Summary,
    IReadOnlyList<SampleRow>? Sample,
    string? Note);

public sealed record EvidenceResult(string EvidenceId, string Strength, int RowCount, IReadOnlyList<string> Warnings, string DataFile);

public sealed record LinkedIdInput(
    [property: Description("The ID's name, such as BookingId, CrewId or AccountNumber.")] string Name,
    [property: Description("The value.")] string Value);

public sealed record KqlTargetInput(
    [property: Description("logAnalytics, appInsights or adx.")] string Route,
    [property: Description("Log Analytics: the workspace id, a GUID.")] string? Workspace = null,
    [property: Description("App Insights: the component's resource name, such as contoso-prd-cargobooking-appi.")] string? App = null,
    [property: Description("App Insights: its resource group.")] string? ResourceGroup = null,
    [property: Description("App Insights: its subscription id or name.")] string? Subscription = null,
    [property: Description("ADX: the cluster address, as the service's service-info names it.")] string? Cluster = null,
    [property: Description("ADX: the database.")] string? Database = null)
{
    public KqlTarget ToTarget() => new(Route, Workspace, App, ResourceGroup, Subscription, Cluster, Database);
}

public sealed record NextStepProposal(
    [property: Description("What you will do, such as 'Add the findings to work item 123456'.")] string Text,
    [property: Description("True when it changes something, such as updating a work item or committing a file; it then waits for the developer's confirm.")] bool ChangesThings);

/// <summary>
/// The ExoInvestigate tools. The investigation skill decides what to read and in what order; these run KQL, keep every
/// result as evidence and build the findings, timeline and report the developer sees.
/// </summary>
[McpServerToolType]
public sealed class InsightsTools(InsightsSession session, InsightsServer server, IBrowserLauncher browser, ILogger<InsightsTools> logger)
{
    [McpServerTool(Name = "open_investigation")]
    [Description("Opens ExoInvestigate for an investigation: a new one with title and kind, or an earlier one by its id. Tell the developer the url. Then state the scope with set_scope.")]
    public async Task<OpenInvestigationResult> OpenInvestigationAsync(
        [Description("A short title, such as 'Dead-lettered customs callback on a cargo booking'. Leave out to reopen investigationId.")] string? title = null,
        [Description("systemWide, individualCase or traffic. Default individualCase.")] string? kind = null,
        [Description("Where it started, such as 'support request 4812' or 'alert: docking failures'.")] string? startedFrom = null,
        [Description("An earlier investigation to open again, instead of starting one; one from an earlier Claude session moves into this one.")] string? investigationId = null,
        [Description("True only after the developer agreed to move ExoInvestigate from another session to this one.")] bool? takeOver = null,
        CancellationToken cancellationToken = default)
    {
        await server.EnsureStartedAsync(cancellationToken);
        Run(() => session.Claim(server.Port, server.Token, takeOver == true));
        var investigation = investigationId is not null
            ? await RunAsync(() => session.OpenAsync(investigationId, cancellationToken))
            : await RunAsync(() => session.StartAsync(title ?? "", kind ?? InvestigationKinds.IndividualCase, startedFrom, cancellationToken));
        var url = server.PageUrl(investigation.Id);
        var pageOpen = server.HasPageOpen(session.Session.Id);
        if (!pageOpen)
        {
            browser.Open(url);
        }

        var view = session.View(investigation.Id);
        logger.LogInformation("Opened ExoInvestigate for {Investigation}", investigation.Id);
        return new OpenInvestigationResult(
            url.ToString(),
            session.Session.Id,
            investigation.Id,
            Header(investigation.Id),
            investigation.Folder,
            investigation.Kind,
            view.Scope,
            view.StatusLine,
            view.Cases,
            view.Findings.Count,
            view.Evidence.Count,
            view.SavedQueries,
            pageOpen);
    }

    [McpServerTool(Name = "set_scope")]
    [Description("States what the investigation reads (phase 1): environment, service, the ID, related IDs, the time range and where queries run. The page shows it as a pre-flight card and nothing runs until the developer confirms it there or in the chat. Changing it asks again. Returns the queries saved for the service; offer them first.")]
    public async Task<OpenScopeResult> SetScopeAsync(
        [Description("The investigation id.")] string investigationId,
        [Description("prd, stg or dev. Default prd.")] string? environment = null,
        [Description("The service, such as Contoso.Trade.PreFlightFuel.")] string? service = null,
        [Description("The stream, booking or boarding ID the investigation is about.")] string? streamId = null,
        [Description("Other IDs that may have their own records, such as CrewId.")] IReadOnlyList<LinkedIdInput>? relatedIds = null,
        [Description("1 for the last 24 hours (default), 2 for 7 days, 3 for a range the developer chose with from and to.")] int? rung = null,
        [Description("Rung 3: the range's start, ISO 8601 UTC.")] DateTimeOffset? from = null,
        [Description("Rung 3: the range's end; leave out for now.")] DateTimeOffset? to = null,
        [Description("Where queries run by default. Leave out for the environment's shared Log Analytics workspace.")] KqlTargetInput? target = null,
        [Description("Anything else the developer should check before confirming, one line each, such as the filter property.")] IReadOnlyList<string>? notes = null,
        CancellationToken cancellationToken = default)
    {
        var scope = await RunAsync(() => session.SetScopeAsync(investigationId, new Scope
        {
            Environment = environment ?? "prd",
            Service = service,
            StreamId = streamId,
            RelatedIds = [.. (relatedIds ?? []).Select(i => new LinkedId { Name = i.Name, Value = i.Value })],
            Rung = rung ?? 1,
            From = from,
            To = to,
            Target = target?.ToTarget(),
            Notes = [.. notes ?? []],
        }, cancellationToken));
        return new OpenScopeResult(
            InsightsViews.ScopeOf(scope),
            $"Shown on the page for the developer to confirm: {InsightsSession.ScopeLine(scope)}. Ask them to confirm it there or in the chat. If they confirm in the chat, call confirm_scope with their words and version {scope.Version}.",
            [.. session.SavedQueriesFor(service).Select(InsightsViews.SavedQueryOf)]);
    }

    [McpServerTool(Name = "confirm_scope")]
    [Description("Records that the developer confirmed the scope in the chat. Call it only with the developer's own words of confirmation; never confirm for them.")]
    public async Task<string> ConfirmScopeAsync(
        [Description("The investigation id.")] string investigationId,
        [Description("The developer's words that confirmed it, quoted.")] string developerWords,
        [Description("The scope's version from set_scope, so the confirm is for the scope the developer read.")] int scopeVersion,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(developerWords))
        {
            throw new McpException("Quote the developer's words that confirmed the scope.");
        }

        await RunAsync(async () =>
        {
            await session.ConfirmScopeAsync(investigationId, $"in the chat: \"{developerWords.Trim()}\"", scopeVersion, cancellationToken);
            return true;
        });
        return "Confirmed. You may run queries now.";
    }

    [McpServerTool(Name = "widen_time_range")]
    [Description("Widens the time range from 24 hours to 7 days after an empty result; tell the developer you did. Beyond 7 days it is refused with the question to ask the developer.")]
    public async Task<ScopeView> WidenTimeRangeAsync([Description("The investigation id.")] string investigationId, CancellationToken cancellationToken = default) =>
        InsightsViews.ScopeOf(await RunAsync(() => session.WidenAsync(investigationId, cancellationToken)));

    [McpServerTool(Name = "run_query")]
    [Description("Runs read-only KQL on the confirmed scope and keeps every row as evidence on the page. Small results come back in full (50 rows); larger ones as a summary with counts and chosen sample rows, which are not random: read frequencies from the counts. Get more with get_rows, or read dataFile with jq or a script. Refused before the scope is confirmed, for a command starting with a dot, and for ago() wider than 7 days without the developer. A '| render timechart' (or columnchart, piechart, card) draws the result as a chart.")]
    public async Task<QueryResult> RunQueryAsync(
        [Description("The investigation id.")] string investigationId,
        [Description("What the query shows, such as 'Exceptions for this application'.")] string title,
        [Description("The KQL. Log Analytics tables (AppEvents, Properties.X) or App Insights tables (customEvents, customDimensions.X) to match the route.")] string kql,
        [Description("Where it runs; leave out for the scope's default.")] KqlTargetInput? target = null,
        [Description("The case it belongs to, when it is about one case.")] string? caseId = null,
        [Description("The most rows to keep, up to 50000. Default 10000.")] int? rowCap = null,
        [Description("Rows to return in full, overriding the usual 50, up to 5000. The summary still comes first.")] int? returnRows = null,
        CancellationToken cancellationToken = default)
    {
        var outcome = await RunAsync(() => session.RunQueryAsync(investigationId, title, kql, target?.ToTarget(), caseId, rowCap, null, cancellationToken));
        var limit = Math.Clamp(returnRows ?? session.Options.InlineRows, 0, session.Options.MaxInlineRows);
        if (returnRows is not null && returnRows != session.Options.InlineRows)
        {
            await RunAsync(() => session.NoteInlineOverrideAsync(outcome.Evidence.Id, limit, cancellationToken));
        }

        return ResultOf(investigationId, outcome, limit);
    }

    [McpServerTool(Name = "get_rows")]
    [Description("More rows of a saved result, paged, optionally only those whose column contains a text.")]
    public RowsPage GetRows(
        [Description("The evidence id.")] string evidenceId,
        [Description("The first row, from 0.")] int? offset = null,
        [Description("How many rows, up to 5000. Default 100.")] int? limit = null,
        [Description("Only rows whose column contains this text; any column when column is left out.")] string? contains = null,
        [Description("The column to search.")] string? column = null) =>
        Run(() => session.Rows(evidenceId, offset ?? 0, limit ?? 100, column, contains));

    [McpServerTool(Name = "add_evidence")]
    [Description("Keeps a service MCP result you read through the gateway as evidence: kind stream (read_event_stream, 'in the stream'), state (get_state, quoted as the service computed it) or mcp (any other record). Send the result, or for a long stream the dump file the paging sub-agent wrote. Name the environment the gateway's result names.")]
    public async Task<EvidenceResult> AddEvidenceAsync(
        [Description("The investigation id.")] string investigationId,
        [Description("stream, state or mcp.")] string kind,
        [Description("What it shows, such as 'Cargo account stream'.")] string title,
        [Description("The service name as the gateway's search_mcps returned it.")] string service,
        [Description("The tool, such as read_event_stream or get_state.")] string tool,
        [Description("prd, stg or dev, as the result names it.")] string environment,
        [Description("The arguments you passed, as JSON text.")] string? arguments = null,
        [Description("The tool's JSON result, when it is short.")] JsonElement? result = null,
        [Description("The dump file holding the result, such as a stream's events.")] string? dumpFile = null,
        [Description("Stream: how many events you read.")] int? retrieved = null,
        [Description("Stream: true only when an empty page ended the read.")] bool? reachedEnd = null,
        [Description("State: the event number the state was replayed up to, when you passed upToEventNumber.")] long? upToEventNumber = null,
        [Description("True when you passed includePersonalData, which the developer asked for.")] bool? personalData = null,
        [Description("The developer's reason for personal data.")] string? personalDataReason = null,
        [Description("The case it belongs to.")] string? caseId = null,
        CancellationToken cancellationToken = default)
    {
        var evidence = await RunAsync(() => session.AddMcpEvidenceAsync(investigationId, new McpEvidence(
            kind, title, service, tool, arguments, environment, result, dumpFile, retrieved, reachedEnd, upToEventNumber, personalData == true, personalDataReason, caseId), cancellationToken));
        return new EvidenceResult(evidence.Id, Strengths.Label(evidence.Strength), evidence.RowCount, evidence.Warnings, evidence.DataFile ?? "");
    }

    [McpServerTool(Name = "add_case")]
    [Description("Adds a case: one crew member, booking or account the investigation looks at, with the IDs that reach it. Each ID shows with a copy button.")]
    public async Task<CaseView> AddCaseAsync(
        [Description("The investigation id.")] string investigationId,
        [Description("The IDs that reach it.")] IReadOnlyList<LinkedIdInput> ids,
        [Description("A short title, such as 'Case 2'; default 'Case n'.")] string? title = null,
        [Description("How you found it, such as 'query across all streams'.")] string? note = null,
        CancellationToken cancellationToken = default)
    {
        var added = await RunAsync(() => session.AddCaseAsync(investigationId, title ?? "", [.. ids.Select(i => new LinkedId { Name = i.Name, Value = i.Value })], note, AuthorKinds.Agent, cancellationToken));
        return new CaseView(added.Id, added.Title, added.Ids, added.Note, added.FoundBy, added.StartedWith);
    }

    [McpServerTool(Name = "update_case")]
    [Description("Adds IDs to a case, or changes its title or note.")]
    public async Task<CaseView> UpdateCaseAsync(
        [Description("The case id.")] string caseId,
        [Description("A new title.")] string? title = null,
        [Description("IDs to add.")] IReadOnlyList<LinkedIdInput>? addIds = null,
        [Description("A new note.")] string? note = null,
        CancellationToken cancellationToken = default)
    {
        var updated = await RunAsync(() => session.UpdateCaseAsync(caseId, title, addIds?.Select(i => new LinkedId { Name = i.Name, Value = i.Value }).ToList(), note, cancellationToken));
        return new CaseView(updated.Id, updated.Title, updated.Ids, updated.Note, updated.FoundBy, updated.StartedWith);
    }

    [McpServerTool(Name = "add_finding")]
    [Description("Adds a finding: one short statement with the evidence that proves it. No claim without proof: link the evidence ids. One finding per anomaly. Only the developer confirms or rejects it; set readyForReview with update_finding when the evidence is enough.")]
    public async Task<FindingView> AddFindingAsync(
        [Description("The investigation id.")] string investigationId,
        [Description("One short claim in plain words, such as 'The customs callback arrived after the booking closed at event #41'.")] string statement,
        [Description("The evidence ids that prove it.")] IReadOnlyList<string>? evidenceIds = null,
        [Description("The case it is about.")] string? caseId = null,
        [Description("What the evidence shows and why it matters, in Markdown.")] string? explanation = null,
        [Description("The anomaly it names: ID mismatch, missing event, ACL gap, time gap, out of order, duplicate account.")] string? anomaly = null,
        CancellationToken cancellationToken = default)
    {
        var finding = await RunAsync(() => session.AddFindingAsync(investigationId, statement, evidenceIds ?? [], caseId, explanation, anomaly, AuthorKinds.Agent, cancellationToken));
        return FindingOf(finding);
    }

    [McpServerTool(Name = "update_finding")]
    [Description("Changes a finding: its statement, more evidence, the explanation, open or inconclusive, whether you ask the developer to decide it (readyForReview), and whether it is in the report. Changing what a confirmed or rejected finding says opens it again. You never confirm or reject a finding.")]
    public async Task<FindingView> UpdateFindingAsync(
        [Description("The finding id.")] string findingId,
        [Description("A new statement.")] string? statement = null,
        [Description("Evidence ids to add.")] IReadOnlyList<string>? addEvidenceIds = null,
        [Description("The explanation, in Markdown.")] string? explanation = null,
        [Description("open or inconclusive.")] string? status = null,
        [Description("True to ask the developer to confirm or reject it.")] bool? readyForReview = null,
        [Description("True to put it in the report, false to take it out.")] bool? inReport = null,
        CancellationToken cancellationToken = default) =>
        FindingOf(await RunAsync(() => session.AgentUpdateFindingAsync(findingId, statement, addEvidenceIds, explanation, status, readyForReview, inReport, cancellationToken)));

    [McpServerTool(Name = "set_overview")]
    [Description("Writes 'Where we are': two to four plain sentences on what is known and what is not proven yet. Update it as the investigation moves.")]
    public async Task<string> SetOverviewAsync([Description("The investigation id.")] string investigationId, [Description("Markdown.")] string text, CancellationToken cancellationToken = default)
    {
        await RunAsync(async () =>
        {
            await session.SetOverviewAsync(investigationId, text, cancellationToken);
            return true;
        });
        return "Shown.";
    }

    [McpServerTool(Name = "set_phase")]
    [Description("Moves the phase bar to the investigation skill's phase you are in: 1 gather, 2 pre-flight, 3 query, 4 timeline, 5 anomalies, 6 report, 7 next steps.")]
    public async Task<string> SetPhaseAsync([Description("The investigation id.")] string investigationId, [Description("1 to 7.")] int phase, CancellationToken cancellationToken = default)
    {
        await RunAsync(async () =>
        {
            await session.SetPhaseAsync(investigationId, phase, cancellationToken);
            return true;
        });
        return $"Phase {phase}.";
    }

    [McpServerTool(Name = "add_timeline_event")]
    [Description("Puts a point on the timeline, such as the dead-lettered message at its OccurredAt, or a deploy.")]
    public async Task<string> AddTimelineEventAsync(
        [Description("The investigation id.")] string investigationId,
        [Description("When, ISO 8601 UTC.")] DateTimeOffset at,
        [Description("The lane: a service role name, or 'event stream'.")] string lane,
        [Description("What happened, such as 'Dead-lettered: BoardingMatchedToAccount'.")] string label,
        [Description("deadLetter, deploy or note.")] string kind,
        [Description("The evidence it comes from.")] string? evidenceId = null,
        CancellationToken cancellationToken = default) =>
        (await RunAsync(() => session.AddTimelineEventAsync(investigationId, at, lane, label, kind, evidenceId, cancellationToken))).Id;

    [McpServerTool(Name = "set_chart")]
    [Description("Shows a query result as a chart: time, bar, pie, table or number; null for none. A failure chart needs attempts or successes beside the failures, or it is flagged.")]
    public async Task<EvidenceView> SetChartAsync([Description("The evidence id.")] string evidenceId, [Description("time, bar, pie, table or number.")] string? chart = null, CancellationToken cancellationToken = default) =>
        InsightsViews.EvidenceOf(await RunAsync(() => session.SetChartAsync(evidenceId, chart, cancellationToken)));

    [McpServerTool(Name = "set_report_section")]
    [Description("Writes a section of the live report, in the investigation skill's words: summary (1-2 sentences), rootCause, impact (severity, customer and data impact), resolution. The page cannot see the chat, so what you do not send is not in the report.")]
    public async Task<string> SetReportSectionAsync(
        [Description("The investigation id.")] string investigationId,
        [Description("summary, rootCause, impact or resolution.")] string section,
        [Description("Markdown.")] string text,
        CancellationToken cancellationToken = default)
    {
        await RunAsync(async () =>
        {
            await session.SetReportSectionAsync(investigationId, section, text, cancellationToken);
            return true;
        });
        return "Written.";
    }

    [McpServerTool(Name = "save_query")]
    [Description("Keeps a query that helped against its service, so the next investigation of that service offers it first.")]
    public async Task<SavedQueryView> SaveQueryAsync(
        [Description("The service.")] string service,
        [Description("What it shows.")] string title,
        [Description("The KQL.")] string kql,
        [Description("logAnalytics, appInsights or adx.")] string route,
        CancellationToken cancellationToken = default) =>
        InsightsViews.SavedQueryOf(await RunAsync(() => session.SaveQueryAsync(service, title, kql, route, cancellationToken)));

    [McpServerTool(Name = "propose_next_steps")]
    [Description("Proposes the next steps (phase 7), such as updating the work item or saving the report to docs/investigations/. Steps that change things wait for the developer's confirm on the page; never do them before.")]
    public async Task<IReadOnlyList<NextStepView>> ProposeNextStepsAsync(
        [Description("The investigation id.")] string investigationId,
        [Description("One per step.")] IReadOnlyList<NextStepProposal> steps,
        CancellationToken cancellationToken = default) =>
        [.. (await RunAsync(() => session.ProposeNextStepsAsync(investigationId, [.. steps.Select(s => (s.Text, s.ChangesThings))], AuthorKinds.Agent, cancellationToken))).Select(InsightsViews.NextStepOf)];

    [McpServerTool(Name = "mark_next_step_done")]
    [Description("Marks a next step done after you did it. Refused for a step that changes things and the developer has not confirmed.")]
    public async Task<NextStepView> MarkNextStepDoneAsync(
        [Description("The investigation id.")] string investigationId,
        [Description("The step id.")] string stepId,
        [Description("What you did, in one line.")] string? note = null,
        CancellationToken cancellationToken = default) =>
        InsightsViews.NextStepOf(await RunAsync(() => session.MarkNextStepDoneAsync(investigationId, stepId, note, cancellationToken)));

    [McpServerTool(Name = "get_investigation")]
    [Description("Where the investigation is: the scope, cases, findings with their status and strength, evidence and the report's state.")]
    public InvestigationSummary GetInvestigation([Description("The investigation id.")] string investigationId)
    {
        var view = Run(() => session.View(investigationId));
        return new InvestigationSummary(
            view.Id,
            Header(view.Id),
            view.Title,
            view.StatusLine,
            view.Phase,
            view.Scope,
            view.Cases,
            [.. view.Findings.Select(f => new FindingLine(f.Id, f.Statement, f.Status, f.StrengthLabel, f.Weak, f.EvidenceIds, f.InReport))],
            [.. view.Evidence.Select(e => new EvidenceLine(e.Id, e.Title, e.Kind, e.RouteLabel, e.Environment, e.Status, e.RowCount, e.Capped, e.Warnings, e.Error))],
            view.Report.Order,
            [.. view.Report.Sections.Keys],
            view.Report.Outcome,
            view.NextSteps,
            view.Warnings);
    }

    private QueryResult ResultOf(string investigationId, QueryOutcome outcome, int limit)
    {
        var evidence = outcome.Evidence;
        var table = outcome.Table;
        var full = table.Rows.Count <= limit;
        return new QueryResult(
            evidence.Id,
            Header(investigationId, $"evidence: {evidence.Title}"),
            evidence.Title,
            evidence.Target?.Describe() ?? "",
            evidence.Environment,
            evidence.Timespan,
            evidence.RowCount,
            evidence.Capped,
            evidence.Chart,
            evidence.Warnings,
            evidence.DataFile ?? "",
            full ? [.. table.Rows.Select(table.Named)] : null,
            full ? null : Sampling.Summarise(table, evidence.Capped),
            full ? null : Sampling.Sample(table, evidence.Ordered),
            full ? null : Sampling.SampleNote);
    }

    private FindingView FindingOf(FindingRecord finding) =>
        session.View(session.Investigations.First(i => i.Findings.Any(f => f.Id == finding.Id)).Id).Findings.First(f => f.Id == finding.Id);

    private string Header(string investigationId, string? anchor = null) =>
        session.Session.FindContext(investigationId)?.Header(anchor) ?? investigationId;

    private static T Run<T>(Func<T> action)
    {
        try
        {
            return action();
        }
        catch (ExoException exception)
        {
            throw new McpException(exception.Message);
        }
        catch (Exception exception) when (ToolFailure.IsUnexpected(exception))
        {
            throw ToolFailure.Unexpected(exception);
        }
    }

    private static void Run(Action action) => Run(() =>
    {
        action();
        return true;
    });

    private static async Task<T> RunAsync<T>(Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (ExoException exception)
        {
            throw new McpException(exception.Message);
        }
        catch (Exception exception) when (ToolFailure.IsUnexpected(exception))
        {
            throw ToolFailure.Unexpected(exception);
        }
    }
}

public sealed record OpenScopeResult(ScopeView Scope, string Next, IReadOnlyList<SavedQueryView> SavedQueries);

public sealed record FindingLine(string Id, string Statement, string Status, string Strength, string? Weak, IReadOnlyList<string> EvidenceIds, bool InReport);

public sealed record EvidenceLine(string Id, string Title, string Kind, string Route, string Environment, string Status, int Rows, bool Capped, IReadOnlyList<string> Warnings, string? Error);

public sealed record InvestigationSummary(
    string Id,
    string Header,
    string Title,
    string StatusLine,
    int Phase,
    ScopeView Scope,
    IReadOnlyList<CaseView> Cases,
    IReadOnlyList<FindingLine> Findings,
    IReadOnlyList<EvidenceLine> Evidence,
    IReadOnlyList<string> ReportOrder,
    IReadOnlyList<string> ReportSections,
    string? Outcome,
    IReadOnlyList<NextStepView> NextSteps,
    IReadOnlyList<string> Warnings);
