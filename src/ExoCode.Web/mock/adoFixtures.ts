import type { AdoStatus, CommentAuthor, PullRequestLink, Side, Thread, ThreadAnchor, ThreadComment } from "../src/api/types";

export const mockPullRequest = (head: string): PullRequestLink => ({
  id: 4521,
  title: "Make order creation idempotent and pass cancellation tokens through the handlers",
  url: "https://dev.azure.com/contoso/Orders/_git/orders-service/pullrequest/4521",
  isDraft: false,
  iteration: 3,
  sourceCommit: head,
  matchesHead: true,
  description: [
    "## Summary",
    "Order creation could run twice when a client retried a timed-out request.",
    "",
    "- Adds an idempotency key to `CreateOrder`",
    "- Passes the cancellation token through every handler",
  ].join("\n"),
  createdBy: "Priya Natarajan",
});

const person = (name: string): CommentAuthor => ({ kind: "azure-devops", name, isBot: false });
const bot = (name: string): CommentAuthor => ({ kind: "azure-devops", name, isBot: true });

const at = (minutesAgo: number) => new Date(Date.now() - minutesAgo * 60_000).toISOString();

interface AdoThreadInput {
  id: number;
  status: AdoStatus;
  file: string | null;
  side?: Side;
  lines?: [number, number];
  anchor?: Partial<ThreadAnchor>;
  outdated?: boolean;
  comments: [CommentAuthor, string, number][];
}

/** Builds a thread in the shape the server gives Azure DevOps threads. */
export function adoThread(prUrl: string, commit: string, input: AdoThreadInput): Thread {
  const placed = input.file !== null && input.lines !== undefined && !input.outdated;
  const anchor: ThreadAnchor | null =
    input.file !== null && input.lines !== undefined
      ? { commit, file: input.file, startLine: input.lines[0], endLine: input.lines[1], code: null, ...input.anchor }
      : null;
  const comments: ThreadComment[] = input.comments.map(([author, body, minutesAgo], i) => ({
    id: `ado_${input.id}_${i + 1}`,
    author,
    body,
    state: "published",
    commit: null,
    createdAt: at(minutesAgo),
    updatedAt: at(minutesAgo),
  }));
  return {
    id: `ado_${input.id}`,
    source: "azure-devops",
    adoThreadId: input.id,
    adoStatus: input.status,
    url: `${prUrl}?discussionId=${input.id}`,
    file: input.file,
    side: input.file === null || input.lines === undefined ? null : (input.side ?? "head"),
    startLine: placed ? input.lines![0] : null,
    endLine: placed ? input.lines![1] : null,
    anchor,
    outdated: input.outdated ?? false,
    overview: input.file === null || input.lines === undefined || (input.outdated ?? false),
    resolved: false,
    notice: null,
    comments,
  };
}

/** The pull request threads the mock starts with: every status, a bot, a pull request-level, a file-level and an outdated thread. */
export function seedAdoThreads(head: string, mergeBase: string): Thread[] {
  const url = mockPullRequest(head).url;
  const older = "5e6f7a8b9c0d1e2f3a4b5c6d7e8f9a0b1c2d3e4f";
  const priya = person("Priya Natarajan");
  const tom = person("Tom Becker");
  const buildService = bot("Project Collection Build Service (contoso)");
  return [
    adoThread(url, head, {
      id: 9001,
      status: "active",
      file: "src/Orders/Handlers/CreateOrderHandler.cs",
      lines: [10, 10],
      comments: [
        [priya, "Name this after what it checks, for example `OrderAlreadyExists`.", 240],
        [tom, "Agreed. A named method also makes the log line easier to find.", 200],
      ],
    }),
    adoThread(url, head, {
      id: 9002,
      status: "fixed",
      file: "src/Orders/Handlers/CreateOrderHandler.cs",
      lines: [17, 17],
      comments: [[buildService, "**Code analysis**: CA2007 Consider calling `ConfigureAwait` on the awaited task.", 300]],
    }),
    adoThread(url, head, {
      id: 9003,
      status: "active",
      file: null,
      comments: [
        [priya, "Could you add a line to the README about the idempotency key? Callers need to know it is the order id.", 180],
      ],
    }),
    adoThread(url, older, {
      id: 9004,
      status: "pending",
      file: "src/Orders/Handlers/CancelOrderHandler.cs",
      lines: [7, 8],
      outdated: true,
      anchor: {
        code: "        var order = await repository.Load(command.OrderId);\n        order.Cancel();",
      },
      comments: [[tom, "What happens when the order does not exist? `Load` throws today.", 260]],
    }),
    adoThread(url, head, {
      id: 9005,
      status: "wontFix",
      file: "web/src/greet.ts",
      comments: [
        [tom, "Should this live in the shared UI package?", 400],
        [priya, "Not for now; nothing else uses it.", 390],
      ],
    }),
    adoThread(url, mergeBase, {
      id: 9006,
      status: "active",
      file: "web/src/greet.ts",
      side: "base",
      lines: [2, 2],
      anchor: { code: '  return "Hello " + name;' },
      comments: [[person("Jane Doe"), "Prefer a template literal here.", 220]],
    }),
    adoThread(url, head, {
      id: 9007,
      status: "closed",
      file: "web/src/greet.ts",
      lines: [3, 3],
      comments: [[bot("SonarCloud [bot]"), "Ternary operators should not be nested. (Not applicable: resolved automatically.)", 230]],
    }),
    adoThread(url, head, {
      id: 9008,
      status: "byDesign",
      file: "src/Orders/Handlers/CreateOrderHandler.cs",
      lines: [12, 12],
      comments: [
        [tom, "Should this be a warning?", 210],
        [priya, "Information is right; a duplicate create is expected with retries.", 205],
      ],
    }),
  ];
}

/** A thread Azure DevOps no longer returns, kept for the developer's local reply. */
export function goneAdoThread(head: string): Thread {
  const thread = adoThread(mockPullRequest(head).url, head, {
    id: 8999,
    status: "active",
    file: "src/Orders/OrderService.cs",
    lines: [5, 5],
    outdated: true,
    comments: [],
  });
  const at = new Date(Date.now() - 100 * 60_000).toISOString();
  return {
    ...thread,
    notice: "No longer in the pull request",
    comments: [
      {
        id: "c_8999aa0001",
        author: { kind: "developer", name: "You" },
        body: "Agent, check whether `Get` still needs the token overload.",
        state: "sent",
        commit: head,
        createdAt: at,
        updatedAt: at,
      },
    ],
  };
}

let extraId = 9100;

/** A new colleague comment, as if written in Azure DevOps after the review opened. */
export function newAdoThread(head: string): Thread {
  const id = extraId++;
  return adoThread(mockPullRequest(head).url, head, {
    id,
    status: "active",
    file: "src/Orders/Handlers/CreateOrderHandler.cs",
    lines: [16, 16],
    comments: [[person("Priya Natarajan"), `Nit: \`order\` could be \`newOrder\` here (comment ${id}).`, 0]],
  });
}
