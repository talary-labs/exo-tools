## ADDED Requirements

### Requirement: Showing code by default

The agent instructions SHALL tell the agent to link code it shows, explains or discusses in a git repo through BranchView, whether or not the developer mentioned BranchView. The instructions SHALL tell the agent to open a review first when none is open, to name the file and lines in each link's text, to paste code only when asked or for a line or two, and to name the file and lines without a link when BranchView cannot show the code.

#### Scenario: Developer asks about code without naming BranchView

- **GIVEN** no review is open in the conversation
- **WHEN** the developer asks the agent to explain a function in the repo
- **THEN** the instructions tell the agent to open a review of the current branch, say in one line that the page opened for code links, and answer with links whose text names the file and lines

#### Scenario: Branch held by another session

- **GIVEN** another BranchView session has the branch open
- **WHEN** the agent wants to show code
- **THEN** the instructions tell the agent to name the file and lines without a link, and not to take the review over unless the developer asks

#### Scenario: Instructions mention the default

- **WHEN** an agent connects to the BranchView server
- **THEN** the server instructions say that BranchView links are the default way to show code, even when the developer did not mention BranchView
