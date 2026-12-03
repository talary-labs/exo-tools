# Spec Delta

## Purpose

Brings the comment threads of the reviewed branch's Azure DevOps pull request into the BranchView review, read-only, so the developer can read them next to the code and pass them to the agent.

## ADDED Requirements

### Requirement: Find the branch's pull request

The system SHALL recognise a repo hosted on Azure DevOps from its `origin` address, and SHALL look for an active pull request whose source is the reviewed branch. When there are several, it SHALL use the most recently created one.

#### Scenario: Branch with an active pull request

- **GIVEN** a repo whose `origin` is `https://dev.azure.com/contoso/Contoso%20Engineering/_git/Contoso.Cargo.Inspection`
- **AND** the reviewed branch has active pull request 111709
- **WHEN** the review opens
- **THEN** the review is linked to pull request 111709

#### Scenario: Older address forms

- **WHEN** the `origin` address is `https://contoso.visualstudio.com/Project/_git/Repo` or `git@ssh.dev.azure.com:v3/contoso/Project/Repo`
- **THEN** the repo is recognised as organisation `contoso`, project `Project` and repo `Repo`

#### Scenario: No active pull request

- **GIVEN** a repo on Azure DevOps and a branch with no active pull request
- **WHEN** the review opens
- **THEN** the review has no pull request and the page says that no active pull request was found

#### Scenario: Completed or abandoned pull request

- **GIVEN** a branch whose only pull request is completed
- **WHEN** the review opens
- **THEN** the review has no pull request

### Requirement: Pull request link

The page header SHALL link to the pull request, and the `open_review` result SHALL carry the pull request's id, title and address.

#### Scenario: Link in the header

- **GIVEN** a review linked to pull request 111709
- **WHEN** the page loads
- **THEN** the header shows "PR 111709" with its title, linking to the pull request in Azure DevOps

#### Scenario: Link for the agent

- **GIVEN** a branch with active pull request 111709
- **WHEN** the agent opens the review
- **THEN** the result holds 111709, its title and its address

### Requirement: Read the pull request's comment threads

The system SHALL read the pull request's threads, with each thread's lines taken from the latest iteration when Azure DevOps could follow the thread there, and otherwise from the iteration the thread was written on. It SHALL leave out deleted threads, deleted comments and automatic threads that hold no text comment (such as votes, pushes and status changes).

#### Scenario: Comment threads are shown

- **GIVEN** a pull request with two comment threads and four automatic push and vote entries
- **WHEN** the review loads its threads
- **THEN** the two comment threads are shown and the automatic entries are not

#### Scenario: Deleted comment

- **GIVEN** a thread with three comments, one of them deleted
- **WHEN** the thread is shown
- **THEN** it shows the two comments that were not deleted

### Requirement: Where Azure DevOps threads appear

A thread on a file and lines SHALL be shown in that file's diff on the side and lines it refers to. A thread with no file SHALL be listed in an Overview panel. The Overview panel SHALL also list threads that cannot be placed on the local code.

#### Scenario: Thread on the changed side

- **GIVEN** an Azure DevOps thread on line 108 of the changed version of `test/Foo.cs`
- **WHEN** the developer opens `test/Foo.cs`
- **THEN** the thread is shown under line 108 on the branch side

#### Scenario: Thread on the original side

- **GIVEN** an Azure DevOps thread on line 20 of the original version of `src/Bar.cs`
- **WHEN** the developer opens `src/Bar.cs`
- **THEN** the thread is shown under line 20 on the base side

#### Scenario: Thread without a file

- **GIVEN** an Azure DevOps thread on the pull request as a whole
- **WHEN** the developer opens the Overview panel
- **THEN** the thread is listed there

#### Scenario: Overview count

- **GIVEN** two threads without a file and one thread that cannot be placed
- **WHEN** the page loads
- **THEN** the Overview entry shows 3

### Requirement: How Azure DevOps threads look

Each Azure DevOps thread SHALL show an Azure DevOps badge, its Azure DevOps status, and each comment's author name. Comments written by bots or service accounts SHALL show a bot badge. Threads whose status is not active or pending SHALL be folded like resolved threads.

#### Scenario: Human comment

- **WHEN** a thread holds a comment from "Alex Reviewer"
- **THEN** the comment shows "Alex Reviewer" and the Azure DevOps badge

#### Scenario: Bot comment

- **WHEN** a thread holds a comment from "Project Collection Build Service (contoso)"
- **THEN** the comment shows that name, the Azure DevOps badge and a bot badge

#### Scenario: Status

- **GIVEN** threads with the statuses active, fixed, won't fix, closed, by design and pending
- **WHEN** they are shown
- **THEN** each shows its status by that name
- **AND** the fixed, won't fix, closed and by design threads are folded

### Requirement: Reply to Azure DevOps threads locally

The developer and the agent SHALL be able to reply to any Azure DevOps thread. Replies SHALL stay in BranchView: a developer reply SHALL be a draft sent to the agent in the next batch, and nothing SHALL be written to Azure DevOps. The developer SHALL be able to resolve an Azure DevOps thread in BranchView without changing its Azure DevOps status.

#### Scenario: Developer replies to a reviewer

- **GIVEN** an Azure DevOps thread where "Alex Reviewer" wrote "Name this after what it checks"
- **WHEN** the developer replies "Agent, please do this" and sends the batch
- **THEN** the agent receives the reply with the thread's file, side, lines and code
- **AND** the reply says it answers "Name this after what it checks" by "Alex Reviewer" from Azure DevOps
- **AND** the pull request in Azure DevOps is unchanged

#### Scenario: Reply to a thread without a file

- **GIVEN** an Azure DevOps thread on the pull request as a whole
- **WHEN** the developer replies and sends the batch
- **THEN** the agent receives the reply with no file, side, lines or code, and with the comment it answers

#### Scenario: Agent replies

- **WHEN** the agent replies to an Azure DevOps thread
- **THEN** the reply appears in the thread with the Agent badge and is not written to Azure DevOps

#### Scenario: Local replies survive a refresh

- **GIVEN** the developer replied to an Azure DevOps thread
- **WHEN** the threads are fetched again
- **THEN** the developer's reply is still shown under the thread

#### Scenario: Resolve locally

- **GIVEN** an active Azure DevOps thread
- **WHEN** the developer resolves it in BranchView
- **THEN** it folds as resolved in BranchView and still shows status active

### Requirement: Threads follow the local branch

When the pull request's latest iteration was made from a different commit than the local branch tip, the system SHALL move each Azure DevOps thread to the matching local lines, and SHALL mark a thread outdated and list it in the Overview panel when its lines changed or its commit is not available locally.

#### Scenario: Local commits above the thread

- **GIVEN** a thread on line 108 of `test/Foo.cs` at the pull request's latest iteration
- **AND** a local commit, not yet pushed, inserts 2 lines at line 10 of `test/Foo.cs`
- **WHEN** the review loads its threads
- **THEN** the thread is shown on line 110

#### Scenario: Local commit changes the thread's lines

- **GIVEN** a thread on line 108 of `test/Foo.cs` at the pull request's latest iteration
- **AND** a local commit changes line 108
- **WHEN** the review loads its threads
- **THEN** the thread is marked outdated and listed in the Overview panel

#### Scenario: Branch and pull request match

- **GIVEN** the local branch tip is the pull request's latest iteration commit
- **WHEN** the review loads its threads
- **THEN** every thread is shown on the lines Azure DevOps reports

### Requirement: When threads are fetched

The system SHALL fetch the pull request and its threads when a review opens, when the agent refreshes the review, and when the developer presses the refresh button on the page. It SHALL NOT fetch them on the regular check for new commits; new local commits SHALL move the threads already fetched.

#### Scenario: Developer refreshes

- **GIVEN** a colleague added a comment in Azure DevOps after the review opened
- **WHEN** the developer presses the pull request refresh button
- **THEN** the new comment appears without a page reload

#### Scenario: Agent refreshes

- **WHEN** the agent refreshes the review
- **THEN** the pull request threads are fetched again

#### Scenario: New local commit

- **WHEN** a new local commit lands on the branch
- **THEN** Azure DevOps is not called and the threads already fetched are moved to the new lines

### Requirement: Works without Azure DevOps

The review SHALL work without pull request threads when the repo is not on Azure DevOps, the `az` tool or its `azure-devops` extension is missing, the developer is not logged in, or Azure DevOps cannot be reached. The page SHALL show a small notice saying which, except for repos not on Azure DevOps.

#### Scenario: Repo not on Azure DevOps

- **GIVEN** a repo whose `origin` is on GitHub
- **WHEN** the review opens
- **THEN** the review works and no pull request notice is shown

#### Scenario: az not installed

- **GIVEN** a repo on Azure DevOps and no `az` tool on the machine
- **WHEN** the review opens
- **THEN** the review works and the page shows a notice that the Azure CLI is needed for pull request comments

#### Scenario: Not logged in

- **GIVEN** a repo on Azure DevOps and an `az` tool that is not logged in
- **WHEN** the review opens
- **THEN** the review works and the page shows a notice to run `az login`

#### Scenario: Azure DevOps fails after threads were shown

- **GIVEN** threads were fetched earlier
- **WHEN** a later fetch fails
- **THEN** the earlier threads stay on the page and the notice says the last fetch failed
