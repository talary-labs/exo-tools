import { type RefObject, useId, useRef, useState } from "react";
import type {
  FinishChoices,
  PullRequestLink,
  ReviewOutcome,
} from "../api/types";
import { Dialog } from "../lib/Dialog";
import {
  loadCreatePullRequest,
  loadRequestHumanReview,
  saveCreatePullRequest,
  saveRequestHumanReview,
} from "../lib/prefs";

export const createPullRequestHint =
  "After closing the review, the agent opens a pull request for this branch.";

const outcomes: { value: ReviewOutcome; label: string; vote: string }[] = [
  { value: "approve", label: "I approve", vote: "votes Approved" },
  {
    value: "approveWithComments",
    label: "I approve with comments",
    vote: "votes Approved with suggestions",
  },
  {
    value: "commentsForAuthor",
    label: "I have comments for the author",
    vote: "does not vote",
  },
];

/** What the agent writes to someone else's pull request for an outcome. */
export function outcomeHint(
  outcome: ReviewOutcome,
  pullRequestId: number,
): string {
  const vote = outcomes.find((option) => option.value === outcome)!.vote;
  return `After closing the review, the agent posts the comments you agreed to PR ${pullRequestId}, ${vote} and completes your review on your team's tracker.`;
}

interface FinishDialogProps {
  drafts: number;
  pullRequest: PullRequestLink | null;
  onFinish: (choices: FinishChoices) => void;
  onCancel: () => void;
}

/**
 * Confirms Finish review, saying what happens. Offers to request a human review of the developer's pull request, to
 * open one when the branch has none, or a review outcome on someone else's.
 */
export function FinishDialog({
  drafts,
  pullRequest,
  onFinish,
  onCancel,
}: FinishDialogProps) {
  const finishButton = useRef<HTMLButtonElement>(null);
  // Derived on every render, so the options follow a pull request that appears or goes.
  const someoneElses =
    pullRequest !== null && pullRequest.createdByMe === false;

  return (
    <Dialog
      title="Finish review"
      onClose={onCancel}
      className="finish-dialog"
      initialFocus={finishButton}
    >
      <p>
        The agent handles anything left, closes the review and sums up what it
        changed.
      </p>
      {drafts > 0 && (
        <p>
          {drafts === 1
            ? "1 draft will be sent with it."
            : `${drafts} drafts will be sent with it.`}
        </p>
      )}
      {someoneElses ? (
        <OutcomeChoice
          pullRequestId={pullRequest.id}
          finishButton={finishButton}
          onFinish={onFinish}
          onCancel={onCancel}
        />
      ) : (
        <RequestChoice
          pullRequest={pullRequest}
          finishButton={finishButton}
          onFinish={onFinish}
          onCancel={onCancel}
        />
      )}
    </Dialog>
  );
}

interface ChoiceProps {
  finishButton: RefObject<HTMLButtonElement>;
  onFinish: (choices: FinishChoices) => void;
  onCancel: () => void;
}

/** The remembered checkbox on the developer's own branch: request a human review, or open a pull request. */
function RequestChoice({
  pullRequest,
  finishButton,
  onFinish,
  onCancel,
}: ChoiceProps & { pullRequest: PullRequestLink | null }) {
  const [requestHumanReview, setRequestHumanReview] = useState(() =>
    loadRequestHumanReview(),
  );
  const [createPullRequest, setCreatePullRequest] = useState(() =>
    loadCreatePullRequest(),
  );
  const hintId = useId();
  const hasPullRequest = pullRequest !== null;
  const ticked = hasPullRequest ? requestHumanReview : createPullRequest;

  const choose = (value: boolean) => {
    if (hasPullRequest) {
      setRequestHumanReview(value);
      saveRequestHumanReview(value);
    } else {
      setCreatePullRequest(value);
      saveCreatePullRequest(value);
    }
  };

  const finish = () => {
    if (!ticked) onFinish({});
    else
      onFinish(
        hasPullRequest
          ? { requestHumanReview: true }
          : { createPullRequest: true },
      );
  };

  return (
    <>
      <label className="finish-option">
        <input
          type="checkbox"
          checked={ticked}
          aria-describedby={hintId}
          onChange={(e) => choose(e.target.checked)}
        />
        {hasPullRequest ? "Request human review" : "Create pull request"}
      </label>
      <p id={hintId} className="finish-option-hint">
        {hasPullRequest
          ? `After closing the review, the agent requests a human review of PR ${pullRequest.id}.`
          : createPullRequestHint}
      </p>
      <FinishActions
        finishButton={finishButton}
        onFinish={finish}
        onCancel={onCancel}
      />
    </>
  );
}

/** The outcome on someone else's pull request: none chosen at the start, and never remembered. */
function OutcomeChoice({
  pullRequestId,
  finishButton,
  onFinish,
  onCancel,
}: ChoiceProps & { pullRequestId: number }) {
  const [outcome, setOutcome] = useState<ReviewOutcome | null>(null);
  const name = useId();
  const hintId = useId();

  return (
    <>
      <fieldset className="finish-outcomes" aria-describedby={hintId}>
        <legend>Your review</legend>
        {outcomes.map((option) => (
          <label key={option.value} className="finish-option">
            <input
              type="radio"
              name={name}
              value={option.value}
              checked={outcome === option.value}
              onChange={() => setOutcome(option.value)}
            />
            {option.label}
          </label>
        ))}
      </fieldset>
      <p id={hintId} className="finish-option-hint">
        {outcome === null
          ? "Choose an outcome, or finish without one."
          : outcomeHint(outcome, pullRequestId)}
        {outcome !== null && (
          <>
            {" "}
            <button
              type="button"
              className="link-button"
              onClick={() => setOutcome(null)}
            >
              Clear
            </button>
          </>
        )}
      </p>
      <FinishActions
        finishButton={finishButton}
        onFinish={() => onFinish(outcome === null ? {} : { outcome })}
        onCancel={onCancel}
      />
    </>
  );
}

function FinishActions({
  finishButton,
  onFinish,
  onCancel,
}: {
  finishButton: RefObject<HTMLButtonElement>;
  onFinish: () => void;
  onCancel: () => void;
}) {
  return (
    <div className="finish-actions">
      <button
        ref={finishButton}
        type="button"
        className="finish"
        onClick={onFinish}
      >
        Finish
      </button>
      <button type="button" className="secondary" onClick={onCancel}>
        Cancel
      </button>
    </div>
  );
}
