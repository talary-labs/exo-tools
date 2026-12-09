// @vitest-environment jsdom
import {
  act,
  cleanup,
  fireEvent,
  render,
  screen,
} from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { PullRequestLink, Review, ReviewMode } from "../api/types";
import { describeActivity, initialAgentState } from "../comments/agentActivity";
import {
  loadCreatePullRequest,
  loadRequestHumanReview,
  prefsCookie,
  saveRequestHumanReview,
  type ThemeChoice,
} from "../lib/prefs";
import { createPullRequestHint, outcomeHint } from "./FinishDialog";
import {
  branchWebUrl,
  finishHint,
  Header,
  modeHints,
  sendHint,
  tabName,
} from "./Header";

const review: Review = {
  id: "abc",
  repoName: "app",
  repoRoot: "C:/dev/app",
  branch: "feature/x",
  base: "main",
  baseRef: "origin/main",
  mergeBase: "9f3c2a1",
  head: "47be001",
  baseStale: false,
  uncommittedCount: 0,
  draftCount: 0,
  finished: null,
  closed: false,
  agentWaiting: false,
  pullRequest: null,
  files: [],
};

const pullRequest: PullRequestLink = {
  id: 4821,
  title: "Add retries",
  url: "https://dev.azure.com/org/project/_git/app/pullrequest/4821",
  isDraft: false,
  iteration: 1,
  sourceCommit: "47be001",
  matchesHead: true,
};

beforeEach(() => {
  document.cookie = `${prefsCookie}=; Max-Age=0; Path=/`;
});

afterEach(cleanup);

interface HeaderOptions {
  readOnly?: boolean;
  finished?: Review["finished"];
  waiting?: boolean;
  review?: Partial<Review>;
  theme?: ThemeChoice;
}

function renderHeader(drafts: number, options: HeaderOptions = {}) {
  const onSend = vi.fn().mockResolvedValue(undefined);
  const onModeChange = vi
    .fn<(mode: ReviewMode) => Promise<void>>()
    .mockResolvedValue(undefined);
  const onFinish = vi.fn().mockResolvedValue(undefined);
  const onReopen = vi.fn().mockResolvedValue(undefined);
  const onOpenFolder = vi.fn().mockResolvedValue(undefined);
  const onThemeChange = vi.fn<(theme: ThemeChoice) => void>();
  const header = (current: HeaderOptions) => {
    const finished = current.finished ?? null;
    return (
      <Header
        theme={current.theme ?? "system"}
        onThemeChange={onThemeChange}
        onQuickStart={() => {}}
        review={{ ...review, ...current.review, finished }}
        drafts={drafts}
        activity={describeActivity(
          current.readOnly ?? false,
          initialAgentState(current.waiting ?? false),
        )}
        readOnly={current.readOnly ?? false}
        onSend={onSend}
        onFinish={onFinish}
        onReopen={onReopen}
        onModeChange={onModeChange}
        onOpenFolder={onOpenFolder}
      />
    );
  };
  const { rerender } = render(header(options));
  return {
    onSend,
    onFinish,
    onReopen,
    onModeChange,
    onOpenFolder,
    onThemeChange,
    rerender: (next: HeaderOptions) => rerender(header(next)),
  };
}

const button = (name: string | RegExp) =>
  screen.getByRole("button", { name }) as HTMLButtonElement;

const checkbox = () =>
  screen.getByRole("checkbox", {
    name: "Request human review",
  }) as HTMLInputElement;

const radio = (name: string) =>
  screen.getByRole("radio", { name }) as HTMLInputElement;

const createPullRequestCheckbox = () =>
  screen.getByRole("checkbox", {
    name: "Create pull request",
  }) as HTMLInputElement;

describe("send and finish controls", () => {
  it("cannot send without drafts", () => {
    renderHeader(0);

    expect(button("Send to agent (0)").disabled).toBe(true);
  });

  it("sends every draft of the review", async () => {
    const { onSend } = renderHeader(3);

    await act(async () => fireEvent.click(button("Send to agent (3)")));

    expect(onSend).toHaveBeenCalledOnce();
  });

  it("opens the finish dialog on click, without finishing yet", () => {
    const { onFinish } = renderHeader(0);

    fireEvent.click(button("Finish review"));

    const dialog = screen.getByRole("dialog", { name: "Finish review" });
    expect(dialog.contains(document.activeElement)).toBe(true);
    expect(document.activeElement).toBe(button("Finish"));
    expect(dialog.textContent).not.toContain("will be sent with it");
    expect(onFinish).not.toHaveBeenCalled();
  });

  it("finishes from the dialog without a human review the first time", async () => {
    const { onFinish } = renderHeader(0, { review: { pullRequest } });

    fireEvent.click(button("Finish review"));
    expect(checkbox().checked).toBe(false);
    await act(async () => fireEvent.click(button("Finish")));

    expect(onFinish).toHaveBeenCalledExactlyOnceWith({});
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("says the drafts are sent with the finish", async () => {
    const { onFinish } = renderHeader(2);

    fireEvent.click(button("Finish review"));
    expect(screen.getByText("2 drafts will be sent with it.")).toBeTruthy();

    await act(async () => fireEvent.click(button("Finish")));
    expect(onFinish).toHaveBeenCalledOnce();
  });

  it("sends the human review request when it is ticked", async () => {
    const { onFinish } = renderHeader(0, { review: { pullRequest } });

    fireEvent.click(button("Finish review"));
    fireEvent.click(checkbox());
    await act(async () => fireEvent.click(button("Finish")));

    expect(onFinish).toHaveBeenCalledExactlyOnceWith({
      requestHumanReview: true,
    });
  });

  it("remembers the last human review choice for the next dialog", () => {
    renderHeader(0, { review: { pullRequest } });
    fireEvent.click(button("Finish review"));
    fireEvent.click(checkbox());
    fireEvent.click(button("Cancel"));
    cleanup();

    renderHeader(0, { review: { pullRequest } });
    fireEvent.click(button("Finish review"));

    expect(checkbox().checked).toBe(true);
    expect(loadRequestHumanReview()).toBe(true);
  });

  it("offers to create a pull request in place of a human review when the branch has none", async () => {
    saveRequestHumanReview(true);
    const { onFinish } = renderHeader(0);

    fireEvent.click(button("Finish review"));

    expect(
      screen.queryByRole("checkbox", { name: "Request human review" }),
    ).toBeNull();
    expect(createPullRequestCheckbox().checked).toBe(false);
    expect(screen.getByText(createPullRequestHint)).toBeTruthy();
    await act(async () => fireEvent.click(button("Finish")));
    expect(onFinish).toHaveBeenCalledExactlyOnceWith({});
    expect(loadRequestHumanReview()).toBe(true);
  });

  it("sends the pull request request when it is ticked", async () => {
    const { onFinish } = renderHeader(0);

    fireEvent.click(button("Finish review"));
    fireEvent.click(createPullRequestCheckbox());
    await act(async () => fireEvent.click(button("Finish")));

    expect(onFinish).toHaveBeenCalledExactlyOnceWith({
      createPullRequest: true,
    });
  });

  it("remembers the pull request tick apart from the human review tick", () => {
    renderHeader(0);
    fireEvent.click(button("Finish review"));
    fireEvent.click(createPullRequestCheckbox());
    fireEvent.click(button("Cancel"));
    cleanup();

    renderHeader(0);
    fireEvent.click(button("Finish review"));
    expect(createPullRequestCheckbox().checked).toBe(true);
    cleanup();

    renderHeader(0, { review: { pullRequest } });
    fireEvent.click(button("Finish review"));
    expect(checkbox().checked).toBe(false);
    expect(loadCreatePullRequest()).toBe(true);
    expect(loadRequestHumanReview()).toBe(false);
  });

  it("offers a review outcome in place of a human review on someone else's pull request", () => {
    saveRequestHumanReview(true);
    renderHeader(0, {
      review: { pullRequest: { ...pullRequest, createdByMe: false } },
    });

    fireEvent.click(button("Finish review"));

    expect(
      screen.queryByRole("checkbox", { name: "Request human review" }),
    ).toBeNull();
    const choices = [
      "I approve",
      "I approve with comments",
      "I have comments for the author",
    ];
    for (const name of choices) expect(radio(name).checked).toBe(false);
  });

  it("sends the chosen outcome and says what the agent writes to the pull request", async () => {
    const { onFinish } = renderHeader(0, {
      review: { pullRequest: { ...pullRequest, createdByMe: false } },
    });

    fireEvent.click(button("Finish review"));
    fireEvent.click(radio("I approve with comments"));
    expect(
      screen.getByText(outcomeHint("approveWithComments", 4821)),
    ).toBeTruthy();
    expect(outcomeHint("approveWithComments", 4821)).toContain(
      "votes Approved with suggestions",
    );
    await act(async () => fireEvent.click(button("Finish")));

    expect(onFinish).toHaveBeenCalledExactlyOnceWith({
      outcome: "approveWithComments",
    });
  });

  it("finishes without an outcome once it is cleared", async () => {
    const { onFinish } = renderHeader(0, {
      review: { pullRequest: { ...pullRequest, createdByMe: false } },
    });

    fireEvent.click(button("Finish review"));
    fireEvent.click(radio("I have comments for the author"));
    fireEvent.click(button("Clear"));
    await act(async () => fireEvent.click(button("Finish")));

    expect(onFinish).toHaveBeenCalledExactlyOnceWith({});
  });

  it("does not remember the outcome for the next dialog", () => {
    renderHeader(0, {
      review: { pullRequest: { ...pullRequest, createdByMe: false } },
    });
    fireEvent.click(button("Finish review"));
    fireEvent.click(radio("I approve"));
    fireEvent.click(button("Cancel"));
    cleanup();

    renderHeader(0, {
      review: { pullRequest: { ...pullRequest, createdByMe: false } },
    });
    fireEvent.click(button("Finish review"));

    expect(radio("I approve").checked).toBe(false);
  });

  it("offers a human review when it is not known who opened the pull request", () => {
    renderHeader(0, {
      review: { pullRequest: { ...pullRequest, createdByMe: null } },
    });

    fireEvent.click(button("Finish review"));

    expect(checkbox()).toBeTruthy();
    expect(screen.queryByRole("radio")).toBeNull();
  });

  it("keeps the drafts when the dialog is cancelled", () => {
    const { onFinish } = renderHeader(1);

    fireEvent.click(button("Finish review"));
    fireEvent.click(button("Cancel"));

    expect(onFinish).not.toHaveBeenCalled();
    expect(screen.queryByRole("dialog")).toBeNull();
    expect(button("Send to agent (1)")).toBeTruthy();
  });

  it("puts the focus on Finish when the dialog opens", () => {
    renderHeader(0);

    fireEvent.click(button("Finish review"));

    expect(document.activeElement).toBe(button("Finish"));
  });

  it("does not bring the dialog back when the page goes read only and back", () => {
    const { rerender } = renderHeader(0);
    fireEvent.click(button("Finish review"));

    rerender({ readOnly: true });
    rerender({});

    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("follows a pull request that appears while the dialog is open", async () => {
    saveRequestHumanReview(true);
    const { onFinish, rerender } = renderHeader(0);
    fireEvent.click(button("Finish review"));
    expect(createPullRequestCheckbox().checked).toBe(false);

    rerender({ review: { pullRequest } });

    expect(
      screen.queryByRole("checkbox", { name: "Create pull request" }),
    ).toBeNull();
    expect(checkbox().checked).toBe(true);
    await act(async () => fireEvent.click(button("Finish")));
    expect(onFinish).toHaveBeenCalledExactlyOnceWith({
      requestHumanReview: true,
    });
  });

  it("follows a pull request that goes while the dialog is open", async () => {
    saveRequestHumanReview(true);
    const { onFinish, rerender } = renderHeader(0, { review: { pullRequest } });
    fireEvent.click(button("Finish review"));

    rerender({});

    expect(createPullRequestCheckbox().checked).toBe(false);
    await act(async () => fireEvent.click(button("Finish")));
    expect(onFinish).toHaveBeenCalledExactlyOnceWith({});
  });

  it("closes the dialog without finishing on Escape", () => {
    const { onFinish } = renderHeader(0);

    fireEvent.click(button("Finish review"));
    fireEvent.keyDown(screen.getByRole("dialog", { name: "Finish review" }), {
      key: "Escape",
    });

    expect(onFinish).not.toHaveBeenCalled();
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("shows the finish commit on the branch line", () => {
    renderHeader(0, {
      finished: { at: "2026-10-15T10:40:00Z", head: "47be001c0ffee" },
    });

    expect(
      screen.getByRole("status", { name: "Finished at 47be001" }),
    ).toBeTruthy();
  });

  it("offers to reopen a finished review in place of finishing it", async () => {
    const { onReopen, onFinish } = renderHeader(0, {
      finished: { at: "2026-10-15T10:40:00Z", head: "47be001c0ffee" },
    });

    expect(screen.queryByRole("button", { name: "Finish review" })).toBeNull();
    await act(async () => fireEvent.click(button("Reopen review")));

    expect(onReopen).toHaveBeenCalledOnce();
    expect(onFinish).not.toHaveBeenCalled();
  });

  it("shows that the agent is waiting", () => {
    renderHeader(0, { waiting: true });

    expect(screen.getByRole("status").textContent).toBe("Agent is waiting");
  });

  it("explains every agent status on click and marks the one shown", () => {
    renderHeader(0, { waiting: true });

    fireEvent.click(screen.getByRole("button", { name: /Agent is waiting/ }));

    const panel = screen.getByRole("dialog", { name: "Agent status" });
    expect(panel.querySelectorAll("dt")).toHaveLength(5);
    expect(panel.querySelector("[aria-current] dt")?.textContent).toBe(
      "Agent is waiting",
    );
    expect(panel.textContent).toContain("Agent is not waiting");
    fireEvent.keyDown(document, { key: "Escape" });
    expect(screen.queryByRole("dialog", { name: "Agent status" })).toBeNull();
  });

  it("disables sending and finishing once the review is closed", () => {
    renderHeader(2, { readOnly: true });

    expect(button("Send to agent (2)").disabled).toBe(true);
    expect(button("Finish review").disabled).toBe(true);
    expect(screen.getByRole("status", { name: "Review closed" })).toBeTruthy();
  });
});

describe("review mode switch", () => {
  it("shows the working tree and switches to committed code", async () => {
    const { onModeChange } = renderHeader(0, {
      review: { mode: "workingTree", modeReason: null },
    });

    expect(button("Working tree").getAttribute("aria-pressed")).toBe("true");
    await act(async () => fireEvent.click(button("Committed")));

    expect(onModeChange).toHaveBeenCalledExactlyOnceWith("committed");
  });

  it("switches back to the working tree from committed code", async () => {
    const { onModeChange } = renderHeader(0, {
      review: { mode: "committed", modeReason: null },
    });

    await act(async () => fireEvent.click(button("Working tree")));

    expect(onModeChange).toHaveBeenCalledExactlyOnceWith("workingTree");
  });

  it("does not switch to the mode already shown", async () => {
    const { onModeChange } = renderHeader(0, {
      review: { mode: "workingTree", modeReason: null },
    });

    await act(async () => fireEvent.click(button("Working tree")));

    expect(onModeChange).not.toHaveBeenCalled();
  });

  it("is disabled with the reason when the branch is not checked out", () => {
    const { onModeChange } = renderHeader(0, {
      review: {
        mode: "committed",
        modeReason: "branch-not-checked-out",
        uncommittedCount: 2,
      },
    });

    expect(button("Working tree").disabled).toBe(true);
    expect(button("Committed").disabled).toBe(true);
    const reason =
      "Branch is not checked out, so only committed code can be shown";
    expect(button("Working tree").title).toBe(reason);
    expect(screen.getByText(`${reason}.`)).toBeTruthy();
    expect(screen.queryByText(/uncommitted/)).toBeNull();
    fireEvent.click(button("Working tree"));
    expect(onModeChange).not.toHaveBeenCalled();
  });

  it("is disabled once the review is closed", () => {
    renderHeader(0, {
      readOnly: true,
      review: { mode: "workingTree", modeReason: null },
    });

    expect(button("Committed").disabled).toBe(true);
  });

  it("is hidden for a server without review modes", () => {
    renderHeader(0, { review: { uncommittedCount: 2 } });

    expect(screen.queryByRole("group", { name: "Code shown" })).toBeNull();
    expect(
      screen.getByText(/2 uncommitted files are not in this review/),
    ).toBeTruthy();
  });

  it("does not warn about uncommitted files the working tree review shows", () => {
    renderHeader(0, {
      review: { mode: "workingTree", modeReason: null, uncommittedCount: 2 },
    });

    expect(screen.queryByText(/not in this review/)).toBeNull();
  });
});

describe("repo", () => {
  it("names the repo with its path on hover, and puts the repo and branch in the tab title", () => {
    renderHeader(0);

    expect(screen.getByText(review.repoName).title).toBe(review.repoRoot);
    expect(screen.queryByRole("link", { name: review.repoName })).toBeNull();
    expect(document.title).toBe(
      `${tabName(review.repoName)} · ${review.branch}`,
    );
  });

  it.each([
    ["Contoso.Beacon.Monitoring", "Beacon.Monitoring"],
    ["Contoso.Cargo.KitSetup.Portal", "KitSetup.Portal"],
    ["Acme.tagging", "Acme.tagging"],
    ["ExoCode", "ExoCode"],
  ])("shortens %s to %s for the tab title", (repoName, expected) => {
    expect(tabName(repoName)).toBe(expected);
  });

  it("links the repo name to the repo's web page in a new window", () => {
    renderHeader(0, {
      review: { repoUrl: "https://dev.azure.com/org/project/_git/app" },
    });

    const link = screen.getByRole("link", {
      name: review.repoName,
    }) as HTMLAnchorElement;
    expect(link.href).toBe("https://dev.azure.com/org/project/_git/app");
    expect(link.target).toBe("_blank");
  });

  it("marks the repo with the ExoCode icon and an Azure DevOps pull request with the Azure DevOps icon", () => {
    renderHeader(0, {
      review: {
        repoUrl: "https://dev.azure.com/org/project/_git/app",
        pullRequest: {
          id: 7,
          title: "Fix",
          url: "https://dev.azure.com/org/project/_git/app/pullrequest/7",
          isDraft: false,
          iteration: 1,
          sourceCommit: null,
          matchesHead: true,
        },
      },
    });

    expect(document.querySelector(".repo-name .exocode-icon")).not.toBeNull();
    expect(
      screen
        .getByRole("link", { name: /PR 7/ })
        .querySelector(".azure-devops-icon"),
    ).not.toBeNull();
  });

  it("links the branch and the remote base to their web pages in a new window", () => {
    renderHeader(0, {
      review: { repoUrl: "https://dev.azure.com/org/project/_git/app" },
    });

    const branch = screen.getByRole("link", {
      name: review.branch,
    }) as HTMLAnchorElement;
    expect(branch.href).toBe(
      "https://dev.azure.com/org/project/_git/app?version=GBfeature%2Fx",
    );
    expect(branch.target).toBe("_blank");
    expect(
      (screen.getByRole("link", { name: "main" }) as HTMLAnchorElement).href,
    ).toBe("https://dev.azure.com/org/project/_git/app?version=GBmain");
  });

  it("does not link a base that exists only on this machine", () => {
    renderHeader(0, {
      review: { repoUrl: "https://github.com/owner/app", baseRef: "main" },
    });

    expect(
      screen.getByRole("link", { name: review.branch }).getAttribute("href"),
    ).toBe("https://github.com/owner/app/tree/feature/x");
    expect(screen.queryByRole("link", { name: "main" })).toBeNull();
  });

  it("does not link branches when the host's address form is not known", () => {
    expect(
      branchWebUrl("https://git.example.com/owner/app", "main"),
    ).toBeNull();
    expect(branchWebUrl(null, "main")).toBeNull();
  });

  it("leaves out the merge base", () => {
    renderHeader(0);

    expect(screen.queryByText(/merge base/)).toBeNull();
  });
});

describe("hints and the uncommitted warning", () => {
  it("explains each mode, sending and finishing in a tooltip", () => {
    renderHeader(2, { review: { mode: "committed", modeReason: null } });

    expect(button("Working tree").title).toBe(modeHints.workingTree);
    expect(button("Committed").title).toBe(modeHints.committed);
    expect(button("Send to agent (2)").title).toBe(sendHint);
    expect(button("Finish review").title).toBe(finishHint);
  });

  it("says to write a comment first when there is nothing to send", () => {
    renderHeader(0);

    expect(button("Send to agent (0)").title).toBe(
      `${sendHint} Write a comment first.`,
    );
  });

  it("switches to the working tree from the uncommitted warning", async () => {
    const { onModeChange } = renderHeader(0, {
      review: { mode: "committed", modeReason: null, uncommittedCount: 1 },
    });

    expect(
      screen.getByText(/1 uncommitted file is not in this review/).textContent,
    ).toContain("Switch to Working tree to see all files.");
    await act(async () => fireEvent.click(button("Switch to Working tree")));

    expect(onModeChange).toHaveBeenCalledWith("workingTree");
  });

  it("only tells a closed review to switch", () => {
    renderHeader(0, {
      readOnly: true,
      review: { mode: "committed", modeReason: null, uncommittedCount: 1 },
    });

    expect(
      screen.getByText(/Switch to Working tree to see all files\./),
    ).toBeTruthy();
    expect(
      screen.queryByRole("button", { name: "Switch to Working tree" }),
    ).toBeNull();
  });
});

describe("the drop-down of the session's reviews", () => {
  it("shows this review until the session's reviews load", () => {
    renderHeader(0);

    const select = screen.getByRole("combobox", {
      name: "Review",
    }) as HTMLSelectElement;
    expect(Array.from(select.options).map((o) => o.text)).toEqual([
      "Review: app · feature/x",
    ]);
    expect(screen.getByText("Session: 1 review")).toBeTruthy();
  });

  it("lists the reviews of one repo together, names a worktree and opens the review picked", () => {
    const onSwitchReview = vi.fn();
    render(
      <Header
        theme="system"
        onThemeChange={() => {}}
        onQuickStart={() => {}}
        review={review}
        drafts={0}
        activity="idle"
        readOnly={false}
        onSend={vi.fn()}
        onFinish={vi.fn()}
        onReopen={vi.fn()}
        onModeChange={vi.fn()}
        onOpenFolder={vi.fn().mockResolvedValue(undefined)}
        sessionReviews={[
          {
            id: "abc",
            repoName: "app",
            branch: "feature/x",
            base: "main",
            worktree: null,
            closed: false,
            level: "in-progress",
          },
          {
            id: "def",
            repoName: "app",
            branch: "feature/z",
            base: "main",
            worktree: "app-z",
            closed: false,
            level: "needs-you",
          },
          {
            id: "ghi",
            repoName: "web",
            branch: "fix/y",
            base: "main",
            worktree: null,
            closed: false,
            level: "done",
          },
        ]}
        onSwitchReview={onSwitchReview}
      />,
    );

    const group = screen.getByRole("group", { name: "app" });
    expect(
      Array.from(group.querySelectorAll("option")).map((o) => o.textContent),
    ).toEqual([
      "Review: app · feature/x",
      "Review: app · feature/z (worktree: app-z) · needs you",
    ]);
    expect(screen.getByText("Session: 3 reviews, 1 needs you")).toBeTruthy();
    fireEvent.change(screen.getByRole("combobox", { name: "Review" }), {
      target: { value: "ghi" },
    });
    expect(onSwitchReview).toHaveBeenCalledWith("ghi");
  });
});

describe("theme list", () => {
  it("lists System and every named theme, showing the current one", () => {
    renderHeader(0, { theme: "ado-dark" });

    const select = screen.getByRole("combobox", {
      name: "Theme",
    }) as HTMLSelectElement;

    expect(Array.from(select.options).map((o) => o.text)).toEqual([
      "System",
      "GitHub Light",
      "GitHub Dark",
      "VS Code Light",
      "VS Code Dark",
      "Azure DevOps Light",
      "Azure DevOps Dark",
    ]);
    expect(select.value).toBe("ado-dark");
  });

  it("reports the theme the developer picks", () => {
    const { onThemeChange } = renderHeader(0);

    fireEvent.change(screen.getByRole("combobox", { name: "Theme" }), {
      target: { value: "github-dark" },
    });

    expect(onThemeChange).toHaveBeenCalledWith("github-dark");
  });
});

describe("open folder", () => {
  it("opens the folder of the review, and names it in the tooltip", async () => {
    const { onOpenFolder } = renderHeader(0);
    expect(button("Open folder").title).toBe("Open C:/dev/app in the file manager of this computer.");
    await act(async () => fireEvent.click(button("Open folder")));
    expect(onOpenFolder).toHaveBeenCalledOnce();
  });

  it("still opens the folder when the review is closed", async () => {
    const { onOpenFolder } = renderHeader(0, { readOnly: true });
    await act(async () => fireEvent.click(button("Open folder")));
    expect(onOpenFolder).toHaveBeenCalledOnce();
  });

  it("is off while the folder opens, and leaves Finish usable", async () => {
    let opened = () => {};
    const { onOpenFolder } = renderHeader(0);
    onOpenFolder.mockReturnValue(new Promise<void>((resolve) => (opened = resolve)));
    await act(async () => fireEvent.click(button("Open folder")));
    expect(button("Open folder").disabled).toBe(true);
    expect(button("Finish review").disabled).toBe(false);
    await act(async () => opened());
    expect(button("Open folder").disabled).toBe(false);
  });
});
