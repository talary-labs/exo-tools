import { Children, createContext, isValidElement, useContext, useMemo, type ComponentType, type ReactNode } from "react";
import type { Components } from "react-markdown";
import type { Thread } from "../api/types";
import { useComments, type LineData } from "../comments/CommentsContext";
import { LineExtras, ListedThreads } from "../comments/ThreadView";
import { describeLines } from "../comments/threads";
import { useStepsOf } from "../explanations/explanations";
import { RichText } from "../lib/RichText";

/** The lines of the file one piece of the preview stands for. */
interface BlockLines {
  /** The lines a new comment on the piece names. */
  startLine: number;
  endLine: number;
  /** The piece shows what sits on these lines: its own and the lines after it that no other piece shows. */
  ownFrom: number;
  ownTo: number;
}

interface HastNode {
  type: string;
  tagName?: string;
  position?: { start: { line: number }; end: { line: number } };
  properties?: Record<string, unknown>;
  data?: { blockLines?: BlockLines };
  children?: HastNode[];
}

const blockTags = ["h1", "h2", "h3", "h4", "h5", "h6", "p", "li", "pre", "tr"] as const;
const isBlockTag = (tag: string | undefined) => (blockTags as readonly string[]).includes(tag ?? "");

/**
 * Gives every piece a developer can comment on its lines. A piece that starts on the line of the piece around it,
 * such as the paragraph of a list item, is left to the outer one.
 */
function markBlocks() {
  return (tree: HastNode) => {
    const blocks: (HastNode & { position: NonNullable<HastNode["position"]> })[] = [];
    const visit = (node: HastNode) => {
      const last = blocks.at(-1);
      if (node.type === "element" && isBlockTag(node.tagName) && node.position && node.position.start.line !== last?.position.start.line) {
        blocks.push(node as (typeof blocks)[number]);
      }
      node.children?.forEach(visit);
    };
    visit(tree);
    // Footnotes are drawn at the end but keep the lines they were written on.
    blocks.sort((a, b) => a.position.start.line - b.position.start.line);
    if (blocks.length === 0) {
      // A file with nothing to draw, such as one of HTML only, still shows what sits on its lines.
      const lines: BlockLines = { startLine: 1, endLine: 1, ownFrom: 1, ownTo: Number.MAX_SAFE_INTEGER };
      (tree.children ??= []).push({ type: "element", tagName: "p", properties: {}, children: [], data: { blockLines: lines } });
    }
    blocks.forEach((block, index) => {
      const next = blocks[index + 1];
      const ownTo = next ? next.position.start.line - 1 : Number.MAX_SAFE_INTEGER;
      const lines: BlockLines = {
        startLine: block.position.start.line,
        endLine: Math.min(block.position.end.line, ownTo),
        ownFrom: index === 0 ? 1 : block.position.start.line,
        ownTo,
      };
      block.data = { ...block.data, blockLines: lines };
    });
  };
}

const rehypePlugins = [markBlocks];

const linesOf = (node: unknown): BlockLines | null => (node as HastNode | undefined)?.data?.blockLines ?? null;

interface PreviewFile {
  path: string;
  /** What sits on the lines `ownFrom` to `ownTo` of the branch side. */
  extrasOf: (lines: BlockLines) => LineData | null;
  /** Null when the review is read only. */
  startComment: ((lines: BlockLines) => void) | null;
}

const PreviewContext = createContext<PreviewFile | null>(null);

function CommentButton({ lines }: { lines: BlockLines }) {
  const file = useContext(PreviewContext);
  if (!file?.startComment) return null;
  const label = `Comment on ${describeLines(lines.startLine, lines.endLine)}`;
  return (
    <button type="button" className="preview-comment" title={label} aria-label={label} onClick={() => file.startComment?.(lines)}>
      +
    </button>
  );
}

function Extras({ lines }: { lines: BlockLines }) {
  const data = useContext(PreviewContext)?.extrasOf(lines) ?? null;
  return data === null ? null : <LineExtras data={data} />;
}

const isList = (child: ReactNode) => isValidElement(child) && (child.type === "ul" || child.type === "ol");

type BlockProps = { node?: unknown; children?: ReactNode; className?: string };

/** A heading, paragraph or code block of the preview, with its comment button and what sits on its lines. */
function block(Tag: string): ComponentType<BlockProps> {
  const Element = Tag as "p";
  return function Block({ node, children, ...rest }) {
    const lines = linesOf(node);
    if (lines === null) return <Element {...rest}>{children}</Element>;
    return (
      <div className="preview-block">
        <CommentButton lines={lines} />
        <Element {...rest}>{children}</Element>
        <Extras lines={lines} />
      </div>
    );
  };
}

/** A list item; what sits on its lines shows before the lists inside it, whose items have their own. */
function ListItem({ node, children, className, ...rest }: BlockProps) {
  const lines = linesOf(node);
  if (lines === null) {
    return (
      <li className={className} {...rest}>
        {children}
      </li>
    );
  }
  const parts = Children.toArray(children);
  const nested = parts.findIndex(isList);
  const own = nested === -1 ? parts : parts.slice(0, nested);
  return (
    <li className={`preview-block${className ? ` ${className}` : ""}`} {...rest}>
      <CommentButton lines={lines} />
      {own}
      <Extras lines={lines} />
      {nested === -1 ? null : parts.slice(nested)}
    </li>
  );
}

/** A table row, with its comment button in a cell of its own and what sits on its line in a row under it. */
function TableRow({ node, children, ...rest }: BlockProps) {
  const lines = linesOf(node);
  const commentable = useContext(PreviewContext)?.startComment != null;
  // A row left to the piece around it, such as the first row of a table in a list item, keeps the cell so columns line up.
  return (
    <>
      <tr {...rest}>
        {commentable && <td className="preview-row-gutter">{lines && <CommentButton lines={lines} />}</td>}
        {children}
      </tr>
      {lines && <ExtrasRow lines={lines} />}
    </>
  );
}

function ExtrasRow({ lines }: { lines: BlockLines }) {
  const data = useContext(PreviewContext)?.extrasOf(lines) ?? null;
  if (data === null) return null;
  return (
    <tr className="preview-row-extras">
      <td colSpan={1000}>
        <LineExtras data={data} />
      </td>
    </tr>
  );
}

const components = {
  ...Object.fromEntries(blockTags.filter((tag) => tag !== "li" && tag !== "tr").map((tag) => [tag, block(tag)])),
  li: ListItem,
  tr: TableRow,
} as Components;

interface MarkdownPreviewProps {
  path: string;
  /** The branch side of the file. */
  text: string;
  /** Threads by `lineKey`, as placed for this file. */
  placed: Map<string, Thread[]>;
}

/** A Markdown file as rendered text, where the developer comments on a piece as on the lines it comes from. */
export function MarkdownPreview({ path, text, placed }: MarkdownPreviewProps) {
  const comments = useComments();
  const steps = useStepsOf(path);
  const { pendings, startComment, readOnly } = comments;

  const file = useMemo<PreviewFile>(() => {
    const within = (lines: BlockLines, line: number) => line >= lines.ownFrom && line <= lines.ownTo;
    const headThreads = [...placed.values()].flat().filter((thread) => thread.side === "head");
    return {
      path,
      extrasOf: (lines) => {
        const data: LineData = {
          threads: headThreads.filter((thread) => within(lines, thread.endLine ?? 0)),
          newComments: pendings.filter((p) => p.path === path && p.side === "head" && within(lines, p.endLine)),
          steps: steps.filter((placedStep) => placedStep.step.side === "head" && within(lines, placedStep.step.endLine)),
        };
        return data.threads.length + data.newComments.length + data.steps.length === 0 ? null : data;
      },
      startComment: readOnly ? null : (lines) => startComment({ path, side: "head", startLine: lines.startLine, endLine: lines.endLine }),
    };
  }, [path, placed, pendings, steps, startComment, readOnly]);

  const baseThreads = useMemo(() => [...placed.values()].flat().filter((thread) => thread.side === "base"), [placed]);

  return (
    <PreviewContext.Provider value={file}>
      {!readOnly && <p className="hint preview-hint">Point at a piece of the text and press + to comment on its lines.</p>}
      <ListedThreads threads={baseThreads} />
      <div className={`markdown-preview comment-body${readOnly ? "" : " commentable"}`}>
        <RichText text={text} components={components} rehypePlugins={rehypePlugins} />
      </div>
    </PreviewContext.Provider>
  );
}
