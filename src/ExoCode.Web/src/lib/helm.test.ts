import { highlighter } from "@git-diff-view/file";
import { createHighlighterCore } from "shiki/core";
import { createJavaScriptRegexEngine } from "shiki/engine/javascript";
import { describe, expect, it } from "vitest";
import helmGrammar from "./helmShiki";
import { registerHelm } from "./helmHighlightJs";

const manifest = 'replicas: {{ .Values.replicaCount }}\nimage: "{{ .Values.image }}:{{ .Chart.AppVersion }}"\n';
const helpers = '{{- define "api.name" -}}\n{{ include "api.chart" . | trunc 63 }}\n{{- end }}\n';

type Explained = { text: string; parts: { text: string; scopes: string[] }[] };

async function tokensOf(code: string): Promise<Explained[]> {
  const shiki = await createHighlighterCore({
    themes: [import("@shikijs/themes/github-light")],
    langs: [helmGrammar],
    engine: createJavaScriptRegexEngine({ forgiving: true }),
  });
  const { tokens } = shiki.codeToTokens(code, { lang: "helm", theme: "github-light", includeExplanation: true });
  return tokens.flat().map((token) => ({
    text: token.content,
    parts: (token.explanation ?? []).map((part) => ({ text: part.content, scopes: part.scopes.map((s) => s.scopeName) })),
  }));
}

/** The scopes of the pieces that make up `text`, which the highlighter may split or merge with its neighbours. */
function scopeFor(tokens: Explained[], text: string): string[] {
  const token = tokens.find((t) => t.text.includes(text));
  const inside = token?.parts.filter((p) => p.text.trim() !== "" && text.includes(p.text.trim())) ?? [];
  return inside.flatMap((p) => p.scopes);
}

describe("Helm in read-only code", () => {
  it("colours YAML keys as YAML and template values as template", async () => {
    const tokens = await tokensOf(manifest);

    expect(scopeFor(tokens, "replicas")).toContain("entity.name.tag.yaml");
    expect(scopeFor(tokens, ".Values.replicaCount")).toContain("support.variable.property.helm");
  });

  it("finds a template action inside a YAML string", async () => {
    const tokens = await tokensOf(manifest);

    expect(scopeFor(tokens, ".Chart.AppVersion")).toContain("support.variable.property.helm");
  });

  it("colours keywords, functions and strings in a helper file", async () => {
    const tokens = await tokensOf(helpers);

    expect(scopeFor(tokens, "define")).toContain("keyword.control.helm");
    expect(scopeFor(tokens, "include")).toContain("support.function.helm");
    expect(scopeFor(tokens, '"api.chart"')).toContain("string.quoted.double.helm");
  });
});

type Node = { type: string; value?: string; properties?: { className?: string[] }; children?: Node[] };

function classesOf(node: Node, text: string, classes: string[] = []): string[] | null {
  const own = [...classes, ...(node.properties?.className ?? [])];
  if (node.type === "text" && node.value?.includes(text)) return own;
  for (const child of node.children ?? []) {
    const found = classesOf(child, text, own);
    if (found) return found;
  }
  return null;
}

describe("Helm in the diff", () => {
  registerHelm();
  const engine = highlighter.getHighlighterEngine();

  it("registers once", () => {
    registerHelm();

    expect(engine.registered("helm")).toBe(true);
  });

  it("colours YAML keys as YAML and template values as template", () => {
    const tree = engine.highlight("helm", manifest) as Node;

    expect(classesOf(tree, "replicas")).toContain("hljs-attr");
    expect(classesOf(tree, ".Values.replicaCount")).toContain("hljs-template-variable");
  });

  it("colours keywords and functions in a helper file", () => {
    const tree = engine.highlight("helm", helpers) as Node;

    expect(classesOf(tree, "define")).toContain("hljs-keyword");
    expect(classesOf(tree, "include")).toContain("hljs-built_in");
  });
});
