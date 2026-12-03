## MODIFIED Requirements

### Requirement: Guidance on pointing

The agent instructions SHALL tell the agent to explain code with an explanation whenever it describes or walks through code in a repo with a review open, and to say only one short line about it in the chat; to point at a single place with a pointer; and to name lines as plain text when a review page is open and as links when none is.

#### Scenario: Instructions mention pointers

- **WHEN** an agent connects to the BranchView server
- **THEN** the server instructions say when to explain, when to point, how to name lines in the chat, and to keep the chat to one line per explanation

### Requirement: Showing code by default

The agent instructions SHALL tell the agent to show code it shows, explains or discusses in a git repo through BranchView, whether or not the developer mentioned BranchView. They SHALL tell it to open a review first when none is open, to name lines as plain text when a review page is open and as links whose text names the file and lines when none is, to paste code only when asked or for a line or two, and to name the file and lines without a link when BranchView cannot show the code.

#### Scenario: Developer asks about code without naming BranchView

- **GIVEN** no review is open in the conversation
- **WHEN** the developer asks the agent to explain a function in the repo
- **THEN** the instructions tell the agent to open a review of the current branch, say in one line that the page opened to show code, and explain the function in BranchView

#### Scenario: Page open

- **GIVEN** the review page is open in the browser
- **WHEN** the agent names `src/a.cs` lines 40 to 52 in the chat
- **THEN** the instructions tell it to write `src/a.cs:40-52` as plain text, so no new browser tab opens

#### Scenario: Branch held by another session

- **GIVEN** another BranchView session has the branch open
- **WHEN** the agent wants to show code
- **THEN** the instructions tell the agent to name the file and lines without a link, and not to take the review over unless the developer asks

#### Scenario: Instructions mention the default

- **WHEN** an agent connects to the BranchView server
- **THEN** the server instructions say that BranchView is the default way to show code, even when the developer did not mention BranchView

## ADDED Requirements

### Requirement: Pointing at lines

The tools SHALL let the agent point at lines of a review and get back their link and whether a review page is open, and SHALL give the agent what it needs to build links without a tool call. Opening a review SHALL also say whether a review page is open.

#### Scenario: Link and page state

- **WHEN** the agent points at `src/a.cs` lines 40 to 52
- **THEN** it gets back the link to those lines and whether a review page is open

#### Scenario: Link base for plain links

- **WHEN** the agent opens a review
- **THEN** the result includes the address pattern for plain pointer links and whether a review page is open

#### Scenario: File not in the repo

- **WHEN** the agent points at a file that is not in the branch
- **THEN** the request is refused with a message naming the file


### Requirement: Explaining code

The tools SHALL let the agent explain code in a review with a title, a summary and a list of steps, each with a file, a side, the lines and a note. The result SHALL hold the explanation's id, whether a review page is open, and a link for each step.

#### Scenario: Explanation made

- **WHEN** the agent explains code with 2 steps
- **THEN** it gets back the explanation's id, whether a review page is open, and 2 links

#### Scenario: Closed review

- **GIVEN** the review is closed
- **WHEN** the agent explains code in it
- **THEN** the request is refused with a message that the review is closed

## REMOVED Requirements

### Requirement: Making a pointer

**Reason**: Pointers no longer carry notes; explanations replace them. The new requirement "Pointing at lines" states what a pointer returns.

**Migration**: Call the pointer tool without a note, or explain the code with an explanation.
