// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { Watch } from "../api/types";
import watchJson from "../test/watches_w6c4653c4.json";
import { FollowUps } from "./FollowUps";

const followUp = {
  id: "f1",
  outcome: "released",
  outcomeLabel: "When it is released",
  text: "Tell you which stage waits",
  changesThings: false,
  confirmed: false,
  mayRun: true,
  proposedBy: "agent",
  done: false,
  doneNote: null,
};

beforeEach(() => {
  vi.stubGlobal("fetch", vi.fn(async () => new Response(null, { status: 204 })));
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("the follow-ups", () => {
  it("saves the new wording of an agent's follow-up", async () => {
    const watch = { ...watchJson, followUps: [followUp] } as unknown as Watch;
    const onChanged = vi.fn(async () => {});
    const onError = vi.fn();
    render(<FollowUps watch={watch} readOnly={false} onChanged={onChanged} onError={onError} />);

    fireEvent.click(screen.getByRole("button", { name: "Edit" }));
    fireEvent.change(screen.getByLabelText("Follow-up"), { target: { value: "Tell you which stage waits, and for how long" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(onChanged).toHaveBeenCalled());
    expect(onError).not.toHaveBeenCalled();
    const [url, init] = vi.mocked(fetch).mock.calls[0]!;
    expect(String(url)).toBe("/api/watches/w6c4653c4/follow-ups/f1");
    expect(init?.method).toBe("PUT");
    expect(String(init?.body)).toBe('{"text":"Tell you which stage waits, and for how long"}');
  });

  it("closes an open edit when the session closes", () => {
    const watch = { ...watchJson, followUps: [followUp] } as unknown as Watch;
    const props = { watch, onChanged: async () => {}, onError: () => {} };
    const { rerender } = render(<FollowUps {...props} readOnly={false} />);
    fireEvent.click(screen.getByRole("button", { name: "Edit" }));

    rerender(<FollowUps {...props} readOnly />);

    expect(screen.queryByRole("button", { name: "Save" })).toBeNull();
    expect(screen.getByText("Tell you which stage waits")).toBeTruthy();
  });
});
