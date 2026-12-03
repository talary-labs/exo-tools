# Design

- The review saves each dismissed thread's id with the id of its last comment at that time. The thread list marks a thread dismissed while it is resolved and its last comment is still that one, so a new comment brings it back with no extra step.
- Dismiss hides the thread from the Conversation tab only. The thread is not deleted, so the diff, the agent and Azure DevOps threads keep it.
- Alternative not taken: delete the thread. That loses the history in the diff, and BranchView cannot delete an Azure DevOps thread.
