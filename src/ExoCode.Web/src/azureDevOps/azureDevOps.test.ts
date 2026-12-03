// @vitest-environment jsdom
import { afterEach, describe, expect, it } from "vitest";
import type { AzureDevOpsState, AzureDevOpsStatus } from "../api/types";
import { testAdoThread, testThread } from "../comments/testThreads";
import {
  adoStatusLabel,
  canRefresh,
  isStale,
  describeFetchedAt,
  dismissNotice,
  foldsByDefault,
  isNoticeDismissed,
  noticeFor,
  pullRequestTabThreads,
} from "./azureDevOps";

const status = (state: AzureDevOpsState, message: string | null = null): AzureDevOpsStatus => ({
  state,
  message,
  fetchedAt: "2026-10-15T10:00:00Z",
  loading: false,
});

afterEach(() => window.sessionStorage.clear());

describe("Azure DevOps statuses", () => {
  it("labels every status by name", () => {
    expect(Object.values(adoStatusLabel)).toEqual(["Active", "Fixed", "Won't fix", "Closed", "By design", "Pending", "Unknown"]);
  });

  it("folds fixed, won't fix, closed and by design threads, and threads resolved locally", () => {
    const folded = (s: Parameters<typeof testAdoThread>[1]) => foldsByDefault(testAdoThread("src/a.cs", { line: 3, ...s }));

    expect(folded({ status: "active" })).toBe(false);
    expect(folded({ status: "pending" })).toBe(false);
    expect(folded({ status: "unknown" })).toBe(false);
    expect(folded({ status: "fixed" })).toBe(true);
    expect(folded({ status: "wontFix" })).toBe(true);
    expect(folded({ status: "closed" })).toBe(true);
    expect(folded({ status: "byDesign" })).toBe(true);
    expect(foldsByDefault({ ...testAdoThread("src/a.cs", { line: 3 }), resolved: true })).toBe(true);
    expect(foldsByDefault(testThread("src/a.cs", "head", 3))).toBe(false);
  });
});

describe("the Pull Request tab", () => {
  it("lists threads without a file, file-level threads and outdated threads, without a file first", () => {
    const inline = testAdoThread("src/b.cs", { line: 4 });
    const outdated = testAdoThread("src/b.cs", { line: 9, outdated: true });
    const fileLevel = testAdoThread("src/a.cs");
    const withoutFile1 = testAdoThread(null);
    const withoutFile2 = testAdoThread(null);
    const exocode = testThread("src/a.cs", "head", 2);

    const listed = pullRequestTabThreads([inline, outdated, fileLevel, withoutFile1, exocode, withoutFile2]);

    expect(listed).toEqual([withoutFile1, withoutFile2, fileLevel, outdated]);
  });

  it("counts two threads without a file and one that cannot be placed as 3", () => {
    const threads = [testAdoThread(null), testAdoThread(null), testAdoThread("src/a.cs", { line: 5, outdated: true })];

    expect(pullRequestTabThreads(threads)).toHaveLength(3);
  });
});

describe("notices", () => {
  it("says what to do for each state that keeps comments away", () => {
    expect(noticeFor(status("az-missing"))).toBe("Install the Azure CLI to see pull request comments.");
    expect(noticeFor(status("extension-missing"))).toBe("Run az extension add --name azure-devops to see pull request comments.");
    expect(noticeFor(status("not-logged-in"))).toBe("Run az login to see pull request comments.");
    expect(noticeFor(status("no-pull-request"))).toBe("No active pull request for this branch.");
    expect(noticeFor(status("error", "Azure DevOps did not answer within 30 seconds."))).toBe(
      "The last fetch of pull request comments failed. Azure DevOps did not answer within 30 seconds.",
    );
  });

  it("says nothing when all is well or the repo is not on Azure DevOps", () => {
    expect(noticeFor(status("ok"))).toBeNull();
    expect(noticeFor(status("not-azure-devops"))).toBeNull();
    expect(noticeFor(undefined)).toBeNull();
  });

  it("remembers a dismissal for the session, per state and message", () => {
    dismissNotice("abc", status("error", "first"));

    expect(isNoticeDismissed("abc", status("error", "first"))).toBe(true);
    expect(isNoticeDismissed("abc", status("error", "second"))).toBe(false);
    expect(isNoticeDismissed("abc", status("not-logged-in"))).toBe(false);
    expect(isNoticeDismissed("other", status("error", "first"))).toBe(false);
  });
});

describe("stale comments", () => {
  const fetchedAt = Date.parse("2026-10-15T10:00:00Z");

  it("are five minutes old or more, with no fetch running", () => {
    expect(isStale(status("ok"), fetchedAt + 5 * 60_000)).toBe(true);
    expect(isStale(status("ok"), fetchedAt + 4 * 60_000)).toBe(false);
    expect(isStale({ ...status("ok"), loading: true }, fetchedAt + 10 * 60_000)).toBe(false);
    expect(isStale(status("not-azure-devops"), fetchedAt + 10 * 60_000)).toBe(false);
    expect(isStale({ ...status("ok"), fetchedAt: null }, fetchedAt + 10 * 60_000)).toBe(false);
  });
});

describe("refresh", () => {
  it("is offered for repos on Azure DevOps only", () => {
    expect(canRefresh(status("ok"))).toBe(true);
    expect(canRefresh(status("not-logged-in"))).toBe(true);
    expect(canRefresh(status("not-azure-devops"))).toBe(false);
    expect(canRefresh(undefined)).toBe(false);
  });

  it("describes the last fetch time", () => {
    const at = Date.parse("2026-10-15T10:00:00Z");

    expect(describeFetchedAt(null, at)).toBeNull();
    expect(describeFetchedAt("2026-10-15T10:00:00Z", at + 30_000)).toBe("Updated just now");
    expect(describeFetchedAt("2026-10-15T10:00:00Z", at + 2 * 60_000)).toBe("Updated 2 min ago");
    expect(describeFetchedAt("2026-10-15T10:00:00Z", at + 3 * 3_600_000)).toBe("Updated 3 h ago");
  });
});
