import { createContext, useContext, useMemo } from "react";
import type { Explanation, ExplanationStep } from "../api/types";

/** A step that shows under its lines in the diff, with the explanation it belongs to. */
export interface PlacedStep {
  explanationId: string;
  title: string;
  step: ExplanationStep;
}

/** Every step not yet answered by a thread, which then shows in its place. */
export const placedSteps = (explanations: readonly Explanation[]): PlacedStep[] =>
  explanations.flatMap((explanation) =>
    explanation.steps
      .filter((step) => step.threadId === null)
      .map((step) => ({ explanationId: explanation.id, title: explanation.title, step })),
  );

const StepsContext = createContext<readonly PlacedStep[]>([]);

export const StepsProvider = StepsContext.Provider;

/** The steps on either side of a file. */
export function useStepsOf(path: string): readonly PlacedStep[] {
  const steps = useContext(StepsContext);
  return useMemo(() => steps.filter((placed) => placed.step.file === path), [steps, path]);
}
