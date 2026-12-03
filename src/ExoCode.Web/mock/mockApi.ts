import { createHash } from "node:crypto";
import type { IncomingMessage, ServerResponse } from "node:http";
import type { Plugin } from "vite";
import type { Explanation, AzureDevOpsState, AzureDevOpsStatus, FileContent, Review, ReviewFile, ReviewMode, Side, Thread } from "../src/api/types";
import { adoThread, goneAdoThread, mockPullRequest, newAdoThread, seedAdoThreads } from "./adoFixtures";
import { changedFiles, seedThreads, unchangedFiles, type FixtureFile } from "./fixtures";
import { MockError, MockThreads } from "./mockThreads";

export const mockReviewId = "a1b2c3d4e5f6";

const largeLineLimit = 5000;
const largeByteLimit = 1024 * 1024;
const mergeBase = "9f3c2a1b7d4e5f60718293a4b5c6d7e8f9012345";

const blob = (content: string | undefined, path: string) =>
  content === undefined ? null : createHash("sha1").update(`${path}\0${content}`).digest("hex");

const isLarge = (content: string | undefined) =>
  content !== undefined && (content.length > largeByteLimit || content.split("\n").length > largeLineLimit);

/**
 * Serves the HTTP contract from fixtures so `npm run dev` works without the .NET server. Routes under
 * `/api/__mock/` (GET or POST) stand in for the agent, for new commits and for saves in the working tree.
 */
export function mockApi(): Plugin {
  /** `workingOnly` marks a file that is changed only by uncommitted edits. */
  const allFiles: (FixtureFile & { workingOnly?: boolean })[] = changedFiles.map((f) => ({ ...f }));
  const viewed = new Map<string, string>();
  const listeners = new Set<ServerResponse>();
  let head = "47be001c0ffee0000000000000000000000000ab";

  let mode: ReviewMode = "workingTree";
  let checkedOut = true;
  /** Working tree text of the files whose saved content differs from the branch tip. */
  const working = new Map<string, string>([
    ["src/Orders/Handlers/CreateOrderHandler.cs", `${allFiles[0]!.head}// TODO: retry when the repository is busy\n`],
    ["web/src/greet.ts", `${allFiles.find((f) => f.path === "web/src/greet.ts")!.head}\nexport const farewell = (name: string) => "Bye " + name;\n`],
  ]);

  const files = () => (mode === "workingTree" ? allFiles : allFiles.filter((f) => !f.workingOnly));
  const headText = (f: FixtureFile) => (mode === "workingTree" ? (working.get(f.path) ?? f.head) : f.head);

  const text = (path: string, side: Side): string | undefined => {
    const changed = files().find((f) => f.path === path);
    if (changed) return changed.binary ? undefined : side === "base" ? changed.base : headText(changed);
    return side === "head" ? unchangedFiles[path] : undefined;
  };
  const store = new MockThreads({ head: () => head, mergeBase, text });
  store.threads = [...seedThreads(head), ...seedAdoThreads(head, mergeBase), goneAdoThread(head)];

  /** False after `/api/__mock/auth?off=true`, so every API route answers 401 as for a browser without the token. */
  let authorized = true;
  /** Agent explanations, oldest first; each step's `changed` is worked out on read. */
  const explanations: Explanation[] = [];

  const linesOf = (value: string) => (value.endsWith("\n") ? value.slice(0, -1) : value).split("\n");
  const currentExplanation = (explanation: Explanation): Explanation => ({
    ...explanation,
    steps: explanation.steps.map((step) => {
      const value = text(step.file, step.side);
      const now = value === undefined ? null : linesOf(value).slice(step.startLine - 1, step.endLine).join("\n");
      return { ...step, changed: now !== step.code };
    }),
  });

  let ado: AzureDevOpsStatus = { state: "ok", message: null, fetchedAt: new Date().toISOString(), loading: false };
  /** Azure DevOps threads put aside while the mock state has no pull request, and comments that appear on the next refresh. */
  let hiddenAdoThreads: Thread[] = [];
  const queuedAdoThreads: Thread[] = [];
  const hasPullRequest = (state: AzureDevOpsState) => state === "ok" || state === "error";

  const toReviewFile = (f: FixtureFile): ReviewFile => {
    const headBlob = f.binary ? blob("binary", f.path) : blob(headText(f), f.path);
    const baseBlob = f.binary ? null : blob(f.base, f.oldPath ?? f.path);
    const key = f.status === "deleted" ? `deleted:${baseBlob}` : headBlob;
    const threads = store.threads.filter((t) => t.file === f.path);
    return {
      path: f.path,
      oldPath: f.oldPath ?? null,
      status: f.status,
      binary: f.binary ?? false,
      large: isLarge(f.base) || isLarge(f.head),
      baseBlob,
      headBlob,
      viewed: viewed.get(f.path) === key,
      openThreads: threads.filter((t) => !t.resolved).length,
      hasDrafts: threads.some((t) => t.comments.some((c) => c.state === "draft")),
      uncommitted: mode === "workingTree" && working.has(f.path) && working.get(f.path) !== f.head,
    };
  };

  const reviewFiles = () =>
    files()
      .map(toReviewFile)
      .sort((a, b) => {
        const la = a.path.toLowerCase();
        const lb = b.path.toLowerCase();
        return la < lb ? -1 : la > lb ? 1 : 0;
      });

  const workingTreeVersion = (list: ReviewFile[]) =>
    mode === "workingTree"
      ? createHash("sha1").update(list.map((f) => `${f.path}:${f.headBlob ?? ""}`).sort().join("\n")).digest("hex")
      : null;

  const review = (): Review => {
    const list = reviewFiles();
    return {
      id: mockReviewId,
      repoName: "orders-service",
      repoRoot: "C:/dev/orders-service",
      repoUrl: "https://dev.azure.com/contoso/Orders/_git/orders-service",
      branch: "feature/order-idempotency",
      base: "main",
      baseRef: "origin/main",
      mergeBase,
      head,
      baseStale: true,
      uncommittedCount: mode === "workingTree" ? 0 : working.size,
      draftCount: store.draftCount,
      finished: store.finished,
      closed: store.closed,
      agentWaiting: store.agentWaiting,
      pullRequest: hasPullRequest(ado.state) ? mockPullRequest(head) : null,
      azureDevOps: ado,
      mode,
      modeReason: checkedOut ? null : "branch-not-checked-out",
      workingTreeVersion: workingTreeVersion(list),
      files: list,
    };
  };

  const content = (path: string, side: Side, force: boolean): FileContent | null => {
    const changed = files().find((f) => f.path === path);
    if (changed) {
      if (changed.binary) return { path, side, binary: true, large: false, size: 4096, content: null };
      const value = side === "base" ? changed.base : headText(changed);
      return textContent(path, side, value, force);
    }
    if (side === "head" && path in unchangedFiles) return textContent(path, side, unchangedFiles[path], force);
    return null;
  };

  const textContent = (path: string, side: Side, value: string | undefined, force: boolean): FileContent => {
    const large = isLarge(value);
    return {
      path,
      side,
      binary: false,
      large,
      size: value === undefined ? 0 : Buffer.byteLength(value),
      content: value === undefined || (large && !force) ? null : value,
    };
  };

  const emit = (event: string, data: object) => {
    const payload = JSON.stringify({ reviewId: mockReviewId, ...data });
    for (const res of listeners) res.write(`event: ${event}\ndata: ${payload}\n\n`);
  };
  const threadsUpdated = (reason: string) => emit("threads-updated", { reason });
  const adoUpdated = () => emit("azure-devops-updated", { state: ado.state, loading: ado.loading });
  const agentStatus = () => emit("agent-status", { waiting: store.agentWaiting, lastDeliveredBatchId: store.lastDelivered });

  /** A waiting mock agent takes a batch as soon as one is there. */
  const deliverIfWaiting = () => {
    if (store.agentWaiting && store.deliver()) agentStatus();
  };

  const json = (res: ServerResponse, status: number, body?: unknown) => {
    res.statusCode = status;
    if (body === undefined) return res.end();
    res.setHeader("Content-Type", "application/json");
    res.end(JSON.stringify(body));
  };

  const readJson = (req: IncomingMessage) =>
    new Promise<Record<string, unknown>>((resolve) => {
      let body = "";
      req.on("data", (chunk) => (body += chunk));
      req.on("end", () => {
        try {
          resolve(body === "" ? {} : (JSON.parse(body) as Record<string, unknown>));
        } catch {
          resolve({});
        }
      });
    });

  const setAdoState = (state: AzureDevOpsState, message: string | null) => {
    const isAdo = (t: Thread) => t.source === "azure-devops";
    if (hasPullRequest(state)) {
      store.threads.push(...hiddenAdoThreads);
      hiddenAdoThreads = [];
    } else {
      hiddenAdoThreads.push(...store.threads.filter(isAdo));
      store.threads = store.threads.filter((t) => !isAdo(t));
    }
    ado = { state, message: state === "error" ? (message ?? "Azure DevOps did not answer within 30 seconds.") : null, fetchedAt: new Date().toISOString(), loading: false };
    adoUpdated();
    threadsUpdated("azure-devops");
  };

  /** Mimics a fetch: `loading` at once, the result after a short delay. */
  const refreshAdo = () => {
    if (ado.loading) return;
    ado = { ...ado, loading: true };
    adoUpdated();
    setTimeout(() => {
      if (hasPullRequest(ado.state)) store.threads.push(...queuedAdoThreads.splice(0));
      ado = { ...ado, loading: false, fetchedAt: new Date().toISOString() };
      adoUpdated();
      threadsUpdated("azure-devops");
    }, 1500);
  };

  const mockRoute = (name: string, params: URLSearchParams) => {
    switch (name) {
      // ?state=not-logged-in (or ok, not-azure-devops, az-missing, extension-missing, no-pull-request, error) &message=
      case "ado-state": {
        setAdoState((params.get("state") ?? "ok") as AzureDevOpsState, params.get("message"));
        return ado;
      }
      // Queues a new colleague comment that shows on the next refresh.
      case "ado-comment": {
        queuedAdoThreads.push(newAdoThread(head));
        return { queued: queuedAdoThreads.length };
      }
      // ?threads=200: adds that many threads, half from Azure DevOps, to the long BigMapper.cs file.
      case "stress": {
        const count = Number(params.get("threads") ?? "200");
        const path = "src/Orders/Mapping/BigMapper.cs";
        const lineCount = text(path, "head")!.split("\n").length - 1;
        const pr = mockPullRequest(head).url;
        for (let i = 0; i < count; i++) {
          const line = 5 + Math.floor((i * (lineCount - 10)) / count);
          if (i % 2 === 0) {
            store.agentReply(store.create({ file: path, side: "head", startLine: line, endLine: line, body: `Stress comment ${i}: is this mapping still needed after the refactor?` }).id, "Yes, the importer still calls it.", false);
          } else {
            store.threads.push(
              adoThread(pr, head, {
                id: 20000 + i,
                status: i % 3 === 0 ? "fixed" : "active",
                file: path,
                lines: [line, line],
                comments: [[{ kind: "azure-devops", name: "Priya Natarajan", isBot: false }, `Stress review comment ${i} with a longer body so it wraps across more than one line when the diff pane is narrow. `.repeat(2), 30]],
              }),
            );
          }
        }
        threadsUpdated("drafts");
        return { threads: store.threads.length };
      }
      // ?count=2000: adds that many small changed files in 40 folders, for the large branch case.
      case "many-files": {
        const count = Number(params.get("count") ?? "2000");
        const start = allFiles.filter((f) => f.path.startsWith("gen/")).length;
        for (let i = start; i < start + count; i++) {
          const body = (version: string) => `namespace Gen.Module${i % 40};\n\npublic static class File${i}\n{\n    public const string Version = "${version}";\n}\n`;
          allFiles.push({ path: `gen/Module${String(i % 40).padStart(2, "0")}/File${String(i).padStart(4, "0")}.cs`, status: "modified", base: body("1"), head: body("2") });
        }
        emit("review-updated", { head });
        return { files: allFiles.length };
      }
      // ?lines=4000: adds a file whose diff is that many changed lines, for the long diff case.
      case "long-diff": {
        const lines = Number(params.get("lines") ?? "4000");
        const path = `src/Orders/Generated/Long${lines}.cs`;
        if (!allFiles.some((f) => f.path === path)) {
          const code = (version: number) =>
            Array.from({ length: lines / 2 }, (_, i) => `    public static int Value${i}() => ${i * version}; // generated`).join("\n") + "\n";
          allFiles.push({ path, status: "modified", base: code(1), head: code(2) });
        }
        emit("review-updated", { head });
        return { path };
      }
      // Simulates a new commit: edits the create handler and removes the renamed file.
      case "commit": {
        const target = allFiles.find((f) => f.path === "src/Orders/Handlers/CreateOrderHandler.cs");
        if (target) target.head = `${target.head}// touched ${new Date().toISOString()}\n`;
        const renamed = allFiles.findIndex((f) => f.status === "renamed");
        if (renamed >= 0) allFiles.splice(renamed, 1);
        head = createHash("sha1").update(head).digest("hex");
        emit("review-updated", { head });
        threadsUpdated("reanchored");
        return { head };
      }
      // ?path=src/a.cs: saves an edit to that file in the working tree, as the agent would.
      case "save": {
        const path = params.get("path") ?? "";
        let target = allFiles.find((f) => f.path === path);
        if (target === undefined && path in unchangedFiles) {
          target = { path, status: "modified", base: unchangedFiles[path], head: unchangedFiles[path], workingOnly: true };
          allFiles.push(target);
        }
        if (target === undefined || target.binary || target.status === "deleted") return null;
        working.set(path, `${working.get(path) ?? target.head ?? ""}// saved ${new Date().toISOString()}\n`);
        const list = reviewFiles();
        if (mode === "workingTree") emit("review-updated", { head });
        return { path, blob: blob(working.get(path), path), workingTreeVersion: workingTreeVersion(list) };
      }
      // ?out=true: the branch is no longer checked out, so the review falls back to committed code.
      case "checkout": {
        checkedOut = params.get("out") !== "true";
        if (!checkedOut) mode = "committed";
        emit("review-updated", { head });
        return { checkedOut, mode };
      }
      case "agent-wait": {
        store.agentWaiting = true;
        agentStatus();
        deliverIfWaiting();
        return { waiting: store.agentWaiting, lastDeliveredBatchId: store.lastDelivered };
      }
      case "agent-stop": {
        store.agentWaiting = false;
        agentStatus();
        return { waiting: false };
      }
      case "agent-reply": {
        const thread = store.agentReply(
          params.get("thread"),
          params.get("body") ?? "Done: added a guard clause in the latest commit.",
          params.get("resolve") === "true",
        );
        if (thread) threadsUpdated("agent-reply");
        return { threadId: thread?.id ?? null };
      }
      // ?file=src/a.cs&lines=40-52&side=head: offers the lines to the page, as `point_at` does.
      case "point": {
        const lines = /^(\d+)(?:-(\d+))?$/.exec(params.get("lines") ?? "");
        if (!lines) return null;
        const pointed = {
          kind: "lines",
          file: params.get("file") ?? "",
          side: params.get("side") === "base" ? "base" : "head",
          startLine: Number(lines[1]),
          endLine: Number(lines[2] ?? lines[1]),
        };
        emit("agent-pointed", pointed);
        return pointed;
      }
      // ?title=...&summary=...&file=src/a.cs&lines=40-52&note=...: one step per file, lines and note, as `explain` does.
      case "explain": {
        const files = params.getAll("file");
        const allLines = params.getAll("lines");
        const notesGiven = params.getAll("note");
        const steps = [];
        for (const [index, file] of files.entries()) {
          const side: Side = params.getAll("side")[index] === "base" ? "base" : "head";
          const value = text(file, side);
          const match = /^(\d+)(?:-(\d+))?$/.exec(allLines[index] ?? "");
          if (value === undefined || !match) return null;
          const startLine = Number(match[1]);
          const endLine = Number(match[2] ?? match[1]);
          if (startLine < 1 || endLine < startLine || endLine > linesOf(value).length) return null;
          steps.push({
            index,
            file,
            side,
            startLine,
            endLine,
            note: notesGiven[index] ?? "The agent explains these lines here.",
            code: linesOf(value).slice(startLine - 1, endLine).join("\n"),
            changed: false,
            threadId: null,
          });
        }
        if (steps.length === 0) return null;
        const explanation: Explanation = {
          id: `x_${String(explanations.length + 1).padStart(10, "0")}`,
          title: params.get("title") ?? "How this works",
          summary: params.get("summary") ?? "The agent walks through the code.",
          createdAt: new Date().toISOString(),
          steps,
        };
        explanations.push(explanation);
        emit("explanations-updated", { count: explanations.length });
        emit("agent-pointed", { kind: "explanation", explanationId: explanation.id, title: explanation.title });
        return { explanationId: explanation.id };
      }
      // ?off=true: answers 401 to every API route, as for a browser that never opened the review link.
      case "auth": {
        authorized = params.get("off") !== "true";
        return { authorized };
      }
      case "close": {
        store.closed = true;
        store.agentWaiting = false;
        emit("review-closed", {});
        return { closed: true };
      }
      case "reopen": {
        store.closed = false;
        emit("review-updated", { head });
        return { closed: false };
      }
    }
    return null;
  };

  const handle = async (req: IncomingMessage, res: ServerResponse, next: () => void) => {
    const url = new URL(req.url ?? "/", "http://localhost");
    if (!url.pathname.startsWith("/api/")) return next();
    if (!authorized && !url.pathname.startsWith("/api/__mock/")) return json(res, 401, { error: "unauthorized" });

    if (url.pathname === "/api/events") {
      if (url.searchParams.get("review") !== mockReviewId) return json(res, 404);
      res.writeHead(200, { "Content-Type": "text/event-stream", "Cache-Control": "no-cache", Connection: "keep-alive" });
      res.write(": connected\n\n");
      listeners.add(res);
      const keepAlive = setInterval(() => res.write(": keep-alive\n\n"), 15000);
      req.on("close", () => {
        clearInterval(keepAlive);
        listeners.delete(res);
      });
      return;
    }

    const mock = /^\/api\/__mock\/([a-z-]+)$/.exec(url.pathname);
    if (mock) {
      const result = mockRoute(mock[1]!, url.searchParams);
      return result === null ? json(res, 404) : json(res, 200, result);
    }

    const match = /^\/api\/reviews\/([^/]+)(\/.*)?$/.exec(url.pathname);
    if (!match || decodeURIComponent(match[1]!) !== mockReviewId) return json(res, 404);
    const route = match[2] ?? "";
    const method = req.method ?? "GET";

    try {
      if (route === "" && method === "GET") return json(res, 200, review());
      if (route === "/tree") {
        return json(res, 200, {
          paths: [...new Set([...files().filter((f) => f.status !== "deleted").map((f) => f.path), ...Object.keys(unchangedFiles)])].sort(),
        });
      }
      if (route === "/content") {
        const side = url.searchParams.get("side") === "base" ? "base" : "head";
        const found = content(url.searchParams.get("path") ?? "", side, url.searchParams.get("force") === "true");
        return found ? json(res, 200, found) : json(res, 404);
      }
      if (route === "/viewed" && method === "PUT") {
        if (store.closed) throw new MockError(409, "review-closed");
        const body = await readJson(req);
        const file = files().find((f) => f.path === body.path);
        if (!file) return json(res, 404);
        const current = toReviewFile(file);
        if (body.viewed === true) viewed.set(file.path, file.status === "deleted" ? `deleted:${current.baseBlob}` : current.headBlob!);
        else viewed.delete(file.path);
        return json(res, 204);
      }
      if (route === "/mode" && method === "PUT") {
        if (store.closed) throw new MockError(409, "review-closed");
        const body = await readJson(req);
        if (body.mode !== "workingTree" && body.mode !== "committed") throw new MockError(400, "invalid-mode", "The mode must be workingTree or committed.");
        if (body.mode === "workingTree" && !checkedOut) throw new MockError(409, "branch-not-checked-out", "The branch is not checked out.");
        if (body.mode !== mode) {
          mode = body.mode;
          emit("review-updated", { head });
          threadsUpdated("reanchored");
        }
        return json(res, 204);
      }
      if (route === "/threads" && method === "GET") return json(res, 200, { threads: store.threads });
      if (route === "/explanations" && method === "GET") {
        return json(res, 200, { explanations: explanations.map(currentExplanation).reverse() });
      }
      const explanationRoute = /^\/explanations\/([^/]+)$/.exec(route);
      if (explanationRoute && method === "DELETE") {
        const index = explanations.findIndex((x) => x.id === decodeURIComponent(explanationRoute[1]!));
        if (index < 0) return json(res, 404, { error: "explanation-not-found" });
        explanations.splice(index, 1);
        emit("explanations-updated", { count: explanations.length });
        return json(res, 204);
      }
      const stepReply = /^\/explanations\/([^/]+)\/steps\/(\d+)\/reply$/.exec(route);
      if (stepReply && method === "POST") {
        const explanation = explanations.find((x) => x.id === decodeURIComponent(stepReply[1]!));
        const step = explanation?.steps[Number(stepReply[2])];
        if (!step) return json(res, 404, { error: "step-not-found" });
        if (step.threadId !== null) return json(res, 409, { error: "step-answered" });
        const body = await readJson(req);
        const thread = store.createFromStep(
          { file: step.file, side: step.side, startLine: step.startLine, endLine: step.endLine, body: body.body as string },
          step.note,
        );
        step.threadId = thread.id;
        threadsUpdated("drafts");
        emit("explanations-updated", { count: explanations.length });
        return json(res, 201, thread);
      }
      if (route === "/threads" && method === "POST") {
        const body = await readJson(req);
        const thread = store.create(body);
        threadsUpdated("drafts");
        return json(res, 201, thread);
      }
      if (route === "/send" && method === "POST") {
        const result = store.send();
        threadsUpdated("sent");
        deliverIfWaiting();
        return json(res, 200, result);
      }
      if (route === "/azure-devops/refresh" && method === "POST") {
        refreshAdo();
        return json(res, 202, { loading: true });
      }
      if (route === "/finish" && method === "POST") {
        const result = store.finish();
        emit("review-updated", { head });
        deliverIfWaiting();
        return json(res, 200, result);
      }
      if (route === "/reopen" && method === "POST") {
        store.reopen();
        emit("review-updated", { head });
        return json(res, 204);
      }

      const reply = /^\/threads\/([^/]+)\/comments$/.exec(route);
      if (reply && method === "POST") {
        const comment = store.reply(decodeURIComponent(reply[1]!), (await readJson(req)).body);
        threadsUpdated("drafts");
        return json(res, 201, comment);
      }
      const resolved = /^\/threads\/([^/]+)\/resolved$/.exec(route);
      if (resolved && method === "PUT") {
        store.setResolved(decodeURIComponent(resolved[1]!), (await readJson(req)).resolved);
        threadsUpdated("resolved");
        return json(res, 204);
      }
      const comment = /^\/comments\/([^/]+)$/.exec(route);
      if (comment && method === "PATCH") {
        const edited = store.edit(decodeURIComponent(comment[1]!), (await readJson(req)).body);
        threadsUpdated("drafts");
        return json(res, 200, edited);
      }
      if (comment && method === "DELETE") {
        store.remove(decodeURIComponent(comment[1]!));
        threadsUpdated("drafts");
        return json(res, 204);
      }
    } catch (error) {
      if (error instanceof MockError) {
        return json(res, error.status, error.status === 404 ? undefined : { error: error.code, message: error.message });
      }
      throw error;
    }
    return json(res, 404);
  };

  return {
    name: "exocode-mock-api",
    configureServer(server) {
      server.middlewares.use(handle);
    },
    // `vite preview` serves the production build against the same mock, for measuring.
    configurePreviewServer(server) {
      server.middlewares.use(handle);
    },
  };
}
