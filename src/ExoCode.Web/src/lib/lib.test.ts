import { describe, expect, it } from "vitest";
import { isHelmTemplate, knownLanguages, languageFor } from "./languages";
import { shikiLanguageLoaders } from "./shikiLanguages";
import { allChangesFromSearch, reviewIdFromPath, selectedFileFromSearch, withAllChanges, withSelectedFile } from "./location";
import { defaultSidebarWidth, loadDiffLayout, loadSidebarWidth, loadTheme, loadWrapLines, prefsCookie, saveDiffLayout, saveSidebarWidth, saveTheme, saveWrapLines } from "./prefs";
import { formatSize } from "./format";

describe("location", () => {
  it("reads the review id from the route", () => {
    expect(reviewIdFromPath("/reviews/a1b2c3d4e5f6")).toBe("a1b2c3d4e5f6");
    expect(reviewIdFromPath("/reviews/a1b2c3d4e5f6/")).toBe("a1b2c3d4e5f6");
  });

  it("has no review id outside the route", () => {
    expect(reviewIdFromPath("/")).toBeNull();
    expect(reviewIdFromPath("/reviews/abc/extra")).toBeNull();
  });

  it("reads the selected file", () => {
    expect(selectedFileFromSearch("?file=src%2Fa.cs")).toBe("src/a.cs");
    expect(selectedFileFromSearch("")).toBeNull();
  });

  it("sets the selected file and keeps other parameters", () => {
    expect(withSelectedFile("http://127.0.0.1:5000/reviews/abc?x=1", "src/a b.cs")).toBe("/reviews/abc?x=1&file=src%2Fa+b.cs");
  });

  it("replaces and removes the selected file", () => {
    expect(withSelectedFile("http://h/reviews/abc?file=a.cs", "b.cs")).toBe("/reviews/abc?file=b.cs");
    expect(withSelectedFile("http://h/reviews/abc?file=a.cs", null)).toBe("/reviews/abc");
  });

  it("switches between All changes and one file", () => {
    expect(withAllChanges("http://h/reviews/abc?file=a.cs&x=1")).toBe("/reviews/abc?x=1&view=all");
    expect(allChangesFromSearch("?x=1&view=all")).toBe(true);
    expect(withSelectedFile("http://h/reviews/abc?view=all", "b.cs")).toBe("/reviews/abc?file=b.cs");
    expect(allChangesFromSearch("?file=b.cs")).toBe(false);
  });
});

describe("page settings", () => {
  /** Keeps the name=value part of each cookie set, as a browser sends it back. */
  const cookies = (initial = "") => {
    let jar = initial;
    const written: string[] = [];
    return {
      get: () => jar,
      set: (cookie: string) => {
        written.push(cookie);
        jar = cookie.split(";")[0]!;
      },
      written,
    };
  };

  const broken = {
    get: () => {
      throw new Error("blocked");
    },
    set: () => {
      throw new Error("blocked");
    },
  };

  it("defaults to side-by-side and the system theme", () => {
    expect(loadDiffLayout(cookies())).toBe("split");
    expect(loadTheme(cookies())).toBe("system");
  });

  it("keeps lines on one row until wrapping is turned on, and remembers it", () => {
    const jar = cookies();
    expect(loadWrapLines(jar)).toBe(false);

    saveWrapLines(true, jar);

    expect(loadWrapLines(jar)).toBe(true);
  });

  it("keeps both settings in one cookie for the whole host", () => {
    const jar = cookies();

    saveDiffLayout("unified", jar);
    saveTheme("vscode-dark", jar);

    expect(loadDiffLayout(jar)).toBe("unified");
    expect(loadTheme(jar)).toBe("vscode-dark");
    expect(jar.get()).toMatch(new RegExp(`^${prefsCookie}=`));
    expect(jar.written.at(-1)).toContain("Path=/");
    expect(jar.written.at(-1)).toContain("SameSite=Strict");
    expect(jar.written.at(-1)).toMatch(/Max-Age=\d+/);
  });

  it("remembers the file list width with the other settings", () => {
    const jar = cookies();
    expect(loadSidebarWidth(jar)).toBe(defaultSidebarWidth);

    saveTheme("ado-dark", jar);
    saveSidebarWidth(412.4, jar);

    expect(loadSidebarWidth(jar)).toBe(412);
    expect(loadTheme(jar)).toBe("ado-dark");
  });

  it("finds the cookie among others", () => {
    const jar = cookies();
    saveTheme("github-light", jar);

    expect(loadTheme(cookies(`other=1; ${jar.get()}; more=2`))).toBe("github-light");
  });

  it.each([
    ["light", "github-light"],
    ["dark", "vscode-dark"],
    ["vscode-light", "vscode-light"],
    ["system", "system"],
  ])("loads the stored theme %s as %s", (stored, loaded) => {
    expect(loadTheme(cookies(`${prefsCookie}=${encodeURIComponent(JSON.stringify({ theme: stored }))}`))).toBe(loaded);
  });

  it("ignores a cookie it cannot read", () => {
    expect(loadTheme(cookies(`${prefsCookie}=not-json`))).toBe("system");
    expect(loadTheme(cookies(`${prefsCookie}=${encodeURIComponent('{"theme":"purple"}')}`))).toBe("system");
  });

  it("survives cookies that throw", () => {
    expect(() => saveDiffLayout("unified", broken)).not.toThrow();
    expect(() => saveTheme("vscode-dark", broken)).not.toThrow();
    expect(loadDiffLayout(broken)).toBe("split");
    expect(loadTheme(broken)).toBe("system");
  });
});

describe("languages", () => {
  it("maps known extensions", () => {
    expect(languageFor("src/a.cs")).toEqual({ shiki: "csharp", diff: "csharp" });
    expect(languageFor("web/App.tsx")).toEqual({ shiki: "tsx", diff: "tsx" });
  });

  it("maps well-known file names", () => {
    expect(languageFor("Dockerfile").shiki).toBe("dockerfile");
  });

  it("has a grammar loader for every Shiki language it names", () => {
    const missing = knownLanguages().filter((l) => !(l.shiki in shikiLanguageLoaders));

    expect(missing).toEqual([]);
  });

  it("tells Helm templates apart by path", () => {
    expect(isHelmTemplate("charts/api/templates/deployment.yaml")).toBe(true);
    expect(isHelmTemplate("charts/api/templates/sub/service.yml")).toBe(true);
    expect(isHelmTemplate("charts/api/templates/NOTES.txt")).toBe(true);
    expect(isHelmTemplate("charts/api/templates/_helpers.tpl")).toBe(true);
    expect(isHelmTemplate("charts/api/values.yaml")).toBe(false);
    expect(isHelmTemplate("charts/api/Chart.yaml")).toBe(false);
    expect(isHelmTemplate("docs/templates/readme.md")).toBe(false);
    expect(languageFor("charts/api/templates/deployment.yaml")).toEqual({ shiki: "helm", diff: "helm" });
    expect(languageFor("charts/api/values.yaml")).toEqual({ shiki: "yaml", diff: "yaml" });
  });

  it("falls back to plain text", () => {
    expect(languageFor("notes.unknownext")).toEqual({ shiki: "text", diff: "plaintext" });
    expect(languageFor("LICENSE")).toEqual({ shiki: "text", diff: "plaintext" });
  });
});

describe("formatSize", () => {
  it("formats bytes, kilobytes and megabytes", () => {
    expect(formatSize(512)).toBe("512 B");
    expect(formatSize(2048)).toBe("2.0 KB");
    expect(formatSize(3 * 1024 * 1024)).toBe("3.0 MB");
  });
});
