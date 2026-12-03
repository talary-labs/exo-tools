import { useState } from "react";
import type { Timeline, TimelineMarker, TimelinePoint } from "../api/types";
import { formatTime } from "./parts";

const width = 1000;
const labelWidth = 230;
const laneHeight = 54;
const labelRow = 18;

interface TimelineViewProps {
  timeline: Timeline;
  title: string;
  /** The event of a stream lane the line stands at, so the page can show the account's state after it. */
  selectedEvent?: number | null;
  onStreamEvent?: (eventNumber: number) => void;
  onPoint?: (lane: string, point: TimelinePoint) => void;
}

/** One lane per service and one for each event stream, with deploys and the dead-lettered message as markers. */
export function TimelineView({ timeline, title, selectedEvent = null, onStreamEvent, onPoint }: TimelineViewProps) {
  const [hover, setHover] = useState<{ lane: string; point: TimelinePoint } | null>(null);
  const times = [...timeline.lanes.flatMap((l) => l.points.map((p) => Date.parse(p.at))), ...timeline.markers.map((m) => Date.parse(m.at))];
  if (timeline.lanes.length === 0 && timeline.markers.length === 0) {
    return (
      <section className="card timeline-card" aria-label={title}>
        <h2>{title}</h2>
        <p className="hint">Nothing on the timeline yet. It fills from the rows of each query that has a time column, and from each stream the agent reads.</p>
      </section>
    );
  }

  const from = timeline.from ? Date.parse(timeline.from) : Math.min(...times);
  const to = timeline.to ? Date.parse(timeline.to) : Math.max(...times);
  const span = Math.max(1, to - from);
  // Marker labels close together go on separate rows, so none hides another.
  const position = (iso: string) => labelWidth + ((Date.parse(iso) - from) / span) * (width - labelWidth - 24);
  // A label near the right edge is drawn to the left of its line, so its span is taken on that side.
  const labelSpan = (marker: TimelineMarker): [number, number] => {
    const at = position(marker.at);
    const length = 9.5 * (marker.label.length + 9);
    return at > width - 220 ? [at - length, at] : [at, at + length];
  };
  const rows: [number, number][][] = [];
  const rowOf = new Map<string, number>();
  for (const marker of [...timeline.markers].sort((a, b) => Date.parse(a.at) - Date.parse(b.at))) {
    const [start, end] = labelSpan(marker);
    let row = rows.findIndex((taken) => taken.every(([s, e]) => end + 8 < s || start > e + 8));
    if (row < 0 && rows.length < 4) row = rows.length;
    // A label with no free row is not drawn: its line stays, with the label on hover.
    if (row < 0) continue;
    (rows[row] ??= []).push([start, end]);
    rowOf.set(marker.id, row);
  }
  const top = 14 + labelRow * Math.max(1, rows.length) + 10;
  const x = position;
  const height = top + timeline.lanes.length * laneHeight + 34;
  const ticks = Array.from({ length: 5 }, (_, i) => new Date(from + (span * i) / 4).toISOString());
  const streamLane = timeline.lanes.find((l) => l.kind === "stream");
  const selectedPoint = streamLane?.points.find((p) => p.eventNumber === selectedEvent) ?? null;

  return (
    <section className="card timeline-card" aria-label={title}>
      <div className="card-head">
        <h2>{title}</h2>
        <span className="spacer" />
        {timeline.moreLanes > 0 && <span className="hint">{timeline.moreLanes} more services not drawn: the ones with fewest errors.</span>}
        {streamLane && <span className="hint">Click an event of the stream to see the account after it.</span>}
      </div>
      <svg className="timeline" viewBox={`0 0 ${width} ${height}`} role="img" aria-label={`${title}: ${timeline.lanes.map((l) => l.name).join(", ")}`}>
        {timeline.lanes.map((lane, i) => {
          const y = top + i * laneHeight + laneHeight / 2;
          return (
            <g key={lane.name} className={`lane lane-${lane.kind}`}>
              <text x={8} y={y + 4} className="lane-label">
                {lane.name.length > 24 ? `${lane.name.slice(0, 23)}…` : lane.name}
              </text>
              <line x1={labelWidth} x2={width - 16} y1={y} y2={y} className="lane-line" />
              {lane.points.map((point, j) =>
                lane.kind === "stream" ? (
                  <g key={j} className="stream-point" onClick={() => point.eventNumber !== null && onStreamEvent?.(point.eventNumber)}>
                    <rect x={x(point.at) - 5} y={y - 5} width={10} height={10} rx={2} className={point.eventNumber === selectedEvent ? "selected" : ""}>
                      <title>{`#${point.eventNumber ?? "?"} ${point.label} · ${formatTime(point.at, true)}`}</title>
                    </rect>
                    {lane.points.length <= 24 && point.eventNumber !== null && (
                      <text x={x(point.at)} y={y + 20} className="point-label" textAnchor="middle">
                        #{point.eventNumber}
                      </text>
                    )}
                  </g>
                ) : (
                  <circle
                    key={j}
                    cx={x(point.at)}
                    cy={y}
                    r={point.error ? 5 : 4}
                    className={point.error ? "point error" : "point"}
                    onMouseEnter={() => setHover({ lane: lane.name, point })}
                    onMouseLeave={() => setHover(null)}
                    onClick={() => onPoint?.(lane.name, point)}
                  >
                    <title>{`${point.label} · ${formatTime(point.at, true)}`}</title>
                  </circle>
                ),
              )}
              {lane.hidden > 0 && (
                <text x={width - 16} y={y - 10} textAnchor="end" className="hint-text">
                  +{lane.hidden} more not drawn
                </text>
              )}
            </g>
          );
        })}
        {timeline.markers.map((marker) => {
          const row = rowOf.get(marker.id);
          return (
            <g key={marker.id} className={`marker marker-${marker.kind}`}>
              <title>{`${marker.label} · ${formatTime(marker.at, true)} UTC`}</title>
              <line x1={x(marker.at)} x2={x(marker.at)} y1={row === undefined ? top - 4 : 14 + labelRow * row + 16} y2={height - 30} />
              {row !== undefined && (
                <text
                  x={x(marker.at) + (x(marker.at) > width - 220 ? -4 : 4)}
                  y={14 + labelRow * row + 12}
                  className="marker-label"
                  textAnchor={x(marker.at) > width - 220 ? "end" : "start"}
                >
                  {marker.label} · {formatTime(marker.at)}
                </text>
              )}
            </g>
          );
        })}
        {selectedPoint && <line className="state-line" x1={x(selectedPoint.at)} x2={x(selectedPoint.at)} y1={top - 4} y2={height - 30} />}
        {ticks.map((tick) => (
          <text key={tick} x={x(tick)} y={height - 10} textAnchor="middle" className="tick">
            {formatTime(tick)}
          </text>
        ))}
      </svg>
      <p className="hint timeline-hover" aria-live="polite">
        {hover ? `${hover.lane}: ${hover.point.label} at ${formatTime(hover.point.at, true)} UTC` : `${formatTime(new Date(from).toISOString(), true)} to ${formatTime(new Date(to).toISOString(), true)} UTC`}
      </p>
    </section>
  );
}
