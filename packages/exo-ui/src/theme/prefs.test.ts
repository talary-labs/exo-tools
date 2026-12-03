import { describe, expect, it } from "vitest";
import { loadTheme, prefsCookie, readPrefs, saveTheme, writePrefs, type CookieJar } from "./prefs";

function jar(initial = ""): CookieJar {
  let value = initial;
  return { get: () => value, set: (cookie) => (value = cookie.split(";")[0]!) };
}

describe("preferences", () => {
  it("keep one cookie for every Exo tool, so a theme follows the engineer across tools", () => {
    const cookies = jar();
    saveTheme("ado-dark", cookies);

    expect(cookies.get().startsWith(`${prefsCookie}=`)).toBe(true);
    expect(loadTheme(cookies)).toBe("ado-dark");
  });

  it("keep a tool's own choices beside the theme", () => {
    const cookies = jar();
    saveTheme("github-dark", cookies);
    writePrefs({ diffLayout: "unified" }, cookies);

    expect(readPrefs(cookies)).toEqual({ theme: "github-dark", diffLayout: "unified" });
  });

  it("fall back to System for a theme it does not know", () => {
    expect(loadTheme(jar(`${prefsCookie}=${encodeURIComponent('{"theme":"purple"}')}`))).toBe("system");
  });
});
