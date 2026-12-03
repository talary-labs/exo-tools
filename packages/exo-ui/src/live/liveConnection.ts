export const firstRetryMs = 1000;
export const maxRetryMs = 30_000;

/** The wait before reconnect attempt `attempt` (0-based): doubling from one second, capped at 30 seconds. */
export const retryDelay = (attempt: number) => Math.min(firstRetryMs * 2 ** attempt, maxRetryMs);

export interface LiveConnectionOptions {
  url: string;
  /** Server-Sent Event listeners by event name. */
  listeners: Record<string, (event: MessageEvent<string>) => void>;
  /** Asked once per lost connection; false when the server is gone. */
  serverAnswers: () => Promise<boolean>;
  /** The connection was lost and the server does not answer. */
  onDown: () => void;
  /** The connection is back after being lost. */
  onBack: () => void;
}

/**
 * Keeps one event stream open to the server, reopening it with backoff while the server is away.
 * Returns a function that closes it for good.
 */
export function connectLive({ url, listeners, serverAnswers, onDown, onBack }: LiveConnectionOptions): () => void {
  let source: EventSource | null = null;
  let timer: ReturnType<typeof setTimeout> | undefined;
  let attempt = 0;
  let lost = false;
  let losses = 0;
  let stopped = false;

  const scheduleRetry = () => {
    if (stopped || timer !== undefined) return;
    timer = setTimeout(open, retryDelay(attempt++));
  };

  function open() {
    timer = undefined;
    const current = new EventSource(url);
    source = current;
    for (const [type, listener] of Object.entries(listeners)) {
      current.addEventListener(type, listener as EventListener);
    }
    current.addEventListener("open", () => {
      if (source !== current) return;
      attempt = 0;
      if (!lost) return;
      lost = false;
      onBack();
    });
    current.addEventListener("error", () => {
      if (source !== current) return;
      // Closed here so the browser's own retry does not run beside this one.
      current.close();
      source = null;
      if (!lost) {
        lost = true;
        const loss = ++losses;
        void serverAnswers().then((answers) => {
          if (!answers && lost && loss === losses && !stopped) onDown();
        });
      }
      scheduleRetry();
    });
  }

  open();
  return () => {
    stopped = true;
    clearTimeout(timer);
    source?.close();
    source = null;
  };
}
