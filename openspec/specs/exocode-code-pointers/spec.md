# exocode-code-pointers Specification

## Purpose
Lets the agent show the developer code: links and pointers that open the review page at the lines it means, and explanations whose steps put the agent's notes on the code, which the developer can reply to or dismiss.

## Requirements

### Requirement: Pointer links

The system SHALL let the agent build a link that opens the review page at a file and highlights a range of lines on the base or branch side. A link SHALL work without the agent saving anything in the review first. A link made by an older version that names an agent note SHALL still open its lines.

#### Scenario: Plain link

- **GIVEN** the review page has been opened in this browser
- **WHEN** the developer opens a link to `src/a.cs` lines 40 to 52 on the branch side
- **THEN** the page shows `src/a.cs`, scrolls to line 40 and highlights lines 40 to 52

#### Scenario: Link to an unchanged file

- **WHEN** the developer opens a link to lines in a file the branch did not change
- **THEN** the page switches to the whole repo tree and shows that file with the lines highlighted

#### Scenario: Lines past the end of the file

- **WHEN** the developer opens a link to lines 900 to 910 of a 300-line file
- **THEN** the page shows the file and says the lines no longer exist

#### Scenario: Link carries no secret

- **WHEN** the agent builds a link
- **THEN** the link does not contain the session's secret, so it is safe to show in the chat

#### Scenario: Old link to a note

- **WHEN** the developer opens a link that names an agent note
- **THEN** the page highlights the link's lines and shows no note

### Requirement: Agent explanations

The agent SHALL be able to explain code with a title, a short summary and a list of steps, each a range of lines in the review with a note. The review SHALL keep each explanation until the developer dismisses it, across restarts of ExoCode and new agent sessions. Explanations SHALL NOT be sent to the agent as feedback.

#### Scenario: Explanation of a retry path

- **WHEN** the agent explains "How retries work" with steps on `src/a.cs` lines 40 to 52 and `src/b.cs` lines 10 to 12
- **THEN** the review holds the explanation with its two steps

#### Scenario: Code the branch did not change

- **GIVEN** `src/c.cs` is not changed on the branch
- **WHEN** the agent explains code with a step on `src/c.cs` lines 5 to 9
- **THEN** the step is kept on the branch's version of `src/c.cs`
- **AND** picking the step opens `src/c.cs` in the Whole Repo view with the note under line 9

#### Scenario: Kept after a restart

- **GIVEN** the agent explained code and the session ended
- **WHEN** a new session opens the same review
- **THEN** the explanation is still shown

#### Scenario: Not in the feedback

- **GIVEN** an explanation and 1 draft comment
- **WHEN** the developer sends to the agent
- **THEN** the feedback holds only the draft comment

### Requirement: Explanation steps follow the code

Each step SHALL stay on its lines while the code changes, in the same way as comment threads. When the code on a step's lines changed, the step SHALL keep the code it was written on and say that the lines changed.

#### Scenario: Edit above a step

- **GIVEN** a step on lines 40 to 52 of `src/a.cs`
- **WHEN** 2 lines are added at the top of the file
- **THEN** the step is on lines 42 to 54

#### Scenario: Step lines changed

- **GIVEN** a step on lines 40 to 52 of `src/a.cs`
- **WHEN** line 45 is changed
- **THEN** the step is marked "Lines changed" and shows the code it was written on

### Requirement: Replying to an explanation step

The developer SHALL be able to reply to a step whose lines did not change. The reply SHALL start a normal comment thread on the step's lines, whose first comment is the step's note from the agent and whose second is the developer's draft. The thread then takes the place of the step's note in the diff.

#### Scenario: Reply becomes a thread

- **GIVEN** a step on `src/a.cs` lines 40 to 52 with the note "Retries happen here"
- **WHEN** the developer replies "Why three times?" and sends
- **THEN** the agent receives a comment on `src/a.cs` lines 40 to 52 with the body "Why three times?" and the note as the comment it replies to

#### Scenario: No reply on changed lines

- **GIVEN** a step marked "Lines changed"
- **WHEN** the developer views it
- **THEN** it has no Reply button

### Requirement: Dismissing an explanation

The developer SHALL be able to dismiss an explanation. Dismissing SHALL remove its card and all of its step notes at once. Threads started from its steps SHALL stay.

#### Scenario: Dismiss

- **GIVEN** an explanation with 3 steps, one of them answered by the developer
- **WHEN** the developer dismisses it
- **THEN** its card and its 2 remaining step notes are gone
- **AND** the thread started from the answered step stays

### Requirement: Explanation limits

The system SHALL refuse an explanation with more than 12 steps, a title over 120 characters, a summary over 4,000 characters, a note over 1,000 characters, or a file or lines not in the review, and SHALL refuse a 21st explanation in one review. Each refusal SHALL say what to change.

#### Scenario: Too many steps

- **WHEN** the agent explains code with 13 steps
- **THEN** the request is refused with a message to use at most 12 steps

#### Scenario: File not in the review

- **WHEN** a step names a file that is not part of the branch, or a binary file
- **THEN** the request is refused with a message naming the file

### Requirement: Pointing at the open page

When the agent points at lines or explains code, the system SHALL tell the review page if one is open. The page SHALL show the pointer or explanation in a bar and SHALL move only when the developer asks.

#### Scenario: Agent points while the page is open

- **GIVEN** the review page is open on `src/b.cs`
- **WHEN** the agent points at `src/a.cs` lines 40 to 52
- **THEN** the page stays on `src/b.cs` and shows a bar "Agent points at src/a.cs:40-52" with a Show button
- **AND** pressing Show opens `src/a.cs` with lines 40 to 52 highlighted

#### Scenario: No page open

- **GIVEN** no review page is open
- **WHEN** the agent points at lines
- **THEN** the agent is told no page is open, so it gives the developer a link

### Requirement: Withdrawing a step reply

When the developer deletes the draft of a reply to an explanation step and no other comment of theirs is left in it, the reply's thread SHALL be removed and the step SHALL show its note again and accept a new reply.

#### Scenario: Draft deleted

- **GIVEN** the developer replied to a step and saved the reply as a draft
- **WHEN** they delete the draft
- **THEN** the thread is gone and the step's note shows under its lines again
- **AND** the developer can reply to the step again

### Requirement: Replying from the explanation card

Each step on an explanation card SHALL offer a Reply button on the right of its file and lines, when the step's lines did not change and the review is open. The reply SHALL start the same thread as a reply to the step's note in the diff. Once a step has a thread, the card SHALL show the thread under the step and SHALL NOT offer Reply again. A draft reply SHALL also be listed under Drafts. While there are drafts, the Explanations section SHALL offer "Send to agent" at its top, as Drafts does.

#### Scenario: Reply from the card

- **GIVEN** the Conversation tab shows a step on `src/a.cs` lines 40 to 52
- **WHEN** the developer presses Reply on the step, writes "Why three times?" and saves
- **THEN** a draft thread starts on `src/a.cs` lines 40 to 52 with that reply

#### Scenario: Reply shown under the step

- **GIVEN** the developer replied "Why three times?" to a step
- **WHEN** the developer opens the Conversation tab
- **THEN** the reply shows under the step on the card, and the step has no Reply button

#### Scenario: No reply on changed lines

- **GIVEN** a step marked "Lines changed"
- **WHEN** the developer views the card
- **THEN** the step has no Reply button

#### Scenario: Send from the Explanations section

- **GIVEN** the developer saved a draft reply to a step
- **WHEN** the developer opens the Conversation tab
- **THEN** the reply is listed under Drafts as well as under the step
- **AND** the Explanations section offers "Send to agent (1)" at its top
