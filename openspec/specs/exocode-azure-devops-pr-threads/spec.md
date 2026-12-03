# exocode-azure-devops-pr-threads Specification

## Purpose
Shows the comments from the branch's Azure DevOps pull request next to the code in the ExoCode review, so the developer can read them and pass them to the agent. ExoCode only reads the pull request: it never writes to Azure DevOps.

## Requirements

### Requirement: Find the branch's pull request

The system SHALL recognise a repo hosted on Azure DevOps from the address of its `origin` remote, and SHALL look for an active pull request from the reviewed branch. When there are several, it SHALL use the most recently created one.

#### Scenario: Branch with an active pull request

- **GIVEN** a repo whose `origin` remote is `https://dev.azure.com/contoso/Contoso%20Engineering/_git/Contoso.Cargo.Inspection`
- **AND** the reviewed branch has active pull request 111709
- **WHEN** the review opens
- **THEN** the review is linked to pull request 111709

#### Scenario: Older address forms

- **WHEN** the `origin` remote address is `https://contoso.visualstudio.com/Project/_git/Repo` or `git@ssh.dev.azure.com:v3/contoso/Project/Repo`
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

The system SHALL read the pull request's comment threads. Each thread SHALL be placed on its lines in the latest version of the pull request when Azure DevOps kept track of the thread up to that version, and otherwise on the lines in the version the thread was written on. It SHALL leave out deleted threads, deleted comments and automatic entries that hold no written comment (such as votes, pushes and status changes).

#### Scenario: Comment threads are shown

- **GIVEN** a pull request with two comment threads and four automatic push and vote entries
- **WHEN** the review loads its threads
- **THEN** the two comment threads are shown and the automatic entries are not

#### Scenario: Deleted comment

- **GIVEN** a thread with three comments, one of them deleted
- **WHEN** the thread is shown
- **THEN** it shows the two comments that were not deleted

### Requirement: Where Azure DevOps threads appear

A thread on a file and lines SHALL be shown in that file's diff on the side and lines it refers to. A thread with no file SHALL be listed on the Pull Request tab. The Pull Request tab SHALL also list threads that cannot be placed on the local code.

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
- **WHEN** the developer opens the Pull Request tab
- **THEN** the thread is listed under "PR Comments"

#### Scenario: Tab count

- **GIVEN** two threads without a file and one thread that cannot be placed
- **WHEN** the page loads
- **THEN** the Pull Request tab shows 3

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

The developer and the agent SHALL be able to reply to any Azure DevOps thread. Replies SHALL stay in ExoCode: a developer reply SHALL be a draft sent to the agent in the next batch, and nothing SHALL be written to Azure DevOps. The developer SHALL be able to resolve an Azure DevOps thread in ExoCode without changing its Azure DevOps status.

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
- **WHEN** the developer resolves it in ExoCode
- **THEN** it folds as resolved in ExoCode and still shows status active

### Requirement: Threads follow the local branch

When the latest version of the pull request is not the same commit as the local branch tip, the system SHALL move each Azure DevOps thread to the matching local lines. It SHALL mark a thread outdated and list it on the Pull Request tab when its lines changed locally or its commit is not available locally.

#### Scenario: Local commits above the thread

- **GIVEN** a thread on line 108 of `test/Foo.cs` in the latest version of the pull request
- **AND** a local commit, not yet pushed, inserts 2 lines at line 10 of `test/Foo.cs`
- **WHEN** the review loads its threads
- **THEN** the thread is shown on line 110

#### Scenario: Local commit changes the thread's lines

- **GIVEN** a thread on line 108 of `test/Foo.cs` in the latest version of the pull request
- **AND** a local commit changes line 108
- **WHEN** the review loads its threads
- **THEN** the thread is marked outdated and listed on the Pull Request tab

#### Scenario: Branch and pull request match

- **GIVEN** the local branch tip is the commit of the latest version of the pull request
- **WHEN** the review loads its threads
- **THEN** every thread is shown on the lines Azure DevOps reports

### Requirement: When threads are fetched

The system SHALL fetch the pull request and its threads when a review opens, when the agent refreshes the review, and when the developer presses the refresh icon on the Pull Request tab or Try again on the Azure DevOps notice. It SHALL NOT fetch them when it checks for new local commits. New local commits SHALL move the threads already fetched.

#### Scenario: Developer refreshes

- **GIVEN** a colleague added a comment in Azure DevOps after the review opened
- **WHEN** the developer presses the refresh icon on the Pull Request tab
- **THEN** the new comment appears without a page reload

#### Scenario: Agent refreshes

- **WHEN** the agent refreshes the review
- **THEN** the pull request threads are fetched again

#### Scenario: New local commit

- **WHEN** a new local commit lands on the branch
- **THEN** ExoCode does not contact Azure DevOps and the threads already fetched are moved to the new lines

### Requirement: Regular refetch

While a page shows the review, ExoCode SHALL fetch the pull request comments again once they are five minutes old. When the developer comes back to the page and the comments are that old, the page SHALL fetch them at once. ExoCode SHALL NOT fetch them on its own while the Azure CLI (`az`) is missing or not logged in.

#### Scenario: Comments get old while the page is open

- **GIVEN** a page shows the review and the comments were fetched five minutes ago
- **WHEN** ExoCode next checks its open reviews
- **THEN** it fetches the pull request comments again

#### Scenario: No page open

- **GIVEN** no page shows the review
- **WHEN** the comments are older than five minutes
- **THEN** ExoCode does not fetch them

#### Scenario: Back to the tab

- **GIVEN** the comments are six minutes old
- **WHEN** the developer comes back to the page
- **THEN** the page fetches them at once

### Requirement: Works without Azure DevOps

The review SHALL work without pull request threads when the repo is not on Azure DevOps, the `az` tool is missing, the developer is not logged in, or Azure DevOps cannot be reached. The page SHALL show a small notice saying which of these is the cause, except for repos not on Azure DevOps. The system SHALL sign in to Azure DevOps with the developer's existing Azure CLI login and SHALL NOT need the Azure CLI's `azure-devops` extension.

#### Scenario: Repo not on Azure DevOps

- **GIVEN** a repo whose `origin` remote is on GitHub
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

#### Scenario: No azure-devops extension

- **GIVEN** a logged-in Azure CLI without the `azure-devops` extension
- **WHEN** the review opens on a branch with a pull request
- **THEN** the pull request comments are shown

### Requirement: Pull request description

The system SHALL read the pull request's description and author, so the page can show them.

#### Scenario: Description read

- **WHEN** the branch has a pull request with a description
- **THEN** the review has the description as Markdown and the author's name
