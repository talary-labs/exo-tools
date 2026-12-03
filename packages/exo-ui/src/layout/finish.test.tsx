// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { FinishButton } from "./FinishButton";

afterEach(cleanup);

describe("the Finish button", () => {
  it("asks first, naming what it ends and the drafts it sends", async () => {
    const finish = vi.fn(async () => undefined);
    render(<FinishButton ends="Stop watching 3 changes" drafts={2} finished={false} closed={false} onFinish={finish} />);

    fireEvent.click(screen.getByRole("button", { name: "Finish" }));
    expect(screen.getByRole("group", { name: "Confirm finish" }).textContent).toContain("Stop watching 3 changes, send 2 drafts and finish?");
    expect(finish).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole("button", { name: "Finish" }));

    await waitFor(() => expect(finish).toHaveBeenCalled());
  });

  it("says Claude is wrapping up once finished, and shows nothing once closed", () => {
    const { rerender } = render(<FinishButton ends="x" drafts={0} finished closed={false} onFinish={async () => undefined} />);
    expect(screen.getByRole("status").textContent).toBe("Finished. Claude is wrapping up.");

    rerender(<FinishButton ends="x" drafts={0} finished closed onFinish={async () => undefined} />);
    expect(screen.queryByRole("status")).toBeNull();
  });
});
