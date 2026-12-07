import { Fragment, useCallback, useEffect, useId, useState, type CSSProperties } from "react";
import type { HighlighterCore, LanguageRegistration, ThemedToken } from "shiki/core";
import type { Thread } from "../api/types";
import { useComments } from "../comments/CommentsContext";
import { highlightCss, highlightRows } from "../comments/lineSelection";
import { LineExtras } from "../comments/ThreadView";
import { lineKey, type LineRange } from "../comments/threads";
import { useLineSelection } from "../comments/useLineSelection";
import { languageFor } from "../lib/languages";
import { shikiLanguageLoaders } from "../lib/shikiLanguages";
import { useWrapLines } from "../lib/useWrapLines";
import { useStepsOf } from "../explanations/explanations";

let highlighter: Promise<HighlighterCore> | null = null;

/** Each Shiki theme is also the key of its `--shiki-<key>` colour variables in styles.css. */
const shikiThemes = {
  "github-light": () => import("@shikijs/themes/github-light"),
  "github-dark": () => import("@shikijs/themes/github-dark"),
  "light-plus": () => import("@shikijs/themes/light-plus"),
  "dark-plus": () => import("@shikijs/themes/dark-plus"),
};

const themeOptions = Object.fromEntries(Object.keys(shikiThemes).map((name) => [name, name]));

function getHighlighter(): Promise<HighlighterCore> {
  highlighter ??= Promise.all([import("shiki/core"), import("shiki/engine/javascript")]).then(
    ([{ createHighlighterCore }, { createJavaScriptRegexEngine }]) =>
      createHighlighterCore({
        themes: Object.values(shikiThemes).map((load) => load()),
        langs: [],
        engine: createJavaScriptRegexEngine({ forgiving: true }),
      }),
  );
  return highlighter;
}

/** Tokenises with every theme's colours as CSS variables; unknown or failing languages fall back to plain text. */
async function tokenize(code: string, lang: string): Promise<ThemedToken[][]> {
  const shiki = await getHighlighter();
  const options = { themes: themeOptions, defaultColor: false } as const;
  const loader = shikiLanguageLoaders[lang];
  if (loader) {
    try {
      if (!shiki.getLoadedLanguages().includes(lang)) {
        const grammar = (await loader()) as { default: LanguageRegistration[] };
        await shiki.loadLanguage(grammar.default);
      }
      return shiki.codeToTokens(code, { lang, ...options }).tokens;
    } catch {
      // A grammar that fails to load or run still leaves the file readable as plain text.
    }
  }
  return shiki.codeToTokens(code, { lang: "text", ...options }).tokens;
}

interface CodeViewProps {
  path: string;
  code: string;
  /** Threads by `lineKey`, as placed for this file. */
  placed: Map<string, Thread[]>;
  highlights: LineRange[];
  /** The lines a pointer link highlights, when they are in this file. */
  pointer?: LineRange | null;
}

/** A read-only file with the same commenting gutter as the diff, on the branch side. */
export function CodeView({ path, code: content, placed, highlights, pointer = null }: CodeViewProps) {
  const code = content.endsWith("\n") ? content.slice(0, -1) : content;
  const lines = code.split("\n");
  const [tokens, setTokens] = useState<ThemedToken[][] | null>(null);
  const comments = useComments();
  const [wrap] = useWrapLines();
  const scopeId = `code-${useId().replace(/[^a-zA-Z0-9_-]/g, "")}`;

  useEffect(() => {
    let cancelled = false;
    setTokens(null);
    tokenize(code, languageFor(path).shiki).then(
      (result) => !cancelled && setTokens(result),
      () => !cancelled && setTokens(null),
    );
    return () => {
      cancelled = true;
    };
  }, [path, code]);

  const startComment = comments.startComment;
  const onSelect = useCallback((range: LineRange) => startComment({ path, ...range }), [startComment, path]);
  const isShown = useCallback((side: string, line: number) => side === "head" && line >= 1 && line <= lines.length, [lines.length]);
  const selection = useLineSelection(!comments.readOnly, isShown, onSelect);

  const pendings = comments.pendings.filter((p) => p.path === path && p.side === "head");
  const steps = useStepsOf(path).filter((placed) => placed.step.side === "head");
  const pointerRows = pointer === null || pointer.side !== "head" ? [] : highlightRows([pointer], (_, line) => ({ row: line, side: null }));
  const selected = [...(selection.selecting ? [selection.selecting] : []), ...pendings];
  const headRows = (ranges: LineRange[]) => highlightRows(ranges, (side, line) => (side === "head" ? { row: line, side: null } : null));

  return (
    <div className={`code${comments.readOnly ? "" : " commentable"}${wrap ? " wrap" : ""}`} id={scopeId}>
      {/* Later rules win: the lines being selected show over the pointed lines, which show over threads. */}
      <style>{highlightCss(scopeId, headRows(highlights))}</style>
      <style>{highlightCss(scopeId, pointerRows, "pointer-highlight")}</style>
      <style>{highlightCss(scopeId, headRows(selected))}</style>
      <table className="code-table" onPointerDown={selection.onPointerDown} onPointerOver={selection.onPointerOver}>
        <tbody>
          {lines.map((text, i) => {
            const n = i + 1;
            const threads = placed.get(lineKey("head", n)) ?? [];
            const newComments = pendings.filter((p) => p.endLine === n);
            const lineSteps = steps.filter((placed) => placed.step.endLine === n);
            return (
              <Fragment key={n}>
                <tr data-side="new" data-line={n}>
                  <td className="diff-line-new-num code-num">
                    <span data-line-num={n}>{n}</span>
                  </td>
                  <td className="code-line">
                    {tokens?.[i]
                      ? tokens[i]!.map((token, j) => (
                          <span key={j} style={token.htmlStyle as CSSProperties | undefined}>
                            {token.content}
                          </span>
                        ))
                      : <span className="plain">{text}</span>}
                  </td>
                </tr>
                {(threads.length > 0 || newComments.length > 0 || lineSteps.length > 0) && (
                  <tr className="code-extend">
                    <td colSpan={2}>
                      <LineExtras data={{ threads, newComments, steps: lineSteps }} />
                    </td>
                  </tr>
                )}
              </Fragment>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}
