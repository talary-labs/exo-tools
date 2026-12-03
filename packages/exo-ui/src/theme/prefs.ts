export type ColorScheme = "light" | "dark";

/** The named themes in the order the theme list shows them; every Exo tool offers the same ones. */
export const themes = [
  { id: "github-light", label: "GitHub Light", scheme: "light" },
  { id: "github-dark", label: "GitHub Dark", scheme: "dark" },
  { id: "vscode-light", label: "VS Code Light", scheme: "light" },
  { id: "vscode-dark", label: "VS Code Dark", scheme: "dark" },
  { id: "ado-light", label: "Azure DevOps Light", scheme: "light" },
  { id: "ado-dark", label: "Azure DevOps Dark", scheme: "dark" },
] as const satisfies readonly { id: string; label: string; scheme: ColorScheme }[];

export type ThemeId = (typeof themes)[number]["id"];

const themeIds: readonly string[] = themes.map((t) => t.id);

export type ThemeChoice = "system" | ThemeId;

/** Choices stored before the themes were named after their source. */
const renamedThemes: Record<string, ThemeId> = { light: "github-light", dark: "vscode-dark" };

export function parseTheme(value: unknown): ThemeChoice | undefined {
  if (typeof value !== "string") return undefined;
  if (Object.hasOwn(renamedThemes, value)) return renamedThemes[value];
  return value === "system" || themeIds.includes(value) ? (value as ThemeChoice) : undefined;
}

/**
 * A cookie, not localStorage, because each tool's server port changes on each start and cookies ignore the port.
 * One cookie for every Exo tool, so a theme chosen in one tool shows in all of them.
 */
export const prefsCookie = "exo_prefs";

const oneYearSeconds = 365 * 24 * 60 * 60;

export interface CookieJar {
  get(): string;
  set(cookie: string): void;
}

export const documentCookies: CookieJar = {
  get: () => document.cookie,
  set: (cookie) => {
    document.cookie = cookie;
  },
};

/** Every stored choice as saved; each reader checks the values it takes. */
export function readPrefs(jar: CookieJar = documentCookies): Record<string, unknown> {
  try {
    const entry = jar
      .get()
      .split(";")
      .map((part) => part.trim())
      .find((part) => part.startsWith(`${prefsCookie}=`));
    if (!entry) return {};
    const parsed: unknown = JSON.parse(decodeURIComponent(entry.slice(prefsCookie.length + 1)));
    return typeof parsed === "object" && parsed !== null ? (parsed as Record<string, unknown>) : {};
  } catch {
    return {};
  }
}

/** Saves the given choices beside the ones already stored. */
export function writePrefs(change: Record<string, unknown>, jar: CookieJar = documentCookies): void {
  try {
    const value = encodeURIComponent(JSON.stringify({ ...readPrefs(jar), ...change }));
    jar.set(`${prefsCookie}=${value}; Max-Age=${oneYearSeconds}; Path=/; SameSite=Strict`);
  } catch {
    // Blocked cookies only lose the remembered choice.
  }
}

export function loadTheme(jar: CookieJar = documentCookies): ThemeChoice {
  return parseTheme(readPrefs(jar).theme) ?? "system";
}

export function saveTheme(theme: ThemeChoice, jar: CookieJar = documentCookies): void {
  writePrefs({ theme }, jar);
}
