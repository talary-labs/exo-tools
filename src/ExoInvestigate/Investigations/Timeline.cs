using ExoInvestigate.Kql;

namespace ExoInvestigate.Investigations;

/// <summary>Builds the timeline: one lane per service from the rows read, one per event stream, and the markers.</summary>
public static class Timeline
{
    public const int PointsPerLane = 300;

    /// <summary>More lanes than this cannot be read side by side; the rest are counted, not drawn.</summary>
    public const int MaxLanes = 12;

    private static readonly string[] RoleColumns = ["AppRoleName", "cloud_RoleName"];
    private static readonly string[] LabelColumns = ["Name", "name", "eventType", "ExceptionType", "type", "OperationName", "operation_Name", "Message", "message"];
    private static readonly string[] VersionColumns = ["AppVersion", "application_Version"];

    /// <param name="read">Reads the saved rows of a piece of evidence.</param>
    /// <param name="caseId">Only the evidence and markers of this case, when given.</param>
    public static TimelineView Build(InvestigationRecord investigation, Func<EvidenceRecord, KqlTable> read, string? caseId = null)
    {
        var lanes = new Dictionary<string, (string Kind, List<TimelinePoint> Points)>();
        var markers = new List<TimelineMarker>();
        var evidence = investigation.Evidence
            .Where(e => e.Status == EvidenceStatuses.Done && (caseId is null || e.CaseId == caseId))
            .ToList();

        foreach (var item in evidence)
        {
            // Charts are counts over time, not events, so they stay on their own cards.
            if (item.Kind == EvidenceKinds.State || item.Chart is ChartKinds.Time or ChartKinds.Bar or ChartKinds.Pie or ChartKinds.Number)
            {
                continue;
            }

            var table = read(item);
            var time = table.TimeColumn();
            if (time < 0 || table.Rows.Count == 0)
            {
                continue;
            }

            markers.AddRange(Deploys(item, table, time));
            if (item.Kind == EvidenceKinds.Stream)
            {
                var number = table.IndexOf("eventNumber");
                Add(lanes, $"{item.Service ?? item.Title} stream", "stream", table.Rows
                    .Select(row => KqlTable.Time(row[time]) is { } at
                        ? new TimelinePoint(at, KqlTable.Text(row[table.IndexOf("eventType")]), null, item.Id, number >= 0 ? (long?)KqlTable.Number(row[number]) : null, false)
                        : null));
                continue;
            }

            // A summary row stands for many events, so it gives deploy markers but no points.
            if (item.Query.Contains("summarize", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var role = RoleColumns.Select(table.IndexOf).FirstOrDefault(i => i >= 0, -1);
            var label = LabelColumns.Select(table.IndexOf).FirstOrDefault(i => i >= 0, -1);
            foreach (var group in table.Rows.GroupBy(row => role >= 0 ? KqlTable.Text(row[role]) : item.Title))
            {
                Add(lanes, group.Key.Length == 0 ? item.Title : group.Key, "service", group.Select(row => KqlTable.Time(row[time]) is { } at
                    ? new TimelinePoint(at, label >= 0 ? Shorten(KqlTable.Text(row[label])) : item.Title, item.Title, item.Id, null, Sampling.IsError(table, row))
                    : null));
            }
        }

        // Deploys of services the investigation does not look at would bury the ones that matter.
        markers.RemoveAll(m => m.Kind == "deploy" && m.Lane is { } lane && !lanes.ContainsKey(lane) && !SameService(lane, investigation.Scope.Service));
        markers = MergeDeploys(markers);
        markers.AddRange(investigation.TimelineEvents
            .Where(e => caseId is null || e.EvidenceId is null || evidence.Any(x => x.Id == e.EvidenceId))
            .Select(e => new TimelineMarker(e.Id, e.At, e.Label, e.Kind, e.Lane)));

        // The lanes that matter most first: the service under investigation, then those with the most errors, then the busiest.
        var ranked = lanes
            .OrderByDescending(l => l.Value.Kind == "stream" || SameService(l.Key, investigation.Scope.Service))
            .ThenByDescending(l => l.Value.Points.Count(p => p.Error))
            .ThenByDescending(l => l.Value.Points.Count)
            .ToList();
        var built = ranked
            .Take(MaxLanes)
            .Select(lane =>
            {
                var points = lane.Value.Points.OrderBy(p => p.At).ToList();
                return new TimelineLane(lane.Key, lane.Value.Kind, Thin(points), Math.Max(0, points.Count - PointsPerLane));
            })
            .OrderBy(l => l.Kind == "stream" ? 1 : 0)
            .ThenBy(l => l.Points.FirstOrDefault()?.At ?? DateTimeOffset.MaxValue)
            .ToList();

        var times = built.SelectMany(l => l.Points.Select(p => p.At)).Concat(markers.Select(m => m.At)).ToList();
        var from = investigation.Scope.Rung >= 3 && investigation.Scope.From is { } start ? start : times.Count > 0 ? times.Min() : (DateTimeOffset?)null;
        var to = investigation.Scope.Rung >= 3 && investigation.Scope.To is { } end ? end : times.Count > 0 ? times.Max() : (DateTimeOffset?)null;
        return new TimelineView(from, to, built, [.. markers.OrderBy(m => m.At).DistinctBy(m => (m.At, m.Label))], Math.Max(0, ranked.Count - MaxLanes));
    }

    /// <summary>A marker where each new version of a service first shows in the rows.</summary>
    public static IEnumerable<TimelineMarker> Deploys(EvidenceRecord evidence, KqlTable table, int time)
    {
        var version = VersionColumns.Select(table.IndexOf).FirstOrDefault(i => i >= 0, -1);
        if (version < 0)
        {
            yield break;
        }

        var role = RoleColumns.Select(table.IndexOf).FirstOrDefault(i => i >= 0, -1);
        var firsts = table.Rows
            .Select(row => (Version: KqlTable.Text(row[version]), Role: role >= 0 ? KqlTable.Text(row[role]) : null, At: KqlTable.Time(row[time])))
            .Where(x => x.At is not null && x.Version.Length > 0)
            .GroupBy(x => (x.Role, x.Version))
            .Select(g => g.MinBy(x => x.At)!)
            .GroupBy(x => x.Role)
            .SelectMany(g => g.OrderBy(x => x.At).Skip(1));
        foreach (var (name, role2, at) in firsts)
        {
            // One version can reach several roles, so the role is part of the id.
            yield return new TimelineMarker($"{evidence.Id}:{role2}:{name}", at!.Value, $"{name} deployed", "deploy", role2);
        }
    }

    /// <summary>One marker for a version that reached several services within ten minutes, saying how many.</summary>
    public static List<TimelineMarker> MergeDeploys(IEnumerable<TimelineMarker> markers)
    {
        var merged = new List<(TimelineMarker Marker, int Services)>();
        foreach (var marker in markers.OrderBy(m => m.At))
        {
            var index = marker.Kind == "deploy"
                ? merged.FindLastIndex(m => m.Marker.Kind == "deploy" && m.Marker.Label == marker.Label && marker.At - m.Marker.At <= TimeSpan.FromMinutes(10))
                : -1;
            if (index < 0)
            {
                merged.Add((marker, 1));
            }
            else
            {
                merged[index] = (merged[index].Marker with { Lane = null }, merged[index].Services + 1);
            }
        }

        return [.. merged.Select(m => m.Services == 1 ? m.Marker : m.Marker with { Label = $"{m.Marker.Label} ({m.Services} services)" })];
    }

    private static void Add(Dictionary<string, (string Kind, List<TimelinePoint> Points)> lanes, string name, string kind, IEnumerable<TimelinePoint?> points)
    {
        if (!lanes.TryGetValue(name, out var lane))
        {
            lanes[name] = lane = (kind, []);
        }

        lane.Points.AddRange(points.OfType<TimelinePoint>());
    }

    /// <summary>At most <see cref="PointsPerLane"/> points: every error first, the rest spread over the time.</summary>
    private static IReadOnlyList<TimelinePoint> Thin(List<TimelinePoint> points)
    {
        if (points.Count <= PointsPerLane)
        {
            return points;
        }

        var errors = points.Where(p => p.Error).Take(PointsPerLane / 2).ToList();
        var rest = points.Where(p => !p.Error).ToList();
        var room = PointsPerLane - errors.Count;
        var spread = Enumerable.Range(0, room).Select(i => rest[(int)((long)i * rest.Count / room)]);
        return [.. errors.Concat(spread).Distinct().OrderBy(p => p.At)];
    }

    /// <summary>
    /// True when a role name belongs to the service, as <c>contoso-fleet-docksettings-subscriber</c> and
    /// <c>Contoso.Fleet.DockSettings.AsbSubscriber</c> both belong to <c>Contoso.Fleet.DockSettings</c>.
    /// </summary>
    public static bool SameService(string role, string? service)
    {
        if (string.IsNullOrWhiteSpace(service))
        {
            return false;
        }

        static string Plain(string text) => new([.. text.ToLowerInvariant().Where(char.IsLetterOrDigit)]);

        // A role may leave out the company prefix of a three-part name, as Crews.Boarding does.
        var parts = service.Split('.');
        string[] names = parts.Length >= 3 ? [service, string.Join('.', parts[1..])] : [service];
        var plainRole = Plain(role);
        return names.Select(Plain).Any(name => name.Length > 0 && plainRole.Contains(name, StringComparison.Ordinal));
    }

    private static string Shorten(string text) => text.Length <= 60 ? text : $"{text[..57]}...";
}
