import type { ReactNode } from "react";
import { contextLevelLabel, contextLevels, type ContextLevel, type ExoContext } from "../conversation/types";
import { plural } from "../lib/format";

/** The most urgent level among the contexts, or done when there are none. */
export function worstLevel(contexts: readonly Pick<ExoContext, "level">[]): ContextLevel {
  return contextLevels.find((level) => contexts.some((context) => context.level === level)) ?? "done";
}

/** Needs you first, then waiting, in progress and done; the tool's order is kept within a level. */
export function orderContexts<TContext extends Pick<ExoContext, "level">>(contexts: readonly TContext[]): TContext[] {
  return [...contexts].sort((a, b) => contextLevels.indexOf(a.level) - contextLevels.indexOf(b.level));
}

/** "1 needs you, 2 done": a count for each level that has contexts, most urgent first. */
export function levelSummary(contexts: readonly Pick<ExoContext, "level">[]): string {
  return contextLevels
    .map((level) => ({ level, count: contexts.filter((context) => context.level === level).length }))
    .filter(({ count }) => count > 0)
    .map(({ level, count }) => (level === "needs-you" ? `${count} needs you` : `${count} ${contextLevelLabel[level].toLowerCase()}`))
    .join(", ");
}

interface SessionTabProps<TContext extends ExoContext> {
  contexts: readonly TContext[];
  /** The plural of the tool's word for a context, such as "repos". */
  kindPlural: string;
  /** The tool's own summary of a context, such as environment chips. */
  renderBody?: (context: TContext) => ReactNode;
  /** The controls a card offers, such as Open watch view; a tool puts its thread button here. */
  renderActions?: (context: TContext) => ReactNode;
  emptyText?: string;
}

/** The first tab of every tool: one card per context, the ones that need the engineer first, under one banner. */
export function SessionTab<TContext extends ExoContext>({ contexts, kindPlural, renderBody, renderActions, emptyText }: SessionTabProps<TContext>) {
  if (contexts.length === 0) {
    return <div className="pane-message">{emptyText ?? `No ${kindPlural} in this session yet.`}</div>;
  }
  const level = worstLevel(contexts);
  return (
    <div className="session">
      <div className={`session-banner level-${level}`} role="status">
        <strong>{contexts.length === 1 ? contexts[0]!.statusLine : `${plural(contexts.length, kindPlural.replace(/s$/, ""), kindPlural)} in this session`}</strong>
        <span>{levelSummary(contexts)}</span>
      </div>
      <ul className="session-cards" aria-label={`The ${kindPlural} of this session`}>
        {orderContexts(contexts).map((context) => (
          <li key={context.id} className={`session-card level-${context.level}`}>
            <div className="session-card-head">
              <span className={`level-dot level-${context.level}`} aria-hidden />
              <h3>{context.label}</h3>
              <code className="session-card-location" title={context.location}>
                {context.location}
              </code>
              <span className="spacer" />
              <span className={`level-chip level-${context.level}`}>{contextLevelLabel[context.level]}</span>
            </div>
            <p className="session-card-status">{context.statusLine}</p>
            {renderBody?.(context)}
            {renderActions && <div className="session-card-actions">{renderActions(context)}</div>}
          </li>
        ))}
      </ul>
    </div>
  );
}
