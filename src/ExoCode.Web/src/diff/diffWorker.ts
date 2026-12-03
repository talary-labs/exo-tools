import { runDiffJob, type DiffJob } from "./diffBuild";

self.onmessage = (event: MessageEvent<DiffJob>) => {
  runDiffJob(event.data, (result) => self.postMessage(result));
};
