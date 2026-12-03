# Design

## Question check

`ReplyText.AsksAQuestion` (platform) removes fenced code, inline code and URLs, then looks for a `?` that ends a
word (followed by space, end of line, a closing bracket, emphasis or a quote). It is applied in the platform
`reply_in_thread` (ExoRelease, ExoInvestigate) and in ExoCode's `reply_to_comment`. The reply is still saved; only the
resolve is dropped, and the result carries a `note` with the reason. A false positive costs one manual resolve; a
false negative is what the skill rule already covers.

Alternatives: only the engineer resolves agent threads (safer, but one more click per thread on every done fix); keep
agent-resolved threads unfolded until seen (hides nothing, but Done still fills with questions).

## Commit links

`@exo/ui` `RichText` reads an optional `CodeLinksProvider`. Each piece of inline code is offered to the linker; a
returned link renders the code inside an anchor, and a plain click calls `open` in the page. ExoCode's review page
links code that looks like a commit id (7 to 40 hex characters with a letter and a digit) to `tab=commits&commit=<id>`.
The Commits pane turns a short id into the full one from its list.
