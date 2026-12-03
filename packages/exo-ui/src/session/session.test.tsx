// @vitest-environment jsdom
import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import type { ExoContext } from "../conversation/types";
import { levelSummary, orderContexts, SessionTab, worstLevel } from "./SessionTab";

const context = (id: string, level: ExoContext["level"], statusLine = `${id} status`): ExoContext => ({
  id,
  kind: "repo",
  label: id,
  location: `C:/src/${id}`,
  level,
  statusLine,
});

describe("the Session tab", () => {
  it("puts the contexts that need you first", () => {
    const ordered = orderContexts([context("a", "done"), context("b", "waiting"), context("c", "needs-you")]);

    expect(ordered.map((c) => c.id)).toEqual(["c", "b", "a"]);
  });

  it("colours the banner by the worst level", () => {
    expect(worstLevel([context("a", "done"), context("b", "waiting")])).toBe("waiting");
    expect(worstLevel([])).toBe("done");
  });

  it("sums up each level in plain words", () => {
    expect(levelSummary([context("a", "needs-you"), context("b", "done"), context("c", "done")])).toBe("1 needs you, 2 done");
  });

  it("shows each context with its local path and status line", () => {
    render(<SessionTab contexts={[context("cargo-api", "waiting", "Waiting for approval to deploy to Prod")]} kindPlural="repos" />);

    expect(screen.getAllByText("Waiting for approval to deploy to Prod").length).toBeGreaterThan(0);
    expect(screen.getByText("C:/src/cargo-api")).toBeTruthy();
  });
});
