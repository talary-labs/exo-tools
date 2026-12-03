/** Replaces the page's path, query and hash with `next`, keeping the history entry and its state. */
export function replaceUrl(next: string): void {
  if (next !== `${window.location.pathname}${window.location.search}${window.location.hash}`) {
    window.history.replaceState(window.history.state, "", next);
  }
}
