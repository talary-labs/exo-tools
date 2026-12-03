// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";
import type { AzureDevOpsState, AzureDevOpsStatus } from "../api/types";
import { AzureDevOpsNotice } from "./AzureDevOpsNotice";

const status = (state: AzureDevOpsState, message: string | null = null): AzureDevOpsStatus => ({
  state,
  message,
  fetchedAt: null,
  loading: false,
});

afterEach(() => {
  cleanup();
  window.sessionStorage.clear();
});

describe("the Azure DevOps notice", () => {
  it.each<[AzureDevOpsState, string]>([
    ["az-missing", "Install the Azure CLI"],
    ["extension-missing", "az extension add --name azure-devops"],
    ["not-logged-in", "Run az login"],
    ["no-pull-request", "No active pull request for this branch"],
  ])("shows a notice for %s", (state, text) => {
    render(<AzureDevOpsNotice reviewId="abc" status={status(state)} />);

    expect(screen.getByRole("status").textContent).toContain(text);
  });

  it("says the last fetch failed with the server's message", () => {
    render(<AzureDevOpsNotice reviewId="abc" status={status("error", "TF400898: An internal error occurred.")} />);

    expect(screen.getByRole("status").textContent).toContain("The last fetch of pull request comments failed. TF400898");
  });

  it.each<AzureDevOpsState>(["ok", "not-azure-devops"])("shows nothing for %s", (state) => {
    const { container } = render(<AzureDevOpsNotice reviewId="abc" status={status(state)} />);

    expect(container.textContent).toBe("");
  });

  it("stays dismissed for the session", () => {
    const { unmount } = render(<AzureDevOpsNotice reviewId="abc" status={status("not-logged-in")} />);

    fireEvent.click(screen.getByRole("button", { name: "Dismiss" }));
    expect(screen.queryByRole("status")).toBeNull();

    unmount();
    render(<AzureDevOpsNotice reviewId="abc" status={status("not-logged-in")} />);
    expect(screen.queryByRole("status")).toBeNull();
  });

  it("shows again when the state changes", () => {
    const { rerender } = render(<AzureDevOpsNotice reviewId="abc" status={status("not-logged-in")} />);
    fireEvent.click(screen.getByRole("button", { name: "Dismiss" }));

    rerender(<AzureDevOpsNotice reviewId="abc" status={status("error", "Timed out")} />);

    expect(screen.getByRole("status").textContent).toContain("Timed out");
  });
});
