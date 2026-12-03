import { describe, expect, it } from "vitest";
import type { RepoContext, WatchSummary } from "../api/types";
import { changeLabel, currentEntry, entryId, parseEntryId, switcherEntries } from "./switcherEntries";

const change = (id: string, pullRequestId: number | null, title: string): WatchSummary => ({
  id,
  commit: "3300838a7431af17deb0cf79549ccadfcef2d6a2",
  title,
  pullRequestId,
  pullRequestUrl: null,
  level: "in-progress",
  statusLine: "Deploying to Staging",
  environments: [],
});

const repo = (id: string, label: string, watches: WatchSummary[]) => ({ id, label, level: "done", watches }) as unknown as RepoContext;

describe("the drop-down's entries", () => {
  it("lists each watched change under its repo", () => {
    const entries = switcherEntries([repo("r1", "Contoso.Cargo.Inspection", [change("w1", 114473, "Point the SLO alerts at ADX"), change("w2", null, "Fix the build")])]);

    expect(entries.map((e) => [e.id, e.kind, e.label, e.group])).toEqual([
      ["r1/w1", "Change", "PR 114473 · Point the SLO alerts at ADX", "Contoso.Cargo.Inspection"],
      ["r1/w2", "Change", "3300838 · Fix the build", "Contoso.Cargo.Inspection"],
    ]);
  });

  it("keeps a repo with nothing watched as one entry", () => {
    expect(switcherEntries([repo("r2", "Contoso.Cargo.Contracts", [])])).toEqual([
      { id: "r2", kind: "Repo", label: "Contoso.Cargo.Contracts", level: "done", group: "Contoso.Cargo.Contracts" },
    ]);
  });

  it("does not say the commit twice when it is the title", () => {
    expect(changeLabel(change("w3", null, "3300838"))).toBe("3300838");
  });

  it("names the repo's first change when the place shown is not an entry, such as the Repo pipelines tab", () => {
    const entries = switcherEntries([repo("r1", "Contoso.Cargo.Inspection", [change("w1", 114473, "Point the SLO alerts at ADX")])]);

    expect(currentEntry(entries, "r1", null)).toBe("r1/w1");
    expect(currentEntry(entries, "r1", "w-stopped")).toBe("r1/w1");
    expect(currentEntry(entries, "r1", "w1")).toBe("r1/w1");
    expect(currentEntry(entries, null, null)).toBeNull();
  });

  it("reads the repo and the change back from an entry", () => {
    expect(parseEntryId(entryId("r1", "w1"))).toEqual({ repo: "r1", watch: "w1" });
    expect(parseEntryId(entryId("r2", null))).toEqual({ repo: "r2", watch: null });
  });
});
