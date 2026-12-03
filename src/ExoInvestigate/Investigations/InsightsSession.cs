using System.Text.Json;
using Exo.Platform.Conversations;
using ExoInvestigate.Kql;
using Microsoft.Extensions.Logging;

namespace ExoInvestigate.Investigations;

/// <summary>A query that ran, with its saved rows.</summary>
public sealed record QueryOutcome(EvidenceRecord Evidence, KqlTable Table);

/// <summary>A page of saved rows, after an optional filter.</summary>
public sealed record RowsPage(string EvidenceId, int Total, int Matched, int Offset, IReadOnlyList<KqlColumn> Columns, IReadOnlyList<JsonElement[]> Rows);

/// <summary>A service MCP result the agent sends as evidence.</summary>
/// <param name="Result">The tool's JSON result, when it is not in <paramref name="DumpFile"/>.</param>
/// <param name="DumpFile">A file the agent wrote, such as a long stream read; it is copied into the investigation's folder.</param>
public sealed record McpEvidence(
    string Kind,
    string Title,
    string Service,
    string Tool,
    string? Arguments,
    string Environment,
    JsonElement? Result,
    string? DumpFile,
    int? Retrieved,
    bool? ReachedEnd,
    long? UpToEventNumber,
    bool PersonalData,
    string? PersonalDataReason,
    string? CaseId);

/// <summary>
/// The one ExoInvestigate session of this process: its investigations, their evidence, findings and report, and the
/// conversation with the agent. Every change to the saved state goes through the conversation's lock.
/// </summary>
public sealed class InsightsSession : IExoSessions, IAsyncDisposable
{
    private readonly IKqlClient kql;
    private readonly TimeProvider time;
    private readonly InsightsOptions options;
    private readonly ILogger<InsightsSession> logger;
    private readonly JsonFileStore<InsightsState> store;
    private readonly InsightsState state;
    private readonly SavedQueryLibrary queries;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, KqlTable> tables = new(StringComparer.OrdinalIgnoreCase);
    private bool claimed;

    public InsightsSession(IKqlClient kql, TimeProvider time, InsightsOptions options, InsightsEvents events, ILogger<InsightsSession> logger)
    {
        this.kql = kql;
        this.time = time;
        this.options = options;
        this.logger = logger;
        store = new JsonFileStore<InsightsState>(Path.Combine(options.StateDir, "state.json"), InsightsState.CurrentVersion, () => new InsightsState(), logger, time);
        state = store.Load();
        StopInterrupted(state);
        queries = new SavedQueryLibrary(options.ToolFolder, logger, time);
        queries.Seed(EarlierSavedQueries());
        var id = Guid.NewGuid().ToString("N")[..12];
        Session = new ExoSession(id, new Conversation(state.Conversation, time, () => store.Save(state), what =>
            events.Publish(InsightsEvent.For(id, what, Session?.AgentWaiting ?? false))), time);
        foreach (var investigation in state.Investigations)
        {
            Session.AddContext(ContextOf(investigation));
        }
    }

    public ExoSession Session { get; }

    public InsightsOptions Options => options;

    public string ClaimPath => Path.Combine(options.StateDir, "claim.json");

    /// <summary>True once another process took the session over; this one then changes nothing more.</summary>
    public bool TakenOver { get; private set; }

    public ExoSession? Find(string? sessionId) => sessionId is null || sessionId == Session.Id ? Session : null;

    /// <summary>Records this process as the holder of the saved state, refusing when another running process holds it.</summary>
    public void Claim(int port, string token, bool takeOver)
    {
        if (TakenOver)
        {
            throw new InsightsException(
                "taken-over",
                "Another session took ExoInvestigate over from this one. Ask the developer whether to take it back by restarting this session's ExoInvestigate.");
        }

        if (ToolClaim.OtherHolder(ClaimPath) is { } other && !takeOver)
        {
            throw new InsightsException(
                "held-by-other-session",
                $"ExoInvestigate is open in another session (process {other.Pid}). Ask the developer, then call open_investigation again with takeOver: true to move it here.");
        }

        if (claimed)
        {
            return;
        }

        // Another process may have changed the saved state since this one started, so its work is read before taking over.
        Session.Conversation.ChangeAsync("contexts", _ =>
        {
            var saved = store.Load();
            StopInterrupted(saved);
            state.Investigations.Clear();
            state.Investigations.AddRange(saved.Investigations);
            state.SavedQueries.Clear();
            state.SavedQueries.AddRange(saved.SavedQueries);
            state.Conversation.Threads.Clear();
            state.Conversation.Threads.AddRange(saved.Conversation.Threads);
            state.Conversation.Batches.Clear();
            state.Conversation.Batches.AddRange(saved.Conversation.Batches);
            state.Conversation.Notices.Clear();
            state.Conversation.Notices.AddRange(saved.Conversation.Notices);
            return true;
        }, CancellationToken.None).GetAwaiter().GetResult();
        foreach (var investigation in Investigations)
        {
            Session.AddContext(ContextOf(investigation));
        }

        ToolClaim.Write(ClaimPath, new ClaimInfo(ClaimInfo.CurrentVersion, Environment.ProcessId, port, token, Session.Id, time.GetUtcNow().UtcDateTime));
        claimed = true;
        SessionFolders.Prune(options.ToolFolder, options.StateDir, options.SessionLifetime, time.GetUtcNow().UtcDateTime);
    }

    /// <summary>Notices when another running process took the state over, and closes this session so it changes nothing more.</summary>
    public void CheckClaim()
    {
        if (!claimed || TakenOver || ToolClaim.OtherHolder(ClaimPath) is null)
        {
            return;
        }

        TakenOver = true;
        Session.Close();
    }

    public IReadOnlyList<InvestigationRecord> Investigations => Read(s => s.Investigations.ToList());

    public InvestigationRecord Require(string investigationId) => Read(s => InvestigationIn(s, investigationId));

    /// <summary>The investigations of earlier sessions, newest session first.</summary>
    public IReadOnlyList<EarlierInvestigations> EarlierSessions() =>
    [
        .. SessionFolders.Earlier(options.ToolFolder, options.StateDir)
            .Select(earlier => (earlier, saved: LoadEarlier(earlier)))
            .Where(e => e.saved is { Investigations.Count: > 0 })
            .Select(e => new EarlierInvestigations(
                e.earlier.Id,
                e.earlier.LastChanged,
                e.earlier.Running,
                [.. e.saved!.Investigations.Select(i => new EarlierInvestigation(i.Id, i.Title, i.Phase, i.FinishedAt is not null))])),
    ];

    /// <summary>
    /// The investigation, moved into this session with its threads when an earlier session that no running process
    /// holds has it.
    /// </summary>
    public async Task<InvestigationRecord> OpenAsync(string investigationId, CancellationToken cancellationToken)
    {
        if (Read(s => s.Investigations.FirstOrDefault(i => i.Id == investigationId)) is { } own)
        {
            return own;
        }

        var earlier = SessionFolders.Earlier(options.ToolFolder, options.StateDir)
            .FirstOrDefault(e => LoadEarlier(e)?.Investigations.Any(i => i.Id == investigationId) == true)
            ?? throw new InsightsException("investigation-not-found", $"There is no investigation {investigationId}.", notFound: true);
        if (earlier.Running)
        {
            throw new InsightsException("session-running", "Another Claude session still has that investigation open. Close it there first.");
        }

        var store = EarlierStore(earlier);
        var saved = store.Load();
        var investigation = saved.Investigations.First(i => i.Id == investigationId);
        var threads = saved.Conversation.Threads.Where(t => t.ContextId == investigationId).ToList();
        var notices = saved.Conversation.Notices.Where(n => n.ContextId == investigationId && n.DeliveredAt is null).ToList();
        saved.Investigations.Remove(investigation);
        saved.Conversation.Threads.RemoveAll(threads.Contains);
        saved.Conversation.Notices.RemoveAll(notices.Contains);
        store.Save(saved);

        await ChangeAsync("contexts", s =>
        {
            s.Investigations.Add(investigation);
            s.Conversation.Threads.AddRange(threads);
            s.Conversation.Notices.AddRange(notices);
            return true;
        }, cancellationToken);
        Session.AddContext(ContextOf(investigation));
        return investigation;
    }

    private InsightsState? LoadEarlier(EarlierSession earlier)
    {
        try
        {
            return EarlierStore(earlier).Load();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ExoException)
        {
            logger.LogInformation("Could not read the earlier session {Session}: {Message}", earlier.Id, exception.Message);
            return null;
        }
    }

    private JsonFileStore<InsightsState> EarlierStore(EarlierSession earlier) =>
        new(Path.Combine(earlier.Folder, "state.json"), InsightsState.CurrentVersion, () => new InsightsState(), logger, time);

    /// <summary>Queries saved in session state before the library had its own file.</summary>
    private IEnumerable<SavedQuery> EarlierSavedQueries() =>
        state.SavedQueries.Concat(SessionFolders.Earlier(options.ToolFolder, options.StateDir).SelectMany(e => LoadEarlier(e)?.SavedQueries ?? []))
            .DistinctBy(q => (q.Service.ToLowerInvariant(), q.Query));

    /// <summary>Starts an investigation with its own folder for saved rows and the report.</summary>
    public async Task<InvestigationRecord> StartAsync(string title, string kind, string? startedFrom, CancellationToken cancellationToken)
    {
        if (!InvestigationKinds.All.Contains(kind))
        {
            throw new InsightsException("unknown-kind", $"The kind must be one of {string.Join(", ", InvestigationKinds.All)}, not {kind}.");
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            throw new InsightsException("empty-title", "An investigation needs a title, such as 'Dead-lettered customs callback on a cargo booking'.");
        }

        var id = NewId("i");
        var investigation = new InvestigationRecord
        {
            Id = id,
            Title = title.Trim(),
            Kind = kind,
            StartedFrom = startedFrom?.Trim(),
            Folder = Path.Combine(options.ToolFolder, "investigations", id),
            CreatedAt = Now,
        };
        Directory.CreateDirectory(investigation.Folder);
        await ChangeAsync("contexts", s =>
        {
            s.Investigations.Add(investigation);
            return true;
        }, cancellationToken);
        Session.AddContext(ContextOf(investigation));
        return investigation;
    }

    /// <summary>
    /// States what the investigation will read. Nothing runs until the engineer confirms it, so a changed scope asks
    /// again.
    /// </summary>
    public async Task<Scope> SetScopeAsync(string investigationId, Scope proposed, CancellationToken cancellationToken)
    {
        if (proposed.Environment is not ("prd" or "stg" or "dev"))
        {
            throw new InsightsException("unknown-environment", $"The environment must be prd, stg or dev, not {proposed.Environment}.");
        }

        if (proposed.Rung >= 3 && proposed.From is null)
        {
            throw new InsightsException("no-range", "A range wider than 7 days needs its start; ask the developer which range they want.");
        }

        var target = proposed.Target?.Validated()
            ?? (options.Workspaces.TryGetValue(proposed.Environment, out var workspace) ? new KqlTarget(Routes.LogAnalytics, workspace) : null);
        var scope = await ChangeAsync("investigation", s =>
        {
            var investigation = InvestigationIn(s, investigationId);
            RequireOpen(investigation);
            var scope = investigation.Scope;
            scope.Environment = proposed.Environment;
            scope.Service = proposed.Service;
            scope.StreamId = proposed.StreamId;
            scope.RelatedIds = proposed.RelatedIds;
            scope.Rung = Math.Clamp(proposed.Rung, 1, 3);
            scope.From = proposed.From;
            scope.To = proposed.To;
            scope.Target = target;
            scope.Notes = proposed.Notes;
            scope.Preflight = "waiting";
            scope.Version++;
            scope.ConfirmedAt = null;
            scope.ConfirmedHow = null;
            if (scope.Rung >= 3 && proposed.From is { } from && Now - from.UtcDateTime > options.Retention)
            {
                scope.Notes = [.. scope.Notes, $"The range starts more than {options.Retention.TotalDays:0} days ago; logs older than that are gone."];
            }

            investigation.Phase = Math.Max(investigation.Phase, 2);
            return scope;
        }, cancellationToken);
        Session.AddContext(ContextOf(Require(investigationId)));
        return scope;
    }

    /// <summary>The engineer confirms the scope, on the page or in the chat; then queries may run.</summary>
    /// <param name="how"><c>page</c>, or the engineer's words when they confirmed in the chat.</param>
    /// <param name="version">The scope's version the engineer saw; a scope changed since is refused, so they confirm what they read.</param>
    public async Task ConfirmScopeAsync(string investigationId, string how, int version, CancellationToken cancellationToken)
    {
        var investigation = await ChangeAsync("investigation", s =>
        {
            var investigation = InvestigationIn(s, investigationId);
            RequireOpen(investigation);
            if (investigation.Scope.Preflight is null)
            {
                throw new InsightsException("no-scope", "The agent has not stated the scope yet.");
            }

            if (investigation.Scope.Version != version)
            {
                throw new InsightsException(
                    "scope-changed",
                    "The scope changed after it was shown. Read it again and confirm the new one.");
            }

            investigation.Scope.Preflight = "confirmed";
            investigation.Scope.ConfirmedAt = Now;
            investigation.Scope.ConfirmedHow = how;
            investigation.Phase = Math.Max(investigation.Phase, 3);
            return investigation;
        }, cancellationToken);

        if (how == "page")
        {
            await NotifyAsync(investigation, "scope-confirmed", "The developer confirmed the scope",
                $"Scope confirmed on the page: {ScopeLine(investigation.Scope)}. You may run queries now.", cancellationToken);
        }
    }

    /// <summary>
    /// Climbs the widening ladder from 24 hours to 7 days. Beyond 7 days is the engineer's choice, so it is refused
    /// with the question to ask.
    /// </summary>
    public Task<Scope> WidenAsync(string investigationId, CancellationToken cancellationToken) =>
        ChangeAsync("investigation", s =>
        {
            var investigation = InvestigationIn(s, investigationId);
            RequireOpen(investigation);
            if (investigation.Scope.Rung >= 2)
            {
                throw new InsightsException(
                    "ask-to-widen",
                    "Nothing in 24 hours or 7 days. Do not widen again on your own: ask the developer whether to go wider (30 days, or the full 90 days), or to check the ID and the service first. Then call set_scope with the range they choose.");
            }

            investigation.Scope.Rung = 2;
            return investigation.Scope;
        }, cancellationToken);

    /// <summary>
    /// Runs read-only KQL on the confirmed scope, saves every row in the investigation's folder and returns them.
    /// Refused before the engineer confirms the scope, for a management command, and beyond the widening ladder.
    /// </summary>
    public async Task<QueryOutcome> RunQueryAsync(
        string investigationId, string title, string query, KqlTarget? target, string? caseId, int? rowCap, string? rerunOf, CancellationToken cancellationToken)
    {
        var investigation = Require(investigationId);
        RequireOpen(investigation);
        if (!investigation.Scope.Confirmed)
        {
            throw new InsightsException(
                "scope-not-confirmed",
                investigation.Scope.Preflight is null
                    ? "State the scope with set_scope first; nothing runs until the developer confirms it."
                    : "The developer has not confirmed the scope. Ask them to confirm it on the page or in the chat; nothing runs before.");
        }

        if (caseId is not null && investigation.Cases.All(c => c.Id != caseId))
        {
            throw new InsightsException("case-not-found", $"The investigation has no case {caseId}.", notFound: true);
        }

        PreparedQuery prepared;
        KqlTarget resolved;
        try
        {
            prepared = KqlQuery.Prepare(query, rowCap ?? KqlQuery.DefaultRowCap);
            resolved = (target ?? investigation.Scope.Target
                ?? throw new InsightsException("no-target", "Name where the query runs: the scope has no workspace for this environment.")).Validated();
        }
        catch (KqlRefusedException exception)
        {
            throw new InsightsException("refused", exception.Message);
        }

        // The engineer confirmed one store; another one, perhaps in another environment, needs their confirm too.
        // A rerun is the engineer's own action, so it may use the store the query first ran on.
        if (rerunOf is null && investigation.Scope.Target is { } confirmed && resolved != confirmed.Validated())
        {
            throw new InsightsException(
                "ask-to-change-target",
                $"The developer confirmed queries on {confirmed.Describe()}, not {resolved.Describe()}. Call set_scope with the new target and ask them to confirm it.");
        }

        var warnings = prepared.Warnings.ToList();
        var timespan = await TimespanAsync(investigation, prepared, resolved, warnings, cancellationToken);
        var evidence = new EvidenceRecord
        {
            Id = NewId("e"),
            Kind = EvidenceKinds.Kql,
            Title = string.IsNullOrWhiteSpace(title) ? "Query" : title.Trim(),
            Route = resolved.Route,
            Target = resolved,
            Environment = EnvironmentOf(resolved, investigation.Scope.Environment),
            Query = query.Trim(),
            Timespan = timespan,
            CaseId = caseId,
            Status = EvidenceStatuses.Running,
            CreatedAt = Now,
            RowCap = Math.Clamp(rowCap ?? KqlQuery.DefaultRowCap, 1, KqlQuery.MaxRowCap),
            Chart = prepared.Chart,
            Ordered = prepared.Ordered,
            Warnings = [.. warnings],
            RerunOf = rerunOf,
        };
        await ChangeAsync("investigation", s =>
        {
            InvestigationIn(s, investigationId).Evidence.Add(evidence);
            return true;
        }, cancellationToken);

        KqlTable table;
        bool capped;
        var file = Path.Combine(investigation.Folder, "evidence", $"{evidence.Id}.json");
        try
        {
            table = await kql.RunAsync(resolved, prepared, timespan, cancellationToken);
            capped = table.Rows.Count > evidence.RowCap || table.Partial is not null;
            if (table.Rows.Count > evidence.RowCap)
            {
                table = table.Take(evidence.RowCap);
            }

            KqlTableFile.Write(file, table);
        }
        catch (Exception exception)
        {
            // Whatever went wrong, the card must not stay "running".
            var throttled = exception is KqlFailedException { Throttled: true };
            var message = exception switch
            {
                OperationCanceledException => "The query was cancelled.",
                ExoException => exception.Message,
                _ => $"The query failed: {exception.Message}",
            };
            await ChangeAsync("investigation", _ =>
            {
                evidence.Status = throttled ? EvidenceStatuses.Stopped : EvidenceStatuses.Failed;
                evidence.Error = message;
                evidence.AsAt = Now;
                return true;
            }, CancellationToken.None);
            throw new InsightsException(throttled ? "throttled" : "query-failed", message);
        }

        if (Checks.Denominator(table, evidence.Chart) is { } denominator)
        {
            warnings.Add(denominator);
        }

        if (table.Partial is { } partial)
        {
            warnings.Add($"The store returned only part of the result: {partial} Narrow the query.");
        }
        else if (capped)
        {
            warnings.Add($"The result hit the row cap of {evidence.RowCap}; more rows exist. Narrow the query or raise rowCap.");
        }

        await ChangeAsync("investigation", s =>
        {
            evidence.Status = EvidenceStatuses.Done;
            evidence.AsAt = Now;
            evidence.RowCount = table.Rows.Count;
            evidence.Capped = capped;
            evidence.DataFile = file;
            evidence.Warnings = warnings;
            var investigation = InvestigationIn(s, investigationId);
            investigation.Phase = Math.Max(investigation.Phase, 3);
            return true;
        }, CancellationToken.None);
        return new QueryOutcome(evidence, table);
    }

    /// <summary>The engineer runs a query again; the agent hears what came back.</summary>
    public async Task<QueryOutcome> RerunAsync(string evidenceId, CancellationToken cancellationToken)
    {
        var (investigation, evidence) = Read(s => EvidenceIn(s, evidenceId));
        if (evidence.Kind != EvidenceKinds.Kql || evidence.Target is null)
        {
            throw new InsightsException("not-rerunnable", "Only a query ExoInvestigate ran can run again; ask the agent to read the service again.");
        }

        var outcome = await RunQueryAsync(investigation.Id, evidence.Title, evidence.Query, evidence.Target, evidence.CaseId, evidence.RowCap, evidence.Id, cancellationToken);
        await NotifyAsync(investigation, "query-rerun", $"The developer reran \"{evidence.Title}\"",
            $"Evidence {outcome.Evidence.Id} reran {evidence.Id}: {outcome.Evidence.RowCount} rows now, {evidence.RowCount} before. Read it with get_rows if it matters.",
            cancellationToken);
        return outcome;
    }

    /// <summary>Saves a service MCP result the agent read: a stream, a state, or any other record.</summary>
    public async Task<EvidenceRecord> AddMcpEvidenceAsync(string investigationId, McpEvidence input, CancellationToken cancellationToken)
    {
        if (!EvidenceKinds.FromAgent.Contains(input.Kind))
        {
            throw new InsightsException("unknown-kind", $"The kind must be one of {string.Join(", ", EvidenceKinds.FromAgent)}, not {input.Kind}.");
        }

        if (input.Environment is not ("prd" or "stg" or "dev"))
        {
            throw new InsightsException("unknown-environment", "Name the environment the result came from: prd, stg or dev, as the gateway's result says.");
        }

        if (input.PersonalData && string.IsNullOrWhiteSpace(input.PersonalDataReason))
        {
            throw new InsightsException("no-reason", "Personal data needs the developer's reason; the service audit-logs the request.");
        }

        var investigation = Require(investigationId);
        RequireOpen(investigation);
        if (input.CaseId is not null && investigation.Cases.All(c => c.Id != input.CaseId))
        {
            throw new InsightsException("case-not-found", $"The investigation has no case {input.CaseId}.", notFound: true);
        }

        var id = NewId("e");
        var raw = await RawResultAsync(input, cancellationToken);
        KqlTable table;
        IReadOnlyList<long> gaps = [];
        try
        {
            using var document = JsonDocument.Parse(raw);
            if (input.Kind == EvidenceKinds.Stream)
            {
                var stream = McpResults.Stream(document.RootElement);
                table = stream.Table;
                gaps = stream.EventNumberGaps;
            }
            else
            {
                table = McpResults.Table(document.RootElement);
            }
        }
        catch (Exception exception) when (exception is JsonException or FormatException or InvalidOperationException)
        {
            throw new InsightsException("unreadable-result", $"ExoInvestigate could not read the result: {exception.Message}");
        }

        var evidenceFolder = Path.Combine(investigation.Folder, "evidence");
        var file = Path.Combine(evidenceFolder, $"{id}.json");
        KqlTableFile.Write(file, table);
        AtomicFile.Write(Path.Combine(evidenceFolder, $"{id}.raw.json"), raw);

        var warnings = new List<string>();
        if (input.Kind == EvidenceKinds.Stream && input.ReachedEnd != true)
        {
            warnings.Add("The read did not reach the end of the stream, so events may be missing after the last one shown.");
        }

        if (gaps.Count > 0)
        {
            warnings.Add($"Event numbers are missing: {string.Join(", ", gaps.Take(10))}{(gaps.Count > 10 ? " and more" : "")}.");
        }

        if (input.PersonalData)
        {
            warnings.Add("Personal data was asked for; the service audit-logged it against the developer.");
        }

        var evidence = new EvidenceRecord
        {
            Id = id,
            Kind = input.Kind,
            Title = string.IsNullOrWhiteSpace(input.Title) ? $"{input.Service} · {input.Tool}" : input.Title.Trim(),
            Route = Routes.McpGateway,
            Service = input.Service,
            Tool = input.Tool,
            Arguments = input.Arguments,
            Environment = input.Environment,
            Query = $"{input.Tool}({input.Arguments ?? ""})",
            CaseId = input.CaseId,
            Status = EvidenceStatuses.Done,
            CreatedAt = Now,
            AsAt = Now,
            RowCount = table.Rows.Count,
            DataFile = file,
            Warnings = warnings,
            Retrieved = input.Kind == EvidenceKinds.Stream ? input.Retrieved ?? table.Rows.Count : null,
            ReachedEnd = input.Kind == EvidenceKinds.Stream ? input.ReachedEnd ?? false : null,
            EventNumberGaps = [.. gaps],
            UpToEventNumber = input.UpToEventNumber,
            PersonalData = input.PersonalData,
            PersonalDataReason = input.PersonalDataReason,
        };
        await ChangeAsync("investigation", s =>
        {
            var investigation = InvestigationIn(s, investigationId);
            investigation.Evidence.Add(evidence);
            investigation.Phase = Math.Max(investigation.Phase, 3);
            return true;
        }, cancellationToken);
        return evidence;
    }

    /// <summary>Saved rows, paged, optionally only those whose <paramref name="column"/> contains <paramref name="contains"/>.</summary>
    public RowsPage Rows(string evidenceId, int offset, int limit, string? column, string? contains)
    {
        var (_, evidence) = Read(s => EvidenceIn(s, evidenceId));
        var table = ReadTable(evidence);
        IEnumerable<JsonElement[]> rows = table.Rows;
        if (!string.IsNullOrEmpty(contains))
        {
            var index = column is null ? -1 : table.IndexOf(column);
            if (column is not null && index < 0)
            {
                throw new InsightsException("unknown-column", $"The result has no column {column}. Its columns are {string.Join(", ", table.Columns.Select(c => c.Name))}.");
            }

            rows = rows.Where(row => index >= 0
                ? KqlTable.Text(row[index]).Contains(contains, StringComparison.OrdinalIgnoreCase)
                : row.Any(cell => KqlTable.Text(cell).Contains(contains, StringComparison.OrdinalIgnoreCase)));
        }

        var matched = rows.ToList();
        var start = Math.Max(0, offset);
        return new RowsPage(evidenceId, table.Rows.Count, matched.Count, start, table.Columns, [.. matched.Skip(start).Take(Math.Clamp(limit, 1, 5000))]);
    }

    /// <summary>Notes on the card that the agent asked for more rows in full than usual.</summary>
    public Task<bool> NoteInlineOverrideAsync(string evidenceId, int rows, CancellationToken cancellationToken) =>
        ChangeAsync("investigation", s => (EvidenceIn(s, evidenceId).Evidence.InlineOverride = rows) >= 0, cancellationToken);

    /// <summary>The saved rows of a piece of evidence; a finished result never changes, so it is read from disk once.</summary>
    public KqlTable ReadTable(EvidenceRecord evidence)
    {
        if (evidence.DataFile is not { } file)
        {
            return KqlTable.Empty;
        }

        return evidence.Status == EvidenceStatuses.Done ? tables.GetOrAdd(file, KqlTableFile.Read) : KqlTableFile.Read(file);
    }

    public Task<EvidenceRecord> SetChartAsync(string evidenceId, string? chart, CancellationToken cancellationToken)
    {
        if (chart is not null && !ChartKinds.All.Contains(chart))
        {
            throw new InsightsException("unknown-chart", $"The chart must be one of {string.Join(", ", ChartKinds.All)}.");
        }

        return ChangeAsync("investigation", s =>
        {
            var (_, evidence) = EvidenceIn(s, evidenceId);
            evidence.Chart = chart;
            var table = ReadTable(evidence);
            evidence.Warnings.Remove(Checks.NoDenominator);
            if (Checks.Denominator(table, chart) is { } warning)
            {
                evidence.Warnings.Add(warning);
            }

            return evidence;
        }, cancellationToken);
    }

    public Task<CaseRecord> AddCaseAsync(string investigationId, string title, IReadOnlyList<LinkedId> ids, string? note, string foundBy, CancellationToken cancellationToken) =>
        ChangeAsync("investigation", s =>
        {
            var investigation = InvestigationIn(s, investigationId);
            RequireOpen(investigation);
            var added = new CaseRecord
            {
                Id = NewId("c"),
                Title = string.IsNullOrWhiteSpace(title) ? $"Case {investigation.Cases.Count + 1}" : title.Trim(),
                Ids = [.. ids.Where(i => !string.IsNullOrWhiteSpace(i.Value))],
                Note = note,
                FoundBy = foundBy,
                StartedWith = investigation.Cases.Count == 0,
            };
            investigation.Cases.Add(added);
            return added;
        }, cancellationToken);

    public Task<CaseRecord> UpdateCaseAsync(string caseId, string? title, IReadOnlyList<LinkedId>? ids, string? note, CancellationToken cancellationToken) =>
        ChangeAsync("investigation", s =>
        {
            var (investigation, found) = CaseIn(s, caseId);
            RequireOpen(investigation);
            if (!string.IsNullOrWhiteSpace(title))
            {
                found.Title = title.Trim();
            }

            if (ids is not null)
            {
                found.Ids = [.. found.Ids.Concat(ids).Where(i => !string.IsNullOrWhiteSpace(i.Value)).DistinctBy(i => (i.Name, i.Value))];
            }

            if (note is not null)
            {
                found.Note = note;
            }

            return found;
        }, cancellationToken);

    /// <summary>Adds a finding. The engineer's own findings tell the agent, which then adds the evidence.</summary>
    public async Task<FindingRecord> AddFindingAsync(
        string investigationId, string statement, IReadOnlyList<string> evidenceIds, string? caseId, string? explanation, string? anomaly, string authorKind, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(statement))
        {
            throw new InsightsException("empty-statement", "A finding is one short statement, such as 'Docking callbacks failed for 14 minutes after the 10:02 deploy'.");
        }

        var finding = await ChangeAsync("investigation", s =>
        {
            var investigation = InvestigationIn(s, investigationId);
            RequireOpen(investigation);
            RequireEvidence(investigation, evidenceIds);
            if (caseId is not null && investigation.Cases.All(c => c.Id != caseId))
            {
                throw new InsightsException("case-not-found", $"The investigation has no case {caseId}.", notFound: true);
            }

            var added = new FindingRecord
            {
                Id = NewId("f"),
                Statement = statement.Trim(),
                AuthorKind = authorKind,
                EvidenceIds = [.. evidenceIds.Distinct()],
                CaseId = caseId,
                Explanation = explanation,
                Anomaly = anomaly,
                CreatedAt = Now,
                UpdatedAt = Now,
            };
            investigation.Findings.Add(added);
            investigation.Phase = Math.Max(investigation.Phase, 5);
            return added;
        }, cancellationToken);

        if (authorKind == AuthorKinds.Developer)
        {
            await NotifyAsync(Require(investigationId), "finding-added", "The developer added a finding",
                $"Finding {finding.Id}: \"{finding.Statement}\"{(finding.EvidenceIds.Count > 0 ? $", on evidence {string.Join(", ", finding.EvidenceIds)}" : "")}. " +
                "Look into it and link the evidence that backs or rejects it with update_finding.", cancellationToken);
        }

        return finding;
    }

    /// <summary>
    /// The agent changes a finding. It may never confirm or reject one; changing what a decided finding says opens it
    /// again, because the engineer decided on other words.
    /// </summary>
    public Task<FindingRecord> AgentUpdateFindingAsync(
        string findingId, string? statement, IReadOnlyList<string>? addEvidence, string? explanation, string? status, bool? readyForReview, bool? inReport, CancellationToken cancellationToken)
    {
        if (status is not (null or FindingStatuses.Open or FindingStatuses.Inconclusive))
        {
            throw new InsightsException(
                "developer-only",
                "Only the developer confirms or rejects a finding, on the page. Set readyForReview when you think the evidence is enough.");
        }

        return ChangeAsync("investigation", s =>
        {
            var (investigation, finding) = FindingIn(s, findingId);
            RequireOpen(investigation);
            if (status is not null && status != finding.Status && finding.StatusBy == AuthorKinds.Developer)
            {
                throw new InsightsException(
                    "developer-decided",
                    $"The developer set this finding to {finding.Status}; only they change that. Tell them what you found in a thread on it.");
            }

            var changed = false;
            if (!string.IsNullOrWhiteSpace(statement) && statement.Trim() != finding.Statement)
            {
                finding.Statement = statement.Trim();
                changed = true;
            }

            if (addEvidence is { Count: > 0 })
            {
                RequireEvidence(investigation, addEvidence);
                var merged = finding.EvidenceIds.Concat(addEvidence).Distinct().ToList();
                changed |= merged.Count > finding.EvidenceIds.Count;
                finding.EvidenceIds = merged;
            }

            // The engineer decided on other words or other proof, so the finding is theirs to decide again.
            if (changed && finding.Status is FindingStatuses.Confirmed or FindingStatuses.Rejected)
            {
                finding.Status = FindingStatuses.Open;
                finding.StatusBy = AuthorKinds.Agent;
            }

            if (explanation is not null)
            {
                finding.Explanation = explanation;
            }

            if (status is not null && status != finding.Status)
            {
                finding.Status = status;
                finding.StatusBy = AuthorKinds.Agent;
            }

            if (readyForReview is { } ready)
            {
                finding.ReadyForReview = ready;
            }

            if (inReport is { } include)
            {
                SetInReport(investigation, finding, include);
            }

            finding.UpdatedAt = Now;
            return finding;
        }, cancellationToken);
    }

    /// <summary>The engineer decides a finding: confirmed, rejected, inconclusive or open again. A confirmed one joins the report.</summary>
    public async Task<FindingRecord> DecideFindingAsync(string findingId, string? status, bool? inReport, CancellationToken cancellationToken)
    {
        if (status is not null && !FindingStatuses.All.Contains(status))
        {
            throw new InsightsException("unknown-status", $"The status must be one of {string.Join(", ", FindingStatuses.All)}.");
        }

        var before = Read(s => FindingIn(s, findingId).Finding.Status);
        var (investigation, finding) = await ChangeAsync("investigation", s =>
        {
            var (investigation, finding) = FindingIn(s, findingId);
            RequireOpen(investigation);
            if (status is not null)
            {
                finding.Status = status;
                finding.StatusBy = AuthorKinds.Developer;
                finding.ReadyForReview = false;
                if (status == FindingStatuses.Confirmed && inReport is null)
                {
                    SetInReport(investigation, finding, true);
                }
            }

            if (inReport is { } include)
            {
                SetInReport(investigation, finding, include);
            }

            finding.UpdatedAt = Now;
            return (investigation, finding);
        }, cancellationToken);

        if (status is not null && status != before)
        {
            await NotifyAsync(investigation, $"finding-{status}", $"The developer set a finding to {status}",
                $"Finding {finding.Id}: \"{finding.Statement}\" is now {status}.", cancellationToken);
        }

        return finding;
    }

    /// <summary>The findings in the report, in the order the engineer wants the story told.</summary>
    public Task ReorderReportAsync(string investigationId, IReadOnlyList<string> order, CancellationToken cancellationToken) =>
        ChangeAsync("investigation", s =>
        {
            var investigation = InvestigationIn(s, investigationId);
            var known = investigation.ReportOrder.ToHashSet();
            var ordered = order.Where(known.Contains).Distinct().ToList();
            investigation.ReportOrder.Clear();
            investigation.ReportOrder.AddRange(ordered.Concat(known.Except(ordered)));
            return true;
        }, cancellationToken);

    public Task SetReportSectionAsync(string investigationId, string section, string text, CancellationToken cancellationToken)
    {
        if (!ReportSections.All.Contains(section))
        {
            throw new InsightsException("unknown-section", $"The section must be one of {string.Join(", ", ReportSections.All)}.");
        }

        return ChangeAsync("investigation", s =>
        {
            var investigation = InvestigationIn(s, investigationId);
            RequireOpen(investigation);
            investigation.ReportSections[section] = text.Trim();
            investigation.Phase = Math.Max(investigation.Phase, 6);
            return true;
        }, cancellationToken);
    }

    public Task SetOverviewAsync(string investigationId, string text, CancellationToken cancellationToken) =>
        ChangeAsync("investigation", s =>
        {
            var investigation = InvestigationIn(s, investigationId);
            investigation.Overview = text.Trim();
            investigation.OverviewAt = Now;
            return true;
        }, cancellationToken);

    public async Task SetPhaseAsync(string investigationId, int phase, CancellationToken cancellationToken)
    {
        if (phase is < 1 or > 7)
        {
            throw new InsightsException("unknown-phase", "The phase is 1 to 7, as in the investigation skill.");
        }

        await ChangeAsync("investigation", s => InvestigationIn(s, investigationId).Phase = phase, cancellationToken);
        Session.AddContext(ContextOf(Require(investigationId)));
    }

    public Task<TimelineEventRecord> AddTimelineEventAsync(
        string investigationId, DateTimeOffset at, string lane, string label, string kind, string? evidenceId, CancellationToken cancellationToken)
    {
        if (kind is not ("deadLetter" or "deploy" or "note"))
        {
            throw new InsightsException("unknown-kind", "The kind must be deadLetter, deploy or note.");
        }

        return ChangeAsync("investigation", s =>
        {
            var investigation = InvestigationIn(s, investigationId);
            if (evidenceId is not null)
            {
                RequireEvidence(investigation, [evidenceId]);
            }

            var added = new TimelineEventRecord { Id = NewId("m"), At = at, Lane = lane, Label = label.Trim(), Kind = kind, EvidenceId = evidenceId };
            investigation.TimelineEvents.Add(added);
            investigation.Phase = Math.Max(investigation.Phase, 4);
            return added;
        }, cancellationToken);
    }

    /// <summary>Proposes next steps; the agent's steps that change things wait for the engineer's confirm.</summary>
    public Task<IReadOnlyList<NextStep>> ProposeNextStepsAsync(
        string investigationId, IReadOnlyList<(string Text, bool ChangesThings)> steps, string proposedBy, CancellationToken cancellationToken) =>
        ChangeAsync("investigation", s =>
        {
            var investigation = InvestigationIn(s, investigationId);
            var added = steps.Where(p => !string.IsNullOrWhiteSpace(p.Text)).Select(p => new NextStep
            {
                Id = NewId("s"),
                Text = p.Text.Trim(),
                ChangesThings = p.ChangesThings,
                Confirmed = proposedBy == AuthorKinds.Developer,
                ProposedBy = proposedBy,
            }).ToList();
            investigation.NextSteps.AddRange(added);
            investigation.Phase = 7;
            return (IReadOnlyList<NextStep>)added;
        }, cancellationToken);

    public async Task UpdateNextStepAsync(string investigationId, string stepId, bool? confirmed, string? text, CancellationToken cancellationToken)
    {
        var (investigation, step) = await ChangeAsync("investigation", s =>
        {
            var investigation = InvestigationIn(s, investigationId);
            var step = StepIn(investigation, stepId);
            if (confirmed is { } value)
            {
                step.Confirmed = value;
            }

            if (!string.IsNullOrWhiteSpace(text))
            {
                step.Text = text.Trim();
            }

            return (investigation, step);
        }, cancellationToken);

        if (confirmed == true)
        {
            await NotifyAsync(investigation, "next-step-confirmed", "The developer confirmed a next step",
                $"Next step {step.Id}: \"{step.Text}\" is confirmed. Do it, then call mark_next_step_done.", cancellationToken);
        }
    }

    public Task RemoveNextStepAsync(string investigationId, string stepId, CancellationToken cancellationToken) =>
        ChangeAsync("investigation", s =>
        {
            var investigation = InvestigationIn(s, investigationId);
            StepIn(investigation, stepId);
            return investigation.NextSteps.RemoveAll(x => x.Id == stepId);
        }, cancellationToken);

    public Task<NextStep> MarkNextStepDoneAsync(string investigationId, string stepId, string? note, CancellationToken cancellationToken) =>
        ChangeAsync("investigation", s =>
        {
            var step = StepIn(InvestigationIn(s, investigationId), stepId);
            if (!step.MayRun)
            {
                throw new InsightsException("not-confirmed", "The developer has not confirmed this step. Ask them first; only they can confirm it, on the page.");
            }

            step.Done = true;
            step.DoneNote = note;
            return step;
        }, cancellationToken);

    /// <summary>The report as it would export now, redacted.</summary>
    public (string Markdown, int Redacted) ReportPreview(string investigationId, ReportOptions reportOptions) =>
        Read(s => Report.Write(InvestigationIn(s, investigationId), s.Conversation.Threads, reportOptions));

    /// <summary>The engineer finishes the investigation: the redacted report is written to its folder and the agent is told.</summary>
    public async Task<InvestigationRecord> FinishAsync(string investigationId, string outcome, ReportOptions reportOptions, CancellationToken cancellationToken)
    {
        if (outcome is not ("resolved" or "inconclusive"))
        {
            throw new InsightsException("unknown-outcome", "The outcome is resolved (root cause found) or inconclusive.");
        }

        var investigation = await ChangeAsync("investigation", s =>
        {
            var investigation = InvestigationIn(s, investigationId);
            investigation.Outcome = outcome;
            investigation.FinishedAt = Now;
            var (markdown, _) = Report.Write(investigation, s.Conversation.Threads, reportOptions);
            var file = Path.Combine(investigation.Folder, "report.md");
            AtomicFile.Write(file, markdown);
            investigation.ReportFile = file;
            investigation.Phase = 7;
            return investigation;
        }, cancellationToken);
        Session.AddContext(ContextOf(investigation));
        await NotifyAsync(investigation, "finished", "The developer finished the investigation",
            $"Outcome: {(outcome == "resolved" ? "root cause found" : "inconclusive")}. The redacted report is at {investigation.ReportFile}. " +
            "Offer the next steps with propose_next_steps: update the work item, and save the report to the repo's docs/investigations/. " +
            "Both change things, so they wait for the developer's confirm on the page.", cancellationToken);
        return investigation;
    }

    public async Task ReopenAsync(string investigationId, CancellationToken cancellationToken)
    {
        await ChangeAsync("investigation", s =>
        {
            var investigation = InvestigationIn(s, investigationId);
            investigation.Outcome = null;
            investigation.FinishedAt = null;
            return true;
        }, cancellationToken);
        Session.AddContext(ContextOf(Require(investigationId)));
    }

    /// <summary>Keeps a query that helped against its service, so the next investigation of the service offers it first.</summary>
    public Task<SavedQuery> SaveQueryAsync(string service, string title, string query, string route, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(service))
        {
            throw new InsightsException("no-service", "A saved query belongs to a service; name it.");
        }

        if (!Routes.Kql.Contains(route))
        {
            throw new InsightsException("unknown-route", $"The route must be one of {string.Join(", ", Routes.Kql)}.");
        }

        var saved = queries.Change(all =>
        {
            var existing = all.FirstOrDefault(q => q.Service.Equals(service, StringComparison.OrdinalIgnoreCase) && q.Query == query.Trim());
            if (existing is not null)
            {
                return existing;
            }

            var added = new SavedQuery { Id = NewId("q"), Service = service.Trim(), Title = title.Trim(), Query = query.Trim(), Route = route, SavedAt = Now };
            all.Add(added);
            return added;
        });
        Session.Conversation.Changed("saved-queries");
        return Task.FromResult(saved);
    }

    public Task<SavedQuery> SaveEvidenceQueryAsync(string evidenceId, CancellationToken cancellationToken)
    {
        var (investigation, evidence) = Read(s => EvidenceIn(s, evidenceId));
        if (evidence.Kind != EvidenceKinds.Kql)
        {
            throw new InsightsException("not-a-query", "Only a KQL query can be saved for its service.");
        }

        return SaveQueryAsync(investigation.Scope.Service ?? "", evidence.Title, evidence.Query, evidence.Route, cancellationToken);
    }

    public Task RemoveSavedQueryAsync(string queryId, CancellationToken cancellationToken)
    {
        queries.Change(all => all.RemoveAll(q => q.Id == queryId));
        Session.Conversation.Changed("saved-queries");
        return Task.CompletedTask;
    }

    public IReadOnlyList<SavedQuery> SavedQueriesFor(string? service) =>
        service is null ? [] : [.. queries.All().Where(q => q.Service.Equals(service, StringComparison.OrdinalIgnoreCase))];

    public InvestigationView View(string investigationId, string? caseId = null)
    {
        var (investigation, waiting) = Read(s => (InvestigationIn(s, investigationId), WaitingForYou(s, investigationId)));
        var savedQueries = SavedQueriesFor(investigation.Scope.Service);
        return Read(s =>
        {
            var (level, line) = InsightsViews.StatusOf(investigation, waiting);
            return new InvestigationView(
                investigation.Id,
                investigation.Title,
                investigation.Kind,
                InvestigationKinds.Label(investigation.Kind),
                investigation.StartedFrom,
                investigation.Folder,
                investigation.CreatedAt,
                investigation.Phase,
                investigation.Overview,
                investigation.OverviewAt,
                InsightsViews.ScopeOf(investigation.Scope),
                [.. investigation.Cases.Select(c => new CaseView(c.Id, c.Title, c.Ids, c.Note, c.FoundBy, c.StartedWith))],
                [.. investigation.Evidence.Select(InsightsViews.EvidenceOf)],
                [.. investigation.Findings.Select(f => InsightsViews.FindingOf(f, investigation.Evidence))],
                Timeline.Build(investigation, ReadTable, caseId),
                new ReportView(investigation.ReportSections, [.. Report.InReport(investigation).Select(f => f.Id)], investigation.Outcome, investigation.FinishedAt, investigation.ReportFile),
                [.. investigation.NextSteps.Select(InsightsViews.NextStepOf)],
                [.. savedQueries.Select(InsightsViews.SavedQueryOf)],
                InsightsViews.WarningsOf(investigation),
                level,
                line);
        });
    }

    public TimelineView TimelineOf(string investigationId, string? caseId) => Read(s => Timeline.Build(InvestigationIn(s, investigationId), ReadTable, caseId));

    public InvestigationContextView ContextView(InvestigationRecord investigation)
    {
        var waiting = Read(s => WaitingForYou(s, investigation.Id));
        var (level, line) = Read(_ => InsightsViews.StatusOf(investigation, waiting));
        return Read(_ => new InvestigationContextView(
            investigation.Id,
            "investigation",
            investigation.Title,
            investigation.Folder,
            level,
            line,
            investigation.Kind,
            investigation.Scope.Environment,
            investigation.Phase,
            investigation.Cases.Count,
            investigation.Findings.Count,
            investigation.Findings.Count(f => f.Status == FindingStatuses.Confirmed),
            investigation.Evidence.Count,
            investigation.Finished));
    }

    public SessionView SessionView() =>
        new(Session.Id, Session.Closed, Session.AgentWaiting, [.. Investigations.OrderByDescending(i => i.CreatedAt).Select(ContextView)], Session.Finished);

    public ValueTask DisposeAsync()
    {
        if (!TakenOver)
        {
            ToolClaim.Release(ClaimPath);
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>The scope in one line, as the confirm card and the agent read it.</summary>
    public static string ScopeLine(Scope scope) =>
        string.Join(" · ", new[]
        {
            $"environment {scope.Environment}",
            scope.Service is null ? null : $"service {scope.Service}",
            scope.StreamId is null ? null : $"ID {scope.StreamId}",
            scope.Target?.Describe(),
            scope.TimeLabel,
        }.OfType<string>());

    /// <summary>
    /// The time the store applies on top of the query: the scope's range, or the query's own <c>ago()</c> when wider.
    /// The query may widen 24 hours to 7 days on its own; wider needs the engineer, as the widening ladder says.
    /// </summary>
    private async Task<string?> TimespanAsync(InvestigationRecord investigation, PreparedQuery query, KqlTarget target, List<string> warnings, CancellationToken cancellationToken)
    {
        var scope = investigation.Scope;
        var adx = target.Route == Routes.Adx;
        if (adx && !query.HasTimeFilter)
        {
            throw new InsightsException(
                "needs-time-filter",
                "ADX has no time window of its own, so a query without a time filter reads the whole database. Add a filter such as `where TimeGenerated > ago(24h)` on the table's time column.");
        }

        if (scope.Rung >= 3 && scope.From is { } from)
        {
            var to = scope.To ?? time.GetUtcNow();
            if (query.AgoRange is { } wide && Now - from.UtcDateTime < wide - TimeSpan.FromHours(1))
            {
                warnings.Add($"The query reads ago({Sampling.Format(wide)}), but only the scope's range is read, {scope.TimeLabel}.");
            }

            if (query.FixedDates.Any(d => d < from - TimeSpan.FromHours(1) || d > to + TimeSpan.FromHours(1)))
            {
                warnings.Add($"The query names dates outside the scope's range, {scope.TimeLabel}. {(adx ? "ADX reads them anyway; check the developer meant that." : "Only the scope's range is read.")}");
            }

            return adx ? null : $"{from.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}/{to.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}";
        }

        // Below rung 3 the range must be readable from the query, or the ladder could be climbed without the engineer.
        if (query.UnreadableTime || query.FixedDates.Count > 0 || (query.HasTimeFilter && query.AgoRange is null))
        {
            throw new InsightsException(
                "ask-for-window",
                "ExoInvestigate cannot read the query's time range from it: it uses fixed dates, now(), or ago() of a value. Use ago() with a literal such as ago(24h), or ask the developer for the window and call set_scope with rung 3, from and to.");
        }

        var range = Rungs.Range(scope.Rung) ?? TimeSpan.FromDays(7);
        if (query.AgoRange is { } ago && ago > range)
        {
            if (ago > TimeSpan.FromDays(7))
            {
                throw new InsightsException(
                    "ask-to-widen",
                    $"The query reads ago({Sampling.Format(ago)}), wider than 7 days. Ask the developer first, then call set_scope with the range they choose.");
            }

            await ChangeAsync("investigation", _ => scope.Rung = 2, cancellationToken);
            warnings.Add("Widened from 24 hours to 7 days, the next rung of the ladder.");
            range = ago;
        }

        if (!query.HasTimeFilter)
        {
            warnings.Add($"Bounded by the scope's range, {Rungs.Label(scope.Rung)}.");
        }

        // A little more than the query asks for, so the store's own window never clips the query's.
        return adx ? null : System.Xml.XmlConvert.ToString((query.AgoRange ?? range) + TimeSpan.FromHours(1));
    }

    private string EnvironmentOf(KqlTarget target, string fallback) =>
        target.Route == Routes.LogAnalytics && options.Workspaces.FirstOrDefault(w => string.Equals(w.Value, target.Workspace, StringComparison.OrdinalIgnoreCase)) is { Key: { } environment }
            ? environment
            : fallback;

    private async Task<string> RawResultAsync(McpEvidence input, CancellationToken cancellationToken)
    {
        if (input.DumpFile is { Length: > 0 } dump)
        {
            if (!File.Exists(dump))
            {
                throw new InsightsException("dump-not-found", $"There is no file {dump}.", notFound: true);
            }

            return await File.ReadAllTextAsync(dump, cancellationToken);
        }

        return input.Result is { } result ? result.GetRawText() : throw new InsightsException("no-result", "Send the result, or the dump file it was written to.");
    }

    private Task NotifyAsync(InvestigationRecord investigation, string kind, string title, string body, CancellationToken cancellationToken) =>
        TakenOver ? Task.CompletedTask : Session.Conversation.NotifyAgentAsync(investigation.Id, kind, title, body, cancellationToken);

    private static int WaitingForYou(InsightsState current, string investigationId) =>
        current.Conversation.Threads.Count(t => t.ContextId == investigationId && !t.Resolved && t.Comments.LastOrDefault()?.AuthorKind == AuthorKinds.Agent);

    private static void SetInReport(InvestigationRecord investigation, FindingRecord finding, bool include)
    {
        finding.InReport = include;
        if (include && !investigation.ReportOrder.Contains(finding.Id))
        {
            investigation.ReportOrder.Add(finding.Id);
        }
        else if (!include)
        {
            investigation.ReportOrder.Remove(finding.Id);
        }
    }

    private static void RequireEvidence(InvestigationRecord investigation, IEnumerable<string> evidenceIds)
    {
        var missing = evidenceIds.Where(id => investigation.Evidence.All(e => e.Id != id)).ToList();
        if (missing.Count > 0)
        {
            throw new InsightsException("evidence-not-found", $"The investigation has no evidence {string.Join(", ", missing)}.", notFound: true);
        }
    }

    private static void RequireOpen(InvestigationRecord investigation)
    {
        if (investigation.Finished)
        {
            throw new InsightsException("finished", "The investigation is finished. The developer can reopen it on the Report tab.");
        }
    }

    /// <summary>A query that was running when the process stopped never finishes, so it shows as failed.</summary>
    private static void StopInterrupted(InsightsState current)
    {
        foreach (var evidence in current.Investigations.SelectMany(i => i.Evidence).Where(e => e.Status == EvidenceStatuses.Running))
        {
            evidence.Status = EvidenceStatuses.Failed;
            evidence.Error = "ExoInvestigate stopped while the query ran. Run it again.";
        }
    }

    private static InvestigationRecord InvestigationIn(InsightsState current, string investigationId) =>
        current.Investigations.FirstOrDefault(i => i.Id == investigationId)
        ?? throw new InsightsException("investigation-not-found", $"There is no investigation {investigationId}. Call open_investigation first.", notFound: true);

    private static (InvestigationRecord Investigation, EvidenceRecord Evidence) EvidenceIn(InsightsState current, string evidenceId)
    {
        foreach (var investigation in current.Investigations)
        {
            if (investigation.Evidence.FirstOrDefault(e => e.Id == evidenceId) is { } evidence)
            {
                return (investigation, evidence);
            }
        }

        throw new InsightsException("evidence-not-found", $"There is no evidence {evidenceId}.", notFound: true);
    }

    private static (InvestigationRecord Investigation, FindingRecord Finding) FindingIn(InsightsState current, string findingId)
    {
        foreach (var investigation in current.Investigations)
        {
            if (investigation.Findings.FirstOrDefault(f => f.Id == findingId) is { } finding)
            {
                return (investigation, finding);
            }
        }

        throw new InsightsException("finding-not-found", $"There is no finding {findingId}.", notFound: true);
    }

    private static (InvestigationRecord Investigation, CaseRecord Case) CaseIn(InsightsState current, string caseId)
    {
        foreach (var investigation in current.Investigations)
        {
            if (investigation.Cases.FirstOrDefault(c => c.Id == caseId) is { } found)
            {
                return (investigation, found);
            }
        }

        throw new InsightsException("case-not-found", $"There is no case {caseId}.", notFound: true);
    }

    private static NextStep StepIn(InvestigationRecord investigation, string stepId) =>
        investigation.NextSteps.FirstOrDefault(x => x.Id == stepId)
        ?? throw new InsightsException("step-not-found", $"The investigation has no next step {stepId}.", notFound: true);

    private static ExoContextInfo ContextOf(InvestigationRecord investigation) =>
        new(investigation.Id, "investigation", investigation.Title, investigation.Folder,
        [
            new("environment", investigation.Scope.Environment),
            .. investigation.Scope.Service is { } service ? [new KeyValuePair<string, string>("service", service)] : Array.Empty<KeyValuePair<string, string>>(),
            .. investigation.Scope.StreamId is { } stream ? [new KeyValuePair<string, string>("id", stream)] : Array.Empty<KeyValuePair<string, string>>(),
        ]);

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    private static string NewId(string prefix) => $"{prefix}{Guid.NewGuid():N}"[..9];

    private T Read<T>(Func<InsightsState, T> read) => Session.Conversation.ReadAsync(_ => read(state), CancellationToken.None).GetAwaiter().GetResult();

    private Task<T> ChangeAsync<T>(string what, Func<InsightsState, T> change, CancellationToken cancellationToken)
    {
        // A change saves the whole state, so a session that was taken over must stop before it overwrites the new holder's.
        CheckClaim();
        return TakenOver
            ? throw new InsightsException("held-by-other-session", "Another session took ExoInvestigate over; this one changes nothing more.")
            : Session.Conversation.ChangeAsync(what, _ => change(state), cancellationToken);
    }
}
