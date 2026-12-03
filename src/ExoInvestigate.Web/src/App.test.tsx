// @vitest-environment jsdom
import { describeControls, untitledControls } from "@exo/ui";
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { App } from "./App";
import { chartData } from "./investigation/ChartView";
import investigation from "./test/investigation.json";
import timeRows from "./test/rows_time.json";
import session from "./test/session.json";
import threads from "./test/threads.json";

// Real answers of an ExoInvestigate run on the staging workspace; the stream and the state in it were made up for the run.
const answers: Record<string, unknown> = {
  "/api/session": session,
  "/api/threads": threads,
  [`/api/investigations/${investigation.id}`]: investigation,
  [`/api/investigations/${investigation.id}/timeline`]: investigation.timeline,
  "/api/evidence/e7f0bfd8c/rows": timeRows,
  "/api/earlier": [
    {
      sessionId: "a1b2c3",
      lastChanged: "2026-10-27T22:45:20Z",
      running: false,
      investigations: [{ id: "i9e8d7c6b", title: "Offer sets missing after replay", phase: 3, finished: false }],
    },
  ],
};

const sent: { method: string; url: string; body: unknown }[] = [];

class FakeEventSource {
  addEventListener() {}
  close() {}
}

beforeEach(() => {
  sent.length = 0;
  vi.stubGlobal("EventSource", FakeEventSource);
  vi.stubGlobal("matchMedia", () => ({ matches: false, addEventListener() {}, removeEventListener() {} }));
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string, init?: RequestInit) => {
      const method = init?.method ?? "GET";
      if (method !== "GET") {
        sent.push({ method, url, body: init?.body ? JSON.parse(String(init.body)) : null });
        return new Response(null, { status: 204 });
      }
      const body = answers[url.split("?")[0]!];
      return body === undefined
        ? new Response(JSON.stringify({ error: "not-found" }), { status: 404 })
        : new Response(JSON.stringify(body), { status: 200, headers: { "Content-Type": "application/json" } });
    }),
  );
  window.history.replaceState(null, "", `/investigate?investigation=${investigation.id}`);
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("the ExoInvestigate page", () => {
  it("shows the investigation with its confirmed scope, where we are and the findings", async () => {
    render(<App />);

    await screen.findByRole("heading", { name: "Socket exceptions in the dock settings subscriber" });
    expect(screen.getByText("Pre-flight confirmed")).toBeTruthy();
    expect(screen.getByText("Where we are")).toBeTruthy();
    expect(screen.getByText("The agent asks you to decide")).toBeTruthy();
    expect(screen.getAllByText("unbacked").length).toBeGreaterThan(0);
  });

  it("lets the engineer confirm a finding", async () => {
    render(<App />);
    await screen.findByText("The agent asks you to decide");

    fireEvent.click(screen.getAllByRole("button", { name: /Confirm$/ })[0]!);

    await waitFor(() => expect(sent).toContainEqual({ method: "PUT", url: "/api/findings/fa96f182e", body: { status: "confirmed" } }));
  });

  it("shows a case with a copy button for each of its IDs", async () => {
    render(<App />);
    await screen.findByText("Where we are");

    fireEvent.click(screen.getByRole("button", { name: /Case 1 · started with/ }));

    expect(await screen.findByRole("button", { name: "Copy AppRoleName" })).toBeTruthy();
    expect(screen.getByText("Queries for this case")).toBeTruthy();
  });

  it("opens a new thread under a piece of evidence from its thread button", async () => {
    render(<App />);
    await screen.findByText("Where we are");
    fireEvent.click(screen.getByRole("button", { name: /^Evidence/ }));

    fireEvent.click(await screen.findByRole("button", { name: /Start a thread with the agent about this: evidence Exceptions by service/ }));

    expect(await screen.findByRole("textbox", { name: "New comment" })).toBeTruthy();
  });

  it("lists the confirmed finding in the report", async () => {
    window.history.replaceState(null, "", `/investigate?tab=report&investigation=${investigation.id}`);
    render(<App />);

    const list = await screen.findByRole("region", { name: "Findings in the report" });
    expect(list.textContent).toContain("Failed requests stay near 0.25% of all requests across the window");
  });

  it("puts the investigation that needs the engineer on the Session tab", async () => {
    window.history.replaceState(null, "", `/investigate?tab=session&investigation=${investigation.id}`);
    render(<App />);

    expect((await screen.findAllByText("1 finding waits for your decision")).length).toBeGreaterThan(0);
  });

  it("moves an investigation from an earlier session into this one", async () => {
    window.history.replaceState(null, "", "/investigate?tab=session");
    render(<App />);
    await screen.findByText("Offer sets missing after replay");

    fireEvent.click(screen.getByRole("button", { name: "Open here" }));

    await waitFor(() => expect(sent.some((s) => s.method === "POST" && s.url === "/api/investigations/i9e8d7c6b/bring-in")).toBe(true));
  });
});

describe("the chart data", () => {
  it("draws each number column of a time chart as a series over time", () => {
    const data = chartData(timeRows.columns, timeRows.rows, "time");

    expect(data.times).toBe(true);
    expect(data.series.map((s) => s.name)).toEqual(["Succeeded", "Failed"]);
    expect(data.x.length).toBe(timeRows.rows.length);
  });

  it("splits a count by its one text column", () => {
    const columns = [
      { name: "TimeGenerated", type: "datetime" },
      { name: "Name", type: "string" },
      { name: "n", type: "long" },
    ];
    const rows = [
      ["2026-10-26T10:00:00Z", "Received", 4],
      ["2026-10-26T10:00:00Z", "Failed", 1],
      ["2026-10-26T10:30:00Z", "Received", 6],
    ];

    const data = chartData(columns, rows, "time");

    expect(data.series).toEqual([
      { name: "Received", values: [4, 6] },
      { name: "Failed", values: [1, null] },
    ]);
  });

  it.each(["investigation", "report", "session", "conversation"])("gives every control on the %s tab a tooltip", async (tab) => {
    window.history.replaceState(null, "", `/investigate?tab=${tab}&investigation=${investigation.id}`);
    render(<App />);
    await screen.findByRole("button", { name: /Send to agent/ });
    await new Promise((resolve) => setTimeout(resolve, 100));

    expect(describeControls(untitledControls(document.body))).toEqual([]);
  });
});
