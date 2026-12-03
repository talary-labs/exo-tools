## ADDED Requirements

### Requirement: Azure DevOps closed threads are done

On the Conversation tab, an Azure DevOps thread whose status is Fixed, Won't fix, Closed or By design SHALL be listed under Done when the agent replied in it, even when it is not resolved in BranchView. The developer SHALL be able to dismiss it.

#### Scenario: Closed in Azure DevOps

- **GIVEN** an Azure DevOps thread is Closed in Azure DevOps and the agent replied in it
- **WHEN** the developer opens the Conversation tab
- **THEN** the thread is listed under Done with Dismiss

### Requirement: Folded Azure DevOps threads show their status first

A folded Azure DevOps thread SHALL show "Azure DevOps" and its status at the start of the row, before the author and the preview.

#### Scenario: Folded closed thread

- **GIVEN** an Azure DevOps thread is Closed in Azure DevOps
- **WHEN** the thread is folded
- **THEN** the row starts with "Azure DevOps" and "Closed"
