# Design

- When `open_review` finds a closed review in memory, the session drops that copy and loads the review from its file, as a new session does. A review that is still open stays in memory, because this session holds the branch and no other session can save it.
- Alternative not taken: check the file before every save. It also covers two sessions that save at once, but the branch claim already stops that, and it costs a file read on every change.
