import type { ReactNode } from "react";
import { Dialog } from "../lib/Dialog";
import { AgentIcon, BranchIcon, FolderIcon, PullRequestIcon } from "./icons";

type Control = { label: string; picture: ReactNode; meaning: ReactNode };

/** A page control drawn as it looks on the page; it does nothing here. */
const pictureButton = (icon: ReactNode, label: string) => (
  <span className="segmented">
    <button type="button" tabIndex={-1} aria-pressed="true" title={`How the ${label} button looks on the page`}>
      {icon}
      {label}
    </button>
  </span>
);

const pictureTab = (icon: ReactNode, label: string) => (
  <span className="quick-start-tabs">
    <button type="button" tabIndex={-1} className="tab selected" title={`How the ${label} tab looks on the page`}>
      {icon}
      {label}
    </button>
  </span>
);

/** The sections of the Conversation tab, in the order the tab shows them. */
const conversationSections = [
  { name: "Explanations", meaning: "what Claude explained, with notes on the code" },
  { name: "Drafts", meaning: "your comments, not sent yet" },
  { name: "With the agent", meaning: "sent, waiting for Claude" },
  { name: "Waiting for you", meaning: "Claude replied" },
  { name: "Done", meaning: "resolved threads" },
];

const controls: Control[] = [
  { label: "Working tree", picture: pictureButton(<FolderIcon />, "Working tree"), meaning: "Shows the code on disk, uncommitted edits included." },
  { label: "Committed", picture: pictureButton(<BranchIcon />, "Committed"), meaning: "Shows only the branch's commits." },
  { label: "Whole Repo", picture: pictureTab(<FolderIcon />, "Whole Repo"), meaning: "Shows files the branch did not change." },
  {
    label: "Conversation",
    picture: pictureTab(<AgentIcon />, "Conversation"),
    meaning: (
      <>
        Everything between you and Claude:
        <ul className="quick-start-sections">
          {conversationSections.map(({ name, meaning }) => (
            <li key={name}>
              <strong>{name}</strong>: {meaning}.
            </li>
          ))}
        </ul>
      </>
    ),
  },
  { label: "Pull Request", picture: pictureTab(<PullRequestIcon />, "Pull Request"), meaning: "Comments from the Azure DevOps pull request. Your replies go to Claude, not to Azure DevOps." },
];


/** A short guide to using ExoCode from a Claude chat. */
export function QuickStart({ onClose }: { onClose: () => void }) {
  return (
    <Dialog title="Quick start" onClose={onClose} className="quick-start">
      <p>ExoCode is where you and Claude look at code together. You talk in the Claude chat; the code shows here.</p>
      <ol>
        <li>
          <strong>Open it from the chat.</strong> Ask Claude to “review this branch in ExoCode”. Claude also opens this
          page by itself when it wants to show you code.
        </li>
        <li>
          <strong>Comment on lines.</strong> Click a line number, or drag for a range, then <em>Save draft</em>. Drafts
          stack up on the Conversation tab.
        </li>
        <li>
          <strong>Send to agent.</strong> Claude gets every draft at once, changes the code and replies in the threads.
          The page updates by itself.
        </li>
        <li>
          <strong>Ask for an explanation.</strong> In the chat, ask “explain how this works”. The explanation shows on
          the Conversation tab, with notes on the code. <em>Reply</em> to a note to start a thread, or <em>Dismiss</em>{" "}
          it when you are done.
        </li>
        <li>
          <strong>Follow the agent.</strong> When Claude points at code, a bar shows above the files. Click{" "}
          <em>Show</em> or <em>Open</em> to go there.
        </li>
        <li>
          <strong>Finish review</strong> when you are happy. Claude handles the last drafts and sums up. Tick <em>Request
          human review</em> to have Claude ask for a human reviewer on the pull request, or <em>Create pull request</em> when
          the branch has none. <em>Reopen review</em> undoes it.
        </li>
      </ol>
      <h3 className="quick-start-heading">Around the page</h3>
      <dl className="quick-start-controls">
        {controls.map(({ label, picture, meaning }) => (
          <div key={label}>
            <dt>
              <span aria-hidden>{picture}</span>
              <span className="visually-hidden">{label}</span>
            </dt>
            <dd>{meaning}</dd>
          </div>
        ))}
      </dl>
    </Dialog>
  );
}
