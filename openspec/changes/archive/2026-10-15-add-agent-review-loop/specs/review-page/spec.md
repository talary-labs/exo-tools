# Spec Delta

## ADDED Requirements

### Requirement: Threads in the diff

The page SHALL show each thread in the open file directly under the last line it refers to, on the side it refers to, with the commented lines highlighted. Outdated threads of the open file SHALL be listed above the diff with the code they were written on.

#### Scenario: Thread on a range

- **GIVEN** a thread on lines 40 to 45 of the branch side of `src/a.cs`
- **WHEN** the developer opens `src/a.cs`
- **THEN** lines 40 to 45 are highlighted and the thread is shown under line 45 on the branch side

#### Scenario: Thread in a folded part of the diff

- **GIVEN** a thread on a line that the diff hides as unchanged context
- **WHEN** the developer opens the file
- **THEN** the hidden lines around the thread are expanded so the thread is visible

#### Scenario: Outdated thread

- **GIVEN** an outdated thread on `src/a.cs`
- **WHEN** the developer opens `src/a.cs`
- **THEN** the thread is listed above the diff, marked outdated, with the lines and code it was written on

### Requirement: Comment counts in the tree

The page SHALL show, next to each file in the tree, how many unresolved threads it has, and SHALL mark files that hold drafts.

#### Scenario: File with threads

- **GIVEN** `src/a.cs` has 3 threads, 1 of them resolved, and one draft
- **WHEN** the tree is shown
- **THEN** `src/a.cs` shows 2 open threads and a draft marker

### Requirement: Send and approve controls

The page SHALL show a "Send to agent (N)" button, where N is the number of drafts in the whole review, and an "Approve" button, in the header so they are always reachable.

#### Scenario: Draft count

- **GIVEN** 2 drafts in `src/a.cs` and 1 draft in `src/b.cs`
- **WHEN** the developer has `src/b.cs` open
- **THEN** the header shows "Send to agent (3)"

#### Scenario: Approved review

- **GIVEN** the developer approved the review at commit `47be001`
- **WHEN** the page is shown
- **THEN** the header shows that the review was approved at `47be001`

### Requirement: Agent activity

The page SHALL show whether the agent is waiting for the developer's feedback, and SHALL show when the agent has received the last batch the developer sent.

#### Scenario: Agent waiting

- **WHEN** the agent starts waiting for feedback
- **THEN** the header shows that the agent is waiting for the review

#### Scenario: Agent picked up the batch

- **GIVEN** the developer sent a batch
- **WHEN** the agent receives it
- **THEN** the header shows that the agent is working on the comments

### Requirement: Live thread updates

The page SHALL update its threads without a reload when the agent replies, a thread is resolved or reopened, or new commits move or outdate threads, and SHALL keep any comment the developer is typing.

#### Scenario: Agent reply arrives while typing

- **GIVEN** the developer is typing a reply in one thread
- **WHEN** the agent replies in another thread
- **THEN** the agent's reply appears within 2 seconds
- **AND** the text the developer is typing is kept

#### Scenario: Commit moves a thread

- **GIVEN** a thread on line 40 of the open file
- **WHEN** a new commit inserts 2 lines above line 40
- **THEN** the thread is shown at line 42 without a reload

### Requirement: Closed review

The page SHALL show a "Review closed" state when the agent closes the review, and SHALL then disable writing, editing, sending and approving. Reading the diff and threads SHALL still work.

#### Scenario: Agent closes the review

- **GIVEN** the page is open with a draft being typed
- **WHEN** the agent closes the review
- **THEN** the page shows "Review closed" and the comment controls are disabled
- **AND** the files and threads can still be read

### Requirement: Lost connection

The page SHALL show a banner when it loses its connection to the tool, and SHALL reload the review when the connection comes back.

#### Scenario: Tool stopped

- **WHEN** the tool process stops while the page is open
- **THEN** the page shows a banner saying BranchView is not running
