// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { agent, comment, thread } from "../test/threads";
import { agentActivity, AgentStatus, agentStatusMeanings } from "./AgentStatus";
import { describeControls, untitledControls } from "../lib/tooltips";
import { ContextSwitcher, entryText, ToolHeader, type SwitcherEntry } from "./ToolHeader";

afterEach(cleanup);

describe("the agent status", () => {
  const none = { closed: false, waiting: false, threads: [] };

  it("says closed before anything else", () => {
    expect(agentActivity({ ...none, closed: true, waiting: true })).toBe("closed");
  });

  it("says waiting while the agent waits", () => {
    expect(agentActivity({ ...none, waiting: true, threads: [thread([comment({ delivered: false })])] })).toBe("waiting");
  });

  it("says working once the agent took what was sent", () => {
    expect(agentActivity({ ...none, threads: [thread([comment({ delivered: true })])] })).toBe("working");
  });

  it("says sent while what was sent waits for the agent", () => {
    expect(agentActivity({ ...none, threads: [thread([comment({ delivered: false })])] })).toBe("sent");
  });

  it("says not waiting once the agent replied", () => {
    expect(agentActivity({ ...none, threads: [thread([comment({ delivered: true }), agent()])] })).toBe("idle");
  });

  it("explains every value and marks the current one", () => {
    render(<AgentStatus kind="sent" />);

    fireEvent.click(screen.getByRole("button", { name: /Sent, not taken yet/ }));

    const panel = screen.getByRole("dialog", { name: "Agent status" });
    expect(panel.querySelectorAll("dt")).toHaveLength(agentStatusMeanings.length);
    expect(panel.querySelector("[aria-current='true'] dt")?.textContent).toBe("Sent, not taken yet");
  });

  it("names what was closed", () => {
    render(<AgentStatus kind="closed" closedLabel="Review closed" />);

    expect(screen.getByRole("status").textContent).toBe("Review closed");
  });
});

describe("the drop-down of the session's work", () => {
  const entries: SwitcherEntry[] = [
    { id: "a", kind: "Review", label: "Shop.Api · feature/x", level: "in-progress", group: "Shop.Api" },
    { id: "b", kind: "Review", label: "Shop.Web · fix/y", level: "needs-you" },
    { id: "c", kind: "Review", label: "Shop.Api · feature/z", level: "done", hint: "worktree: shop-z", group: "Shop.Api" },
  ];

  it("names the kind, the work, a hint and whether it needs you", () => {
    expect(entryText(entries[2]!)).toBe("Review: Shop.Api · feature/z (worktree: shop-z)");
    expect(entryText(entries[1]!)).toBe("Review: Shop.Web · fix/y · needs you");
  });

  it("lists the entries of one group together under it", () => {
    render(<ContextSwitcher label="Review" entries={entries} current="a" onChange={() => {}} />);

    const group = screen.getByRole("group", { name: "Shop.Api" });
    expect([...group.querySelectorAll("option")].map((o) => o.value)).toEqual(["a", "c"]);
  });

  it("shows the level of the work shown and says which one was picked", () => {
    const onChange = vi.fn();
    const { container } = render(<ContextSwitcher label="Review" entries={entries} current="b" onChange={onChange} />);

    expect(container.querySelector(".level-dot.level-needs-you")).not.toBeNull();
    fireEvent.change(screen.getByRole("combobox", { name: "Review" }), { target: { value: "c" } });
    expect(onChange).toHaveBeenCalledWith("c");
  });
});

describe("the tooltip rule", () => {
  it("finds every control without a tooltip, and counts a text box's placeholder as one", () => {
    const { container } = render(
      <div>
        <button type="button" title="Send the drafts">Send</button>
        <button type="button">Close</button>
        <a href="https://example.com">Open</a>
        <input aria-label="Filter" placeholder="Show only rows that contain" />
        <input type="checkbox" aria-label="Viewed" />
      </div>,
    );

    expect(describeControls(untitledControls(container))).toEqual(['button "Close"', 'a "Open"', 'input "Viewed"']);
  });
});

describe("the update notice", () => {
  afterEach(() => vi.unstubAllGlobals());

  const header = () => (
    <ToolHeader icon={null} name="ExoRelease" theme="system" onThemeChange={() => {}} status={null} drafts={0} readOnly={false} onSend={async () => {}} />
  );

  it("says an update is available when the source has a newer version", async () => {
    vi.stubGlobal("fetch", vi.fn(async () => new Response(JSON.stringify({ current: "0.1.41", newest: "0.1.42", updateAvailable: true }), { status: 200 })));

    render(header());

    const chip = await screen.findByText("Update available: 0.1.42");
    expect(chip.getAttribute("title")).toContain("Ask the agent to update Exo");
  });

  it("says nothing when the tool is current or cannot tell", async () => {
    const fetch = vi.fn(async () => new Response(JSON.stringify({ current: "0.1.42", newest: "0.1.42", updateAvailable: false }), { status: 200 }));
    vi.stubGlobal("fetch", fetch);

    render(header());

    await waitFor(() => expect(fetch).toHaveBeenCalled());
    expect(screen.queryByText(/Update available/)).toBeNull();
  });
});
