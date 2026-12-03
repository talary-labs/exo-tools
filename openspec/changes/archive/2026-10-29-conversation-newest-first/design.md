# Design

ExoCode builds its own Conversation sections because its threads carry diff anchors. Its drafts keep the sort by file
and start line; the other sections sort by the `updatedAt` of the thread's last comment, newest first, as the shared
`conversationOf` in `@exo/ui` does for ExoRelease and ExoInvestigate.
