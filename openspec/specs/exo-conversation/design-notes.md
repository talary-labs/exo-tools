# exo-conversation: design notes

Code: `src/Exo.Platform/Conversations`, `packages/exo-ui/src/conversation`.

- State: `ConversationState` (threads, batches, notices) saved with the tool's state. One lock (the `Conversation`
  gate) guards every change; tools route their own state changes through `Conversation.ChangeAsync` so a save never
  sees half a change.
- Every change completes `Conversation.NextChange`, which wakes a waiting `AgentFeedback.WaitAsync`.
- `AgentFeedback.WaitAsync` takes every undelivered batch and notice at once, stamps `DeliveredAt`, and groups by
  `ContextId`; it reports progress every 15 seconds. `PeekAsync` backs `GET /api/feedback/pending` and each tool's
  `watch` command.
- Delivery on the page: a sent developer comment's `delivered` is true once its batch has `DeliveredAt`.
- HTTP routes (`ConversationApi.MapConversationApi`): `GET` and `POST /api/threads`, `POST /api/threads/{id}/comments`,
  `PATCH` and `DELETE /api/comments/{id}`, `PUT /api/threads/{id}/resolved`, `POST /api/threads/{id}/dismiss`,
  `POST /api/send`, `PUT /api/selection`, `GET /api/feedback/pending`.
- MCP: `CoreTools` (`wait_for_feedback`, `reply_in_thread`, `set_item_status`, `get_selection`, `close_session`),
  added with `WithTools<CoreTools>()`; tools find their session through `IExoSessions`.
- Context header: `ExoContextInfo.Header(anchor)`, parts joined with " · ".
- ExoCode keeps its own review comments model (drafts, batches, Azure DevOps threads, re-anchoring) and its own MCP
  names; it shares the page parts (`ThreadCard`, `CommentView`, `ConversationTab`). Moving its server side onto
  `Conversation` is a later change.
- `AgentPresence` counts the agent's waits (`wait_for_feedback`) and its watcher's checks (`GET /api/feedback/pending`).
  The session says the agent waits while any runs, and for 5 seconds after a check that handed nothing over, so the
  watcher's next check keeps the page steady. A wait that hands work over ends the waiting at once.
- The page computes the agent status with `agentActivity` from `@exo/ui`: closed, waiting, a delivered last comment
  from the developer (working), an undelivered one (sent), else not waiting.
