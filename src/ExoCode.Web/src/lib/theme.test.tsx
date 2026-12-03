// @vitest-environment jsdom
import { act, cleanup, renderHook } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { loadTheme, prefsCookie } from "./prefs";
import { applyTheme, effectiveScheme, resolveTheme, themes, useTheme } from "./useColorScheme";

function fakeSystem(dark: boolean) {
  const listeners = new Set<() => void>();
  const media = {
    matches: dark,
    addEventListener: (_: string, listener: () => void) => listeners.add(listener),
    removeEventListener: (_: string, listener: () => void) => listeners.delete(listener),
  };
  vi.stubGlobal("matchMedia", () => media);
  return {
    switchTo(next: boolean) {
      media.matches = next;
      listeners.forEach((listener) => listener());
    },
  };
}

beforeEach(() => {
  document.cookie = `${prefsCookie}=; Max-Age=0; Path=/`;
  delete document.documentElement.dataset.theme;
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("effective scheme", () => {
  it("follows the system only under System", () => {
    expect(effectiveScheme("system", true)).toBe("dark");
    expect(effectiveScheme("system", false)).toBe("light");
    expect(effectiveScheme("vscode-dark", false)).toBe("dark");
    expect(effectiveScheme("github-light", true)).toBe("light");
  });

  it.each(themes.map((t) => [t.id, t.scheme] as const))("gives %s the %s scheme", (id, scheme) => {
    expect(effectiveScheme(id, scheme === "light")).toBe(scheme);
  });
});

describe("applyTheme", () => {
  it.each(themes.map((t) => t.id))("marks the root with %s", (id) => {
    const root = document.createElement("html");

    applyTheme(id, true, root);

    expect(root.dataset.theme).toBe(id);
  });

  it("marks the root with GitHub Light or VS Code Dark under System", () => {
    const root = document.createElement("html");

    applyTheme("system", false, root);
    expect(root.dataset.theme).toBe("github-light");
    applyTheme("system", true, root);
    expect(root.dataset.theme).toBe("vscode-dark");
  });

  it("resolves System from the operating system", () => {
    expect(resolveTheme("system", false)).toBe("github-light");
    expect(resolveTheme("system", true)).toBe("vscode-dark");
    expect(resolveTheme("ado-dark", false)).toBe("ado-dark");
  });
});

describe("useTheme", () => {
  it("shows dark on a light system once a dark theme is chosen, and remembers it", () => {
    fakeSystem(false);
    const { result } = renderHook(() => useTheme());
    expect(result.current.scheme).toBe("light");

    act(() => result.current.setChoice("github-dark"));

    expect(result.current.scheme).toBe("dark");
    expect(document.documentElement.dataset.theme).toBe("github-dark");
    expect(loadTheme()).toBe("github-dark");
  });

  it("follows the system under System without a reload", () => {
    const system = fakeSystem(false);
    const { result } = renderHook(() => useTheme());
    expect(document.documentElement.dataset.theme).toBe("github-light");

    act(() => system.switchTo(true));

    expect(result.current.choice).toBe("system");
    expect(result.current.scheme).toBe("dark");
    expect(document.documentElement.dataset.theme).toBe("vscode-dark");
  });

  it("ignores the system once a theme is chosen", () => {
    const system = fakeSystem(false);
    const { result } = renderHook(() => useTheme());
    act(() => result.current.setChoice("ado-light"));

    act(() => system.switchTo(true));

    expect(result.current.scheme).toBe("light");
    expect(document.documentElement.dataset.theme).toBe("ado-light");
  });

  it("starts with the remembered choice", () => {
    fakeSystem(false);
    renderHook(() => useTheme()).result.current.setChoice("vscode-light");
    cleanup();

    const { result } = renderHook(() => useTheme());

    expect(result.current.choice).toBe("vscode-light");
  });
});
