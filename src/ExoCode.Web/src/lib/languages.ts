export interface Language {
  /** Shiki language id for read-only code. */
  shiki: string;
  /** Highlighter language for the diff view. */
  diff: string;
}

const plain: Language = { shiki: "text", diff: "plaintext" };

const same = (id: string): Language => ({ shiki: id, diff: id });

const byExtension: Record<string, Language> = {
  cs: same("csharp"),
  csx: same("csharp"),
  fs: same("fsharp"),
  fsx: same("fsharp"),
  vb: { shiki: "vb", diff: "vbnet" },
  ts: same("typescript"),
  mts: same("typescript"),
  cts: same("typescript"),
  tsx: same("tsx"),
  js: same("javascript"),
  mjs: same("javascript"),
  cjs: same("javascript"),
  jsx: same("jsx"),
  json: same("json"),
  jsonc: { shiki: "jsonc", diff: "json" },
  csproj: same("xml"),
  fsproj: same("xml"),
  props: same("xml"),
  targets: same("xml"),
  slnx: same("xml"),
  xml: same("xml"),
  config: same("xml"),
  resx: same("xml"),
  html: { shiki: "html", diff: "xml" },
  htm: { shiki: "html", diff: "xml" },
  svg: same("xml"),
  cshtml: { shiki: "razor", diff: "xml" },
  razor: { shiki: "razor", diff: "xml" },
  css: same("css"),
  scss: same("scss"),
  less: same("less"),
  md: same("markdown"),
  markdown: same("markdown"),
  yml: same("yaml"),
  yaml: same("yaml"),
  toml: { shiki: "toml", diff: "ini" },
  ini: same("ini"),
  editorconfig: same("ini"),
  py: same("python"),
  go: same("go"),
  rs: same("rust"),
  java: same("java"),
  kt: same("kotlin"),
  kts: same("kotlin"),
  swift: same("swift"),
  rb: same("ruby"),
  php: same("php"),
  lua: same("lua"),
  c: same("c"),
  h: same("c"),
  cpp: same("cpp"),
  hpp: same("cpp"),
  sql: same("sql"),
  sh: { shiki: "shellscript", diff: "bash" },
  bash: { shiki: "shellscript", diff: "bash" },
  ps1: same("powershell"),
  psm1: same("powershell"),
  bicep: { shiki: "bicep", diff: "plaintext" },
  graphql: same("graphql"),
  gql: same("graphql"),
  proto: { shiki: "proto", diff: "protobuf" },
  diff: same("diff"),
  patch: same("diff"),
  vue: same("vue"),
};

const byFileName: Record<string, Language> = {
  dockerfile: same("dockerfile"),
  makefile: same("makefile"),
};

const helm = same("helm");

/** Helm templates are told apart by path alone: `.tpl` files, and YAML or text under a `templates` folder. */
export function isHelmTemplate(path: string): boolean {
  const parts = path.toLowerCase().split("/");
  const name = parts[parts.length - 1] ?? "";
  if (name.endsWith(".tpl")) return true;
  return parts.slice(0, -1).includes("templates") && /\.(ya?ml|txt)$/.test(name);
}

export const knownLanguages = (): Language[] => [...Object.values(byExtension), ...Object.values(byFileName), helm];

export function languageFor(path: string): Language {
  if (isHelmTemplate(path)) return helm;
  const name = (path.split("/").pop() ?? "").toLowerCase();
  const fromName = byFileName[name];
  if (fromName) return fromName;
  const dot = name.lastIndexOf(".");
  if (dot < 0) return plain;
  return byExtension[name.slice(dot + 1)] ?? plain;
}
