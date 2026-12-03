// @vitest-environment jsdom
import { describeControls, untitledControls } from "@exo/ui";
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { App } from "./App";
import pipelines from "./test/repos_e01af0780ac0_pipelines.json";
import session from "./test/session.json";
import threads from "./test/threads.json";
import watch from "./test/watches_w6c4653c4.json";

const answers: Record<string, unknown> = {
  "/api/session": session,
  "/api/threads": threads,
  "/api/repos/e01af0780ac0/pipelines": pipelines,
  "/api/watches/w6c4653c4": watch,
  "/api/earlier": [
    {
      sessionId: "a1b2c3",
      lastChanged: "2026-10-27T22:45:20Z",
      running: false,
      watches: [
        {
          id: "w880888ab",
          title: "Recognise ApplicationReviewPassed on replay",
          pullRequestId: 112281,
          repoName: "Contoso.Crews.Boarding",
          pullRequestUrl: "https://dev.azure.com/contoso/Project/_git/Contoso.Crews.Boarding/pullrequest/112281",
        },
      ],
    },
  ],
  "/api/earlier/a1b2c3/watches/w880888ab": watch,
  "/api/finish": {},
};

class FakeEventSource {
  addEventListener() {}
  close() {}
}

beforeEach(() => {
  vi.stubGlobal("EventSource", FakeEventSource);
  vi.stubGlobal("matchMedia", () => ({ matches: false, addEventListener() {}, removeEventListener() {} }));
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string) => {
      const body = answers[url.split("?")[0]!];
      return body === undefined
        ? new Response(JSON.stringify({ error: "not-found" }), { status: 404 })
        : new Response(JSON.stringify(body), { status: 200, headers: { "Content-Type": "application/json" } });
    }),
  );
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("the ExoRelease page", () => {
  it("lists the repo's pipelines, the ones that need you first", async () => {
    window.history.replaceState(null, "", "/release?repo=e01af0780ac0&tab=pipelines");
    render(<App />);

    await waitFor(() => expect(screen.getByText("Pipelines for Contoso.Crews.Boarding")).toBeTruthy());
    expect(screen.getAllByRole("row").length).toBeGreaterThan(5);
  });

  it("opens the watch with its banner and the release map", async () => {
    window.history.replaceState(null, "", "/release?repo=e01af0780ac0&watch=w6c4653c4");
    render(<App />);

    await waitFor(() => expect(screen.getByRole("status", { name: "Released to Prod" })).toBeTruthy());
    expect(screen.getByRole("region", { name: "Release map" })).toBeTruthy();
    expect(screen.getAllByRole("button", { name: /Production Deployment: Passed/ }).length).toBe(1);
  });

  it("links the banner's pull request to Azure DevOps", async () => {
    const url = "https://dev.azure.com/contoso/Project/_git/Contoso.Crews.Boarding/pullrequest/112852";
    answers["/api/watches/w6c4653c4"] = { ...watch, pullRequestId: 112852, pullRequestUrl: url };
    try {
      window.history.replaceState(null, "", "/release?repo=e01af0780ac0&watch=w6c4653c4");
      render(<App />);

      const link = await screen.findByRole("link", { name: "PR 112852" });
      expect(link.getAttribute("href")).toBe(url);
      expect(link.getAttribute("target")).toBe("_blank");
    } finally {
      answers["/api/watches/w6c4653c4"] = watch;
    }
  });

  it("opens a new thread under a stage from its thread button", async () => {
    window.history.replaceState(null, "", "/release?repo=e01af0780ac0&watch=w6c4653c4");
    render(<App />);

    const button = await screen.findByRole("button", { name: /Start a thread with the agent about this: stage Staging Deployment/ });
    fireEvent.click(button);

    expect(await screen.findByRole("textbox", { name: "New comment" })).toBeTruthy();
    expect(screen.getByText(/New thread on Staging Deployment/)).toBeTruthy();
  });

  it("shows the Session tab with the repo and its local path", async () => {
    window.history.replaceState(null, "", "/release?tab=session&repo=e01af0780ac0");
    render(<App />);

    await waitFor(() => expect(screen.getByText("C:/dev/Contoso.Crews.Boarding")).toBeTruthy());
  });

  it("shows the banner's state as the key's large icon, with no environment badges", async () => {
    window.history.replaceState(null, "", "/release?repo=e01af0780ac0&watch=w6c4653c4");
    const { container } = render(<App />);

    await waitFor(() => expect(screen.getByRole("status", { name: "Released to Prod" })).toBeTruthy());
    expect(container.querySelector(".status-banner .status-banner-icon.state-passed")).not.toBeNull();
    expect(container.querySelector(".status-banner .env-chip")).toBeNull();
  });

  it("opens the map's key in a dialog, every item with its icon", async () => {
    window.history.replaceState(null, "", "/release?repo=e01af0780ac0&watch=w6c4653c4");
    render(<App />);
    await waitFor(() => expect(screen.getByRole("region", { name: "Release map" })).toBeTruthy());
    expect(screen.queryByText(/Large stages are environments/)).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Key" }));

    const key = screen.getByRole("dialog", { name: "Map key" });
    const items = key.querySelectorAll("li");
    expect(items.length).toBe(11);
    for (const item of items) expect(item.querySelector(".map-key-icon")?.firstElementChild).toBeTruthy();
    expect(key.textContent).toContain("Failed, covered by a later run");
  });

  it("adds a follow-up without asking whether it changes things", async () => {
    window.history.replaceState(null, "", "/release?repo=e01af0780ac0&watch=w6c4653c4");
    render(<App />);
    await waitFor(() => expect(screen.getByRole("region", { name: "Release map" })).toBeTruthy());

    fireEvent.click(screen.getByRole("button", { name: /Add follow-up/ }));

    expect(screen.getByLabelText("What the agent does")).toBeTruthy();
    expect(screen.queryByRole("checkbox")).toBeNull();
  });

  it.each([
    ["the pipelines", "/release?repo=e01af0780ac0&tab=pipelines"],
    ["the change tab", "/release?repo=e01af0780ac0"],
    ["a watch", "/release?repo=e01af0780ac0&watch=w6c4653c4"],
    ["the session", "/release?repo=e01af0780ac0&tab=session"],
    ["the conversation", "/release?repo=e01af0780ac0&tab=conversation"],
  ])("gives every control on %s a tooltip", async (_, address) => {
    window.history.replaceState(null, "", address);
    render(<App />);
    await waitFor(() => expect(screen.getByRole("button", { name: /Send to agent/ })).toBeTruthy());
    await new Promise((resolve) => setTimeout(resolve, 50));

    expect(describeControls(untitledControls(document.body))).toEqual([]);
  });

  it("opens on the repo's first watched change, with the watched changes beside the map", async () => {
    window.history.replaceState(null, "", "/release?repo=e01af0780ac0");
    render(<App />);

    await waitFor(() => expect(screen.getByRole("status", { name: "Released to Prod" })).toBeTruthy());
    const list = screen.getByRole("complementary", { name: "Changes watched in this repo" });
    expect(list.querySelector("[aria-current='true']")).not.toBeNull();
    expect(window.location.search).toContain("watch=w6c4653c4");
  });

  it("lists the watched changes in the header's drop-down, under their repo", async () => {
    window.history.replaceState(null, "", "/release?repo=e01af0780ac0");
    render(<App />);

    const select = (await screen.findByRole("combobox", { name: "Change" })) as HTMLSelectElement;
    await waitFor(() => expect(select.value).toBe("e01af0780ac0/w6c4653c4"));
    expect(select.querySelector("optgroup")?.getAttribute("label")).toBe("Contoso.Crews.Boarding");
    expect(select.selectedOptions[0]?.textContent).toBe("Change: d194a87");
  });

  it("offers nothing that changes things once the session is closed", async () => {
    answers["/api/session"] = { ...session, closed: true };
    window.history.replaceState(null, "", "/release?repo=e01af0780ac0&tab=pipelines");
    render(<App />);
    await waitFor(() => expect(screen.getByText("Pipelines for Contoso.Crews.Boarding")).toBeTruthy());

    expect(screen.queryByRole("button", { name: "Refresh" })).toBeNull();
    expect(screen.queryByRole("button", { name: /Watch this/ })).toBeNull();
    answers["/api/session"] = session;
  });

  it("draws one lane per pipeline and names its later runs on it", async () => {
    window.history.replaceState(null, "", "/release?repo=e01af0780ac0&watch=w6c4653c4");
    const { container } = render(<App />);

    await waitFor(() => expect(screen.getByRole("region", { name: "Release map" })).toBeTruthy());
    expect(container.querySelectorAll(".map-row-label")).toHaveLength(2);
    expect(container.querySelector(".also-in")?.textContent).toBe("Also in 20261025.1, 20261026.1");
  });

  it("watches a pull request by its number from the change tab", async () => {
    window.history.replaceState(null, "", "/release?repo=e01af0780ac0");
    render(<App />);
    await waitFor(() => expect(screen.getByLabelText("Watch a pull request")).toBeTruthy());

    fireEvent.change(screen.getByLabelText("Watch a pull request"), { target: { value: "112852" } });
    fireEvent.click(screen.getByRole("button", { name: "Watch" }));

    await waitFor(() =>
      expect(vi.mocked(fetch).mock.calls.some(([url, init]) => String(url) === "/api/repos/e01af0780ac0/watches" && String(init?.body) === '{"pullRequestId":112852}')).toBe(true),
    );
  });

  it("brings a watch from an earlier session into this one", async () => {
    window.history.replaceState(null, "", "/release?repo=e01af0780ac0");
    render(<App />);
    await waitFor(() => expect(screen.getByRole("region", { name: "Watches from earlier sessions" })).toBeTruthy());
    expect(screen.getByText("Recognise ApplicationReviewPassed on replay")).toBeTruthy();
    expect(screen.getByRole("link", { name: "PR 112281" }).getAttribute("href")).toBe(
      "https://dev.azure.com/contoso/Project/_git/Contoso.Crews.Boarding/pullrequest/112281",
    );

    fireEvent.click(screen.getByRole("button", { name: "Bring here" }));

    await waitFor(() =>
      expect(vi.mocked(fetch).mock.calls.some(([url, init]) => String(url) === "/api/earlier/a1b2c3/watches/w880888ab" && init?.method === "POST")).toBe(true),
    );
  });

  it("finishes the session from the header after a confirm, and closes the tab", async () => {
    const close = vi.spyOn(window, "close").mockImplementation(() => {});
    window.history.replaceState(null, "", "/release?repo=e01af0780ac0");
    render(<App />);
    await waitFor(() => expect(screen.getByRole("button", { name: "Finish" })).toBeTruthy());

    fireEvent.click(screen.getByRole("button", { name: "Finish" }));
    expect(screen.getByRole("group", { name: "Confirm finish" }).textContent).toContain("Stop watching");
    fireEvent.click(screen.getByRole("button", { name: "Finish" }));

    await waitFor(() => expect(vi.mocked(fetch).mock.calls.some(([url, init]) => String(url) === "/api/finish" && init?.method === "POST")).toBe(true));
    await waitFor(() => expect(close).toHaveBeenCalled());
    close.mockRestore();
  });
});
