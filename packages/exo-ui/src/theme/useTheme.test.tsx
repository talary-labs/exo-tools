// @vitest-environment jsdom
import { act, cleanup, render } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { saveTheme } from "./prefs";
import { useTheme } from "./useTheme";

function Page() {
  useTheme();
  return null;
}

beforeEach(() => {
  vi.stubGlobal("matchMedia", () => ({ matches: false, addEventListener() {}, removeEventListener() {} }));
  saveTheme("github-light");
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("the theme", () => {
  it("follows a choice made in another tool once the engineer comes back to the page", () => {
    render(<Page />);
    expect(document.documentElement.dataset.theme).toBe("github-light");

    saveTheme("github-dark");
    act(() => {
      window.dispatchEvent(new Event("focus"));
    });

    expect(document.documentElement.dataset.theme).toBe("github-dark");
  });
});
