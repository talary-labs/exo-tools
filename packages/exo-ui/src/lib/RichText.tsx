import { createContext, useContext, type ReactNode } from "react";
import Markdown, { type Components, type Options } from "react-markdown";
import remarkGfm from "remark-gfm";

const plugins = [remarkGfm];

/** Where a piece of inline code leads, such as a commit id to that commit on the page. */
export interface CodeLink {
  href: string;
  title: string;
  /** Opens the target in the page; the link's `href` is used when it is left out or the click opens a new tab. */
  open?: () => void;
}

/** Turns inline code into a link when the tool knows what it names; null leaves it as code. */
export type CodeLinker = (code: string) => CodeLink | null;

const CodeLinks = createContext<CodeLinker | null>(null);

export function CodeLinksProvider({ value, children }: { value: CodeLinker; children: ReactNode }) {
  return <CodeLinks.Provider value={value}>{children}</CodeLinks.Provider>;
}

interface RichTextProps {
  text: string;
  /** How a tool draws some elements itself, such as blocks it adds controls to. */
  components?: Components;
  rehypePlugins?: Options["rehypePlugins"];
}

/** Markdown as Azure DevOps renders it in pull requests: GitHub's rules (tables, task lists, strikethrough, bare links), no raw HTML. */
export function RichText({ text, components: own, rehypePlugins }: RichTextProps) {
  const linker = useContext(CodeLinks);
  const links: Components | undefined = linker
    ? {
        code: ({ className, children }) => {
          const code = typeof children === "string" ? children : null;
          const link = className === undefined && code !== null ? linker(code) : null;
          if (link === null) return <code className={className}>{children}</code>;
          return (
            <a
              className="code-link"
              href={link.href}
              title={link.title}
              onClick={(event) => {
                if (link.open === undefined || event.ctrlKey || event.metaKey || event.shiftKey || event.button !== 0) return;
                event.preventDefault();
                link.open();
              }}
            >
              <code>{children}</code>
            </a>
          );
        },
      }
    : undefined;
  return (
    <Markdown remarkPlugins={plugins} rehypePlugins={rehypePlugins} skipHtml components={own ? { ...links, ...own } : links}>
      {text}
    </Markdown>
  );
}
