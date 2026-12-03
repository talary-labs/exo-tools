import { useEffect, useMemo, useRef, useState } from "react";
import { BarChart, LineChart, PieChart } from "echarts/charts";
import { BrushComponent, GridComponent, LegendComponent, MarkLineComponent, ToolboxComponent, TooltipComponent } from "echarts/components";
import * as echarts from "echarts/core";
import { CanvasRenderer } from "echarts/renderers";
import type { Cell, ChartKind, KqlColumn, TimelineMarker } from "../api/types";
import { cellText, formatTime } from "./parts";

echarts.use([BarChart, LineChart, PieChart, GridComponent, LegendComponent, TooltipComponent, BrushComponent, ToolboxComponent, MarkLineComponent, CanvasRenderer]);

const numberTypes = ["long", "int", "real", "double", "decimal", "int64", "int32"];

/** The series a result draws: the x values, and one series per number column or per value of its one text column. */
export interface ChartData {
  x: string[];
  times: boolean;
  series: { name: string; values: (number | null)[] }[];
}

/** Turns rows into chart series, splitting by the one text column when there is one, as `summarize count() by bin(), Name` gives. */
export function chartData(columns: KqlColumn[], rows: Cell[][], kind: ChartKind): ChartData {
  const time = columns.findIndex((c) => c.type === "datetime");
  const numbers = columns.map((c, i) => (numberTypes.includes(c.type.toLowerCase()) ? i : -1)).filter((i) => i >= 0);
  const texts = columns.map((c, i) => (i !== time && !numberTypes.includes(c.type.toLowerCase()) ? i : -1)).filter((i) => i >= 0);
  const xColumn = kind === "time" && time >= 0 ? time : (texts[0] ?? time);
  const split = kind === "time" && texts.length === 1 && numbers.length === 1 ? texts[0]! : -1;
  const xs = [...new Set(rows.map((r) => cellText(r[xColumn])))];
  if (kind === "time") xs.sort();
  if (split >= 0) {
    const names = [...new Set(rows.map((r) => cellText(r[split])))];
    return {
      x: xs,
      times: xColumn === time,
      series: names.map((name) => ({
        name,
        values: xs.map((x) => {
          const row = rows.find((r) => cellText(r[xColumn]) === x && cellText(r[split]) === name);
          return row ? Number(row[numbers[0]!]) : null;
        }),
      })),
    };
  }
  return {
    x: xs,
    times: xColumn === time,
    series: numbers.map((n) => ({
      name: columns[n]!.name,
      values: xs.map((x) => {
        const row = rows.find((r) => cellText(r[xColumn]) === x);
        return row ? Number(row[n]) : null;
      }),
    })),
  };
}

/** Failures red, successes blue, the rest from the theme's other colours. */
function seriesColour(name: string, index: number, read: (token: string) => string): string {
  if (/fail|error|exception|dead|reject/i.test(name)) return read("--deleted");
  if (/success|succeed|ok\b/i.test(name)) return read("--accent");
  return read(["--accent", "--agent", "--modified", "--added", "--ado", "--fg-muted"][index % 6]!);
}

interface ChartViewProps {
  kind: ChartKind;
  columns: KqlColumn[];
  rows: Cell[][];
  markers?: readonly TimelineMarker[];
  /** The engineer dragged over a time range; it goes to the agent as context. */
  onRange?: (from: string, to: string) => void;
  /** The engineer clicked a bar or a slice, to dig into it. */
  onPick?: (value: string) => void;
}

/** A query result as a chart, in the page's theme colours. Dragging over a time chart selects a range. */
export function ChartView({ kind, columns, rows, markers = [], onRange, onPick }: ChartViewProps) {
  const element = useRef<HTMLDivElement>(null);
  const [failed, setFailed] = useState(false);
  const data = useMemo(() => chartData(columns, rows, kind), [columns, rows, kind]);
  const callbacks = useRef({ onRange, onPick });
  callbacks.current = { onRange, onPick };

  useEffect(() => {
    if (kind === "number" || kind === "table" || !element.current) return;
    let chart: echarts.ECharts;
    try {
      if (!canDraw()) throw new Error("No 2D canvas.");
      chart = echarts.init(element.current, undefined, { renderer: "canvas" });
    } catch {
      setFailed(true);
      return;
    }
    const style = getComputedStyle(document.documentElement);
    const read = (token: string) => style.getPropertyValue(token).trim() || "#888";
    const text = read("--fg-muted");
    const grid = read("--border-muted");
    const labels = data.times ? data.x.map((x) => formatTime(x)) : data.x;
    if (kind === "pie") {
      chart.setOption({
        tooltip: { trigger: "item" },
        series: [
          {
            type: "pie",
            radius: ["35%", "70%"],
            label: { color: text },
            data: data.x.map((x, i) => ({ name: x, value: data.series[0]?.values[i] ?? 0, itemStyle: { color: seriesColour(x, i, read) } })),
          },
        ],
      });
    } else {
      const stacked = kind === "bar" || data.x.length <= 60;
      chart.setOption({
        animation: false,
        grid: { left: 56, right: 16, top: 24, bottom: data.series.length > 1 ? 56 : 32 },
        tooltip: { trigger: "axis" },
        legend: { show: data.series.length > 1, bottom: 0, textStyle: { color: text } },
        toolbox: { show: false },
        brush: kind === "time" ? { xAxisIndex: 0, brushType: "lineX", brushMode: "single", brushStyle: { color: "rgba(9,105,218,0.08)", borderColor: read("--accent") } } : undefined,
        xAxis: { type: "category", data: labels, axisLabel: { color: text }, axisLine: { lineStyle: { color: grid } } },
        yAxis: { type: "value", axisLabel: { color: text }, splitLine: { lineStyle: { color: grid } } },
        series: data.series.map((s, i) => ({
          name: s.name,
          type: stacked ? "bar" : "line",
          stack: stacked && kind === "time" ? "all" : undefined,
          data: s.values,
          itemStyle: { color: seriesColour(s.name, i, read) },
          markLine:
            i === 0 && kind === "time" && markers.length > 0
              ? {
                  symbol: "none",
                  label: { formatter: "{b}", color: read("--agent"), position: "insideEndTop" },
                  lineStyle: { color: read("--agent"), type: "dashed" },
                  data: markers
                    .map((m) => ({ name: m.label, xAxis: nearest(data.x, m.at) }))
                    .filter((m) => m.xAxis !== null)
                    .map((m) => ({ name: m.name, xAxis: labels[m.xAxis!] })),
                }
              : undefined,
        })),
      });
      if (kind === "time") {
        chart.dispatchAction({ type: "takeGlobalCursor", key: "brush", brushOption: { brushType: "lineX", brushMode: "single" } });
        chart.on("brushEnd", (params: unknown) => {
          const area = (params as { areas?: { coordRange?: [number, number] }[] }).areas?.[0]?.coordRange;
          if (!area) return;
          const from = data.x[Math.max(0, area[0])];
          const to = data.x[Math.min(data.x.length - 1, area[1])];
          if (from && to) callbacks.current.onRange?.(from, to);
        });
      }
    }
    chart.on("click", (params: unknown) => {
      const name = (params as { name?: string; seriesName?: string }).seriesName ?? (params as { name?: string }).name;
      if (name) callbacks.current.onPick?.(name);
    });
    const resize = () => chart.resize();
    window.addEventListener("resize", resize);
    return () => {
      window.removeEventListener("resize", resize);
      chart.dispose();
    };
  }, [kind, data, markers]);

  if (kind === "number") {
    const first = data.series[0]?.values[0] ?? (rows[0] ? Number(rows[0].find((c) => typeof c === "number")) : null);
    return <div className="big-number">{first === null || Number.isNaN(first) ? "-" : first.toLocaleString()}</div>;
  }
  if (failed) return <div className="hint">This browser cannot draw the chart; open the rows instead.</div>;
  return <div className="chart" ref={element} role="img" aria-label={`${kind} chart of ${data.series.map((s) => s.name).join(", ")}`} />;
}

/** True when the browser can draw on a canvas; a page without one shows the rows instead of a broken chart. */
function canDraw(): boolean {
  try {
    return typeof HTMLCanvasElement !== "undefined" && !!document.createElement("canvas").getContext("2d");
  } catch {
    return false;
  }
}

function nearest(xs: string[], at: string): number | null {
  const target = Date.parse(at);
  let best: number | null = null;
  xs.forEach((x, i) => {
    if (Date.parse(x) <= target) best = i;
  });
  return best;
}
